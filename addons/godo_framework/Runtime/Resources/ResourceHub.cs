using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>
/// GoDo 运行时统一资源入口。包装 Godot ResourceLoader，提供类型检查、
/// 线程化加载、进度和相同资源请求合并，不建立第二套资源缓存。
/// </summary>
public static class ResourceHub
{
    private static readonly Dictionary<ResourceKey, IResourceOperation> _operations = new();
    private static readonly List<IResourceOperation> _updateBuffer = new(8);
#if DEBUG
    private const int DebugHistoryCapacity = 32;
    private static readonly Queue<ResourceDebugHistoryEntry> _debugHistory = new(DebugHistoryCapacity);
    private static int _debugSynchronousRequestCount;
    private static int _debugAsynchronousRequestCount;
    private static int _debugMergedRequestCount;
    private static int _debugSucceededRequestCount;
    private static int _debugFailedRequestCount;
#endif
    private static bool _initialized;

    /// <summary>当前正在进行的唯一加载操作数量。</summary>
    public static int ActiveOperationCount
    {
        get
        {
            VerifyReady();
            return _operations.Count;
        }
    }

    internal static void Initialize()
    {
        MainThreadGuard.VerifyAccess();
        if (_initialized)
            return;

        _initialized = true;
    }

    /// <summary>从 Godot 资源系统同步加载资源，并验证实际资源可赋值给请求类型。</summary>
    /// <typeparam name="T">期望的 Godot <see cref="Resource"/> 类型。</typeparam>
    /// <param name="key">已经初始化的 <see cref="ResourceKey"/>。</param>
    /// <returns>加载完成且通过类型检查的资源实例。</returns>
    /// <exception cref="InvalidOperationException">
    /// 当前调用不在 Godot 主线程、ResourceHub 尚未初始化，或同一资源正在异步加载。
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="key"/> 未初始化。</exception>
    /// <exception cref="ResourceLoadException">资源不存在、Godot 加载失败或实际类型不匹配。</exception>
    public static T Load<T>(ResourceKey key) where T : Resource =>
        Load<T>(key, ResourceLoader.CacheMode.Reuse);

    internal static T LoadUncached<T>(ResourceKey key) where T : Resource =>
        Load<T>(key, ResourceLoader.CacheMode.IgnoreDeep);

    private static T Load<T>(ResourceKey key, ResourceLoader.CacheMode cacheMode) where T : Resource
    {
        VerifyReady();
#if DEBUG
        _debugSynchronousRequestCount++;
        try
        {
#endif
        ValidateKey(key);
        EnsureExists<T>(key);

        if (_operations.ContainsKey(key))
        {
            throw new InvalidOperationException(
                $"资源正在异步加载，不能同时执行同步加载: {key.Value}");
        }

        Resource? resource = ResourceLoader.Load(key.Value, cacheMode: cacheMode);
        if (resource is T typedResource)
        {
#if DEBUG
            RecordDebugHistory(key, typeof(T), ResourceDebugLoadMode.Synchronous,
                ResourceLoadStatus.Completed, 1);
            _debugSucceededRequestCount++;
#endif
            return typedResource;
        }

        throw new ResourceLoadException(
            key,
            typeof(T),
            $"资源类型不匹配或加载失败。请求 {typeof(T).Name}，实际 {resource?.GetType().Name ?? "null"}，资源: {key.Value}");
#if DEBUG
        }
        catch
        {
            RecordDebugHistory(key, typeof(T), ResourceDebugLoadMode.Synchronous,
                ResourceLoadStatus.Failed, 1);
            _debugFailedRequestCount++;
            throw;
        }
#endif
    }

    /// <summary>
    /// 启动线程化加载。同一 ResourceKey 与资源类型的并发请求返回同一个操作实例。
    /// </summary>
    /// <typeparam name="T">期望的 Godot <see cref="Resource"/> 类型。</typeparam>
    /// <param name="key">已经初始化的 <see cref="ResourceKey"/>。</param>
    /// <returns>
    /// 可观察进度并等待结果的操作；相同键和类型的未完成请求会返回同一实例。
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// 当前调用不在 Godot 主线程，或 ResourceHub 尚未初始化。
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="key"/> 未初始化。</exception>
    /// <exception cref="ResourceLoadException">
    /// 资源不存在、同一键正在按另一类型加载，或 Godot 拒绝启动线程化加载。
    /// </exception>
    /// <remarks>
    /// GoDoRuntime 在主线程逐帧轮询并发布完成结果。操作使用 Godot 的
    /// <see cref="ResourceLoader.CacheMode.Reuse"/>，ResourceHub 不维护第二套资源缓存。
    /// </remarks>
    public static ResourceLoadOperation<T> LoadAsync<T>(ResourceKey key) where T : Resource
    {
        VerifyReady();
#if DEBUG
        _debugAsynchronousRequestCount++;
        try
        {
#endif
        ValidateKey(key);
        EnsureExists<T>(key);

        if (_operations.TryGetValue(key, out IResourceOperation? existingOperation))
        {
            if (existingOperation.ResourceType != typeof(T))
            {
                throw new ResourceLoadException(
                    key,
                    typeof(T),
                    $"同一资源正在按 {existingOperation.ResourceType.Name} 加载，不能同时请求 {typeof(T).Name}: {key.Value}");
            }

#if DEBUG
            existingOperation.IncrementDebugMergedRequestCount();
            _debugMergedRequestCount++;
#endif
            return (ResourceLoadOperation<T>)existingOperation.PublicOperation;
        }

        Error error = ResourceLoader.LoadThreadedRequest(
            key.Value,
            typeHint: string.Empty,
            useSubThreads: false,
            cacheMode: ResourceLoader.CacheMode.Reuse);

        if (error != Error.Ok)
        {
            throw new ResourceLoadException(
                key,
                typeof(T),
                $"无法启动 Godot 线程化加载，请求返回 {error}，资源: {key.Value}",
                error);
        }

        var operation = new ResourceOperation<T>(new ResourceLoadOperation<T>(key));
        _operations.Add(key, operation);
        return operation.Operation;
#if DEBUG
        }
        catch
        {
            RecordDebugHistory(key, typeof(T), ResourceDebugLoadMode.Asynchronous,
                ResourceLoadStatus.Failed, 1);
            _debugFailedRequestCount++;
            throw;
        }
#endif
    }

    internal static void Update()
    {
        if (!_initialized)
            return;

        MainThreadGuard.VerifyAccess();
        _updateBuffer.Clear();

        foreach (IResourceOperation operation in _operations.Values)
            _updateBuffer.Add(operation);

        for (int i = 0; i < _updateBuffer.Count; i++)
        {
            IResourceOperation operation = _updateBuffer[i];
            operation.Poll();

            if (operation.IsFinished)
            {
#if DEBUG
                RecordDebugOperationCompletion(operation);
#endif
                _operations.Remove(operation.Key);
                operation.PublishCompletion();
            }
        }

        _updateBuffer.Clear();
    }

    internal static void Shutdown()
    {
        if (!_initialized)
            return;

        MainThreadGuard.VerifyAccess();

        _updateBuffer.Clear();
        foreach (IResourceOperation operation in _operations.Values)
            _updateBuffer.Add(operation);
        _operations.Clear();
        _initialized = false;

        var exception = new OperationCanceledException("GoDoRuntime 关闭，资源加载操作已停止等待。底层 Godot 加载可能仍会完成。");
        for (int i = 0; i < _updateBuffer.Count; i++)
        {
            _updateBuffer[i].Fail(exception);
#if DEBUG
            RecordDebugOperationCompletion(_updateBuffer[i]);
#endif
            _updateBuffer[i].PublishCompletion();
        }

        _updateBuffer.Clear();
    }

    private static void VerifyReady()
    {
        MainThreadGuard.VerifyAccess();
        if (!_initialized)
            throw new InvalidOperationException("ResourceHub 尚未初始化。");
    }

    private static void ValidateKey(ResourceKey key)
    {
        if (!key.IsValid)
            throw new ArgumentException("ResourceKey 未初始化。", nameof(key));
    }

    private static void EnsureExists<T>(ResourceKey key) where T : Resource
    {
        if (!ResourceLoader.Exists(key.Value))
        {
            throw new ResourceLoadException(
                key,
                typeof(T),
                $"资源不存在或不是 Godot 可识别资源: {key.Value}");
        }
    }

    private interface IResourceOperation
    {
        ResourceKey Key { get; }
        Type ResourceType { get; }
        object PublicOperation { get; }
        bool IsFinished { get; }
        void Poll();
        void Fail(Exception exception);
        void PublishCompletion();
#if DEBUG
        ResourceLoadStatus DebugStatus { get; }
        float DebugProgress { get; }
        int DebugMergedRequestCount { get; }
        ulong DebugStartedTicks { get; }
        void IncrementDebugMergedRequestCount();
#endif
    }

    private sealed class ResourceOperation<T> : IResourceOperation where T : Resource
    {
        public ResourceLoadOperation<T> Operation { get; }
        public ResourceKey Key => Operation.Key;
        public Type ResourceType => typeof(T);
        public object PublicOperation => Operation;
        public bool IsFinished => Operation.IsFinished;

        public ResourceOperation(ResourceLoadOperation<T> operation)
        {
            Operation = operation;
        }

        public void Poll() => Operation.Poll();

        public void Fail(Exception exception) => Operation.Fail(exception);

        public void PublishCompletion() => Operation.PublishCompletion();
#if DEBUG
        public ResourceLoadStatus DebugStatus => Operation.Status;
        public float DebugProgress => Operation.Progress;
        public int DebugMergedRequestCount { get; private set; } = 1;
        public ulong DebugStartedTicks { get; } = Time.GetTicksMsec();

        public void IncrementDebugMergedRequestCount()
        {
            DebugMergedRequestCount++;
        }
#endif
    }

#if DEBUG
    internal static ResourceDebugSnapshot GetDebugSnapshot()
    {
        VerifyReady();

        var activeOperations = new ResourceDebugActiveEntry[_operations.Count];
        ulong currentTicks = Time.GetTicksMsec();
        int index = 0;
        foreach (IResourceOperation operation in _operations.Values)
        {
            activeOperations[index++] = new ResourceDebugActiveEntry(
                operation.Key,
                operation.ResourceType,
                operation.DebugStatus,
                operation.DebugProgress,
                operation.DebugMergedRequestCount,
                currentTicks - operation.DebugStartedTicks);
        }

        return new ResourceDebugSnapshot(
            activeOperations,
            _debugHistory.ToArray(),
            _debugSynchronousRequestCount,
            _debugAsynchronousRequestCount,
            _debugMergedRequestCount,
            _debugSucceededRequestCount,
            _debugFailedRequestCount);
    }

    private static void RecordDebugOperationCompletion(IResourceOperation operation)
    {
        ResourceLoadStatus status = operation.DebugStatus;
        RecordDebugHistory(operation.Key, operation.ResourceType,
            ResourceDebugLoadMode.Asynchronous, status, operation.DebugMergedRequestCount);
        if (status == ResourceLoadStatus.Completed)
            _debugSucceededRequestCount += operation.DebugMergedRequestCount;
        else
            _debugFailedRequestCount += operation.DebugMergedRequestCount;
    }

    private static void RecordDebugHistory(
        ResourceKey key,
        Type resourceType,
        ResourceDebugLoadMode mode,
        ResourceLoadStatus status,
        int mergedRequestCount)
    {
        if (_debugHistory.Count >= DebugHistoryCapacity)
            _debugHistory.Dequeue();

        _debugHistory.Enqueue(new ResourceDebugHistoryEntry(
            key, resourceType, mode, status, mergedRequestCount));
    }
#endif
}
