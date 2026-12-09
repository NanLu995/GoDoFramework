using System;
using System.Collections.Generic;
#if DEBUG
using System.Diagnostics;
#endif
using Godot;

#nullable enable

namespace GoDo;

/// <summary>
/// 基于 <see cref="PackedScene"/> 的 Godot 节点对象池。
/// <para>
/// 空闲节点保持在场景树外；<see cref="Acquire"/> 时加入调用方指定的父节点，
/// <see cref="Release"/> 时从场景树移除。所有方法只能在创建本池的线程调用。
/// 活动节点不得由外部直接 QueueFree，正常回收必须调用 <see cref="Release"/>；
/// Pool 关闭时会强制释放仍然活动的节点。
/// </para>
/// </summary>
/// <typeparam name="T">PackedScene 根节点的 C# 类型。</typeparam>
public sealed class NodePool<T> : IDisposable
#if DEBUG
    , INodePoolDebugSource
#endif
    where T : Node
{
    private readonly PackedScene _scene;
    private readonly Stack<T> _idleNodes;
    private readonly HashSet<T> _activeNodes = new(ReferenceEqualityComparer.Instance);
    private readonly int _idleCapacity;
#if DEBUG
    private const int MaxDebugTextLength = 256;
    private readonly Dictionary<T, NodePoolDebugLease> _debugActiveNodes =
        new(ReferenceEqualityComparer.Instance);
    private readonly string _debugScenePath;
#endif
    private bool _disposed;

    /// <summary>当前位于空闲区、可直接复用的节点数量。</summary>
    public int IdleCount => _idleNodes.Count;

    /// <summary>当前已经激活、尚未释放回空闲区的节点数量。</summary>
    public int ActiveCount => _activeNodes.Count;

    /// <summary>
    /// 创建一个节点池并按需预热。
    /// </summary>
    /// <param name="scene">根节点必须兼容 <typeparamref name="T"/> 的场景资源。</param>
    /// <param name="initialSize">创建时提前实例化的空闲节点数量。</param>
    /// <param name="idleCapacity">空闲区最多容纳的节点数量；超出后释放，不限制活动节点数量。</param>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程调用。</exception>
    public NodePool(PackedScene scene, int initialSize = 0, int idleCapacity = 32)
    {
        MainThreadGuard.VerifyAccess();
        _scene = scene ?? throw new ArgumentNullException(nameof(scene));

        if (initialSize < 0)
            throw new ArgumentOutOfRangeException(nameof(initialSize), "初始数量不能小于 0。");
        if (idleCapacity < 0)
            throw new ArgumentOutOfRangeException(nameof(idleCapacity), "空闲区容量不能小于 0。");
        if (initialSize > idleCapacity)
            throw new ArgumentException("初始数量不能大于空闲区容量。", nameof(initialSize));

        _idleCapacity = idleCapacity;
        _idleNodes = new Stack<T>(Math.Max(initialSize, 4));

        try
        {
            for (int i = 0; i < initialSize; i++)
                _idleNodes.Push(CreateInstance());
        }
        catch
        {
            FreeIdleNodes();
            throw;
        }

#if DEBUG
        _debugScenePath = TruncateDebugText(
            string.IsNullOrEmpty(_scene.ResourcePath) ? "<内存 PackedScene>" : _scene.ResourcePath);
        NodePoolDebugRegistry.Register(this);
#endif
    }

    internal int PrewarmTo(int targetCount)
    {
        VerifyThreadAccess();
        ThrowIfDisposed();

        if (targetCount < 0 || targetCount > _idleCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetCount),
                $"预热目标必须在 0 到 {_idleCapacity} 之间。");
        }

        int createCount = targetCount - (_activeNodes.Count + _idleNodes.Count);
        if (createCount <= 0)
            return 0;

        var createdNodes = new T[createCount];
        int createdCount = 0;
        try
        {
            for (; createdCount < createdNodes.Length; createdCount++)
                createdNodes[createdCount] = CreateInstance();
        }
        catch
        {
            for (int i = 0; i < createdCount; i++)
                FreeNode(createdNodes[i]);
            throw;
        }

        for (int i = 0; i < createdNodes.Length; i++)
            _idleNodes.Push(createdNodes[i]);
        return createdNodes.Length;
    }

    /// <summary>
    /// 激活一个节点并添加到指定父节点。
    /// </summary>
    /// <param name="parent">新节点进入场景树时使用的父节点。</param>
    /// <returns>已加入 <paramref name="parent"/> 的可用节点。</returns>
    /// <exception cref="ArgumentException">父节点已经失效或进入删除队列。</exception>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程调用，或节点激活失败。</exception>
    /// <exception cref="ObjectDisposedException">Pool 已关闭，或在节点激活期间被关闭。</exception>
    public T Acquire(Node parent)
    {
        VerifyThreadAccess();
        ThrowIfDisposed();

        if (parent == null)
            throw new ArgumentNullException(nameof(parent));
        if (!GodotObject.IsInstanceValid(parent) || parent.IsQueuedForDeletion())
            throw new ArgumentException("目标父节点已经失效或进入删除队列。", nameof(parent));

        T node = TakeIdleOrCreate();
        try
        {
            parent.AddChild(node);

            if (node.GetParent() != parent)
            {
                throw new InvalidOperationException(
                    $"无法将池化节点 {typeof(T).Name} 添加到目标父节点 {parent.Name}。");
            }
            ThrowIfDisposed();
        }
        catch
        {
            DetachFromParent(node);
            CacheOrFree(node);
            throw;
        }

        try
        {
            if (node is IPoolable poolable)
                poolable.OnAcquire();
        }
        catch (Exception exception)
        {
            DetachFromParent(node);
            FreeNode(node);

            throw new InvalidOperationException(
                $"池化节点 {typeof(T).Name} 的 OnAcquire 执行失败。",
                exception);
        }

        if (_disposed)
        {
            ForceFreeActiveNode(node);
            ThrowIfDisposed();
        }

        if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
        {
            if (GodotObject.IsInstanceValid(node))
                DetachFromParent(node);

            throw new InvalidOperationException(
                $"池化节点 {typeof(T).Name} 在 OnAcquire 后已失效或进入删除队列。");
        }

        _activeNodes.Add(node);
#if DEBUG
        _debugActiveNodes.Add(
            node,
            new NodePoolDebugLease(
                TruncateDebugText(node.Name.ToString()),
                node.GetInstanceId(),
                Stopwatch.GetTimestamp()));
#endif
        return node;
    }

    /// <summary>
    /// 释放一个由本池激活的节点，使其进入空闲区或销毁。
    /// </summary>
    /// <param name="node">由本池 <see cref="Acquire"/> 且尚未成功释放的活动节点。</param>
    /// <returns>成功释放返回 true；节点尚在激活、不属于本池或已经释放时返回 false。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程调用，或节点的 <see cref="IPoolable.OnRelease"/> 回调失败。</exception>
    /// <exception cref="ObjectDisposedException">Pool 已关闭。</exception>
    public bool Release(T node)
    {
        VerifyThreadAccess();
        ThrowIfDisposed();

        if (node == null)
            throw new ArgumentNullException(nameof(node));

        if (!_activeNodes.Remove(node))
        {
            ErrorHub.Warn(
                "尝试释放不属于本池或已经释放的节点",
                "Pool",
                context: $"Release<{typeof(T).Name}>");
            return false;
        }

#if DEBUG
        _debugActiveNodes.Remove(node);
#endif
        if (!GodotObject.IsInstanceValid(node))
        {
            ErrorHub.Warn(
                "活动节点已被外部释放，无法进入空闲区",
                "Pool",
                context: $"Release<{typeof(T).Name}>");
            return false;
        }

        if (node.IsQueuedForDeletion())
        {
            ErrorHub.Warn(
                "活动节点已被外部 QueueFree，无法进入空闲区",
                "Pool",
                context: $"Release<{typeof(T).Name}>");
            return false;
        }

        Exception? callbackException = null;
        try
        {
            if (node is IPoolable poolable)
                poolable.OnRelease();
        }
        catch (Exception exception)
        {
            callbackException = exception;
        }

        DetachFromParent(node);

        if (callbackException != null)
        {
            FreeNode(node);
            throw new InvalidOperationException(
                $"池化节点 {typeof(T).Name} 的 OnRelease 执行失败。",
                callbackException);
        }

        CacheOrFree(node);

        return true;
    }

    /// <summary>释放空闲区的全部节点，不影响当前活动节点。</summary>
    public void Clear()
    {
        VerifyThreadAccess();
        ThrowIfDisposed();
        FreeIdleNodes();
    }

    /// <summary>
    /// 先关闭本池并释放空闲区。仍处于活动状态的节点会执行一次尽力清理，
    /// 随后从场景树移除并释放。
    /// </summary>
    /// <exception cref="InvalidOperationException">首次关闭不在 Godot 主线程调用。</exception>
    public void Dispose()
    {
        if (_disposed)
            return;

        VerifyThreadAccess();
        _disposed = true;
#if DEBUG
        NodePoolDebugRegistry.Unregister(this);
        _debugActiveNodes.Clear();
#endif
        FreeIdleNodes();

        if (_activeNodes.Count > 0)
        {
            ErrorHub.Warn(
                "对象池关闭时仍有活动节点，将执行强制释放",
                "Pool",
                context: $"Dispose<{typeof(T).Name}> active={_activeNodes.Count}");

            T[] activeNodes = new T[_activeNodes.Count];
            _activeNodes.CopyTo(activeNodes);
            _activeNodes.Clear();

            for (int i = 0; i < activeNodes.Length; i++)
                ForceFreeActiveNode(activeNodes[i]);
        }
    }

    private T TakeIdleOrCreate()
    {
        while (_idleNodes.Count > 0)
        {
            T node = _idleNodes.Pop();
            if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion())
                return node;
        }

        return CreateInstance();
    }

    private T CreateInstance()
    {
        return _scene.Instantiate<T>();
    }

    private void CacheOrFree(T node)
    {
        if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
            return;

        if (!_disposed && _idleNodes.Count < _idleCapacity)
            _idleNodes.Push(node);
        else
            FreeNode(node);
    }

    private void FreeIdleNodes()
    {
        while (_idleNodes.Count > 0)
            FreeNode(_idleNodes.Pop());
    }

    private static void FreeNode(T node)
    {
        if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion())
            node.QueueFree();
    }

    private static void ForceFreeActiveNode(T node)
    {
        if (!GodotObject.IsInstanceValid(node))
            return;

        if (!node.IsQueuedForDeletion() && node is IPoolable poolable)
        {
            try
            {
                poolable.OnRelease();
            }
            catch (Exception exception)
            {
                ErrorHub.Report(
                    exception,
                    "Pool",
                    context: $"Dispose.OnRelease<{typeof(T).Name}>");
            }
        }

        DetachFromParent(node);
        FreeNode(node);
    }

    private static void DetachFromParent(T node)
    {
        Node? parent = node.GetParent();
        if (parent != null && GodotObject.IsInstanceValid(parent))
            parent.RemoveChild(node);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void VerifyThreadAccess()
    {
        MainThreadGuard.VerifyAccess();
    }

#if DEBUG
    NodePoolDebugEntry INodePoolDebugSource.GetDebugEntry()
    {
        return new NodePoolDebugEntry(
            typeof(T).Name,
            _idleNodes.Count,
            _activeNodes.Count,
            _idleCapacity);
    }

    void INodePoolDebugSource.AppendDebugActiveEntries(
        List<NodePoolDebugActiveEntry> entries,
        int maximumCount)
    {
        foreach (KeyValuePair<T, NodePoolDebugLease> pair in _debugActiveNodes)
        {
            if (entries.Count >= maximumCount)
                return;

            entries.Add(CreateDebugActiveEntry(pair.Key, pair.Value));
        }
    }

    private NodePoolDebugActiveEntry CreateDebugActiveEntry(T node, NodePoolDebugLease lease)
    {
        string nodeName = lease.NodeName;
        string parentName = string.Empty;
        string parentPath = string.Empty;
        ulong parentInstanceId = 0;
        NodePoolDebugActiveStatus status;

        if (!GodotObject.IsInstanceValid(node))
        {
            status = NodePoolDebugActiveStatus.Invalid;
        }
        else
        {
            nodeName = TruncateDebugText(node.Name.ToString());
            Node? parent = node.GetParent();
            bool hasValidParent = GodotObject.IsInstanceValid(parent);
            if (hasValidParent)
            {
                parentName = TruncateDebugText(parent!.Name.ToString());
                parentPath = TruncateDebugText(
                    parent.IsInsideTree() ? parent.GetPath().ToString() : parentName);
                parentInstanceId = parent.GetInstanceId();
            }

            status = node.IsQueuedForDeletion()
                ? NodePoolDebugActiveStatus.QueuedForDeletion
                : !hasValidParent
                    ? NodePoolDebugActiveStatus.Detached
                    : NodePoolDebugActiveStatus.Active;
        }

        return new NodePoolDebugActiveEntry(
            typeof(T).Name,
            _debugScenePath,
            nodeName,
            lease.NodeInstanceId,
            parentName,
            parentPath,
            parentInstanceId,
            status,
            Stopwatch.GetElapsedTime(lease.AcquiredTimestamp));
    }

    private static string TruncateDebugText(string value) =>
        value.Length <= MaxDebugTextLength ? value : value[..MaxDebugTextLength];

    private readonly struct NodePoolDebugLease
    {
        public string NodeName { get; }
        public ulong NodeInstanceId { get; }
        public long AcquiredTimestamp { get; }

        public NodePoolDebugLease(string nodeName, ulong nodeInstanceId, long acquiredTimestamp)
        {
            NodeName = nodeName;
            NodeInstanceId = nodeInstanceId;
            AcquiredTimestamp = acquiredTimestamp;
        }
    }
#endif
}
