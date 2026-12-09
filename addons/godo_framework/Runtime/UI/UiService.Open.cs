using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    /// <inheritdoc />
    public Control Open(UiId id)
    {
        VerifyReady();
        PruneInvalidEntries();
        UiRuntimeConfigEntry entry = _config.Get(id);
        if (entry.InstanceMode == UiInstanceMode.Single && HasOpenOrOpeningSingleInstance(id))
            throw new InvalidOperationException($"Single UI 已经打开：{id.Value}");

        VerifyLayer(entry.Layer);
        Control view = TakeCachedOrInstantiate(id, entry);
        _layers.Mount(this, view, entry.Key, entry.Layer);
        return RegisterConfiguredView(view, id, entry, out _);
    }

    /// <inheritdoc />
    public TView Open<TView>(UiId id, Action<TView>? configure = null)
        where TView : Control => OpenConfiguredView(id, configure, out _);

    internal TView OpenConfiguredView<TView>(UiId id, Action<TView>? configure, out ulong openingId)
        where TView : Control
    {
        VerifyReady();
        PruneInvalidEntries();
        UiRuntimeConfigEntry entry = _config.Get(id);
        if (entry.InstanceMode == UiInstanceMode.Single && HasOpenOrOpeningSingleInstance(id))
            throw new InvalidOperationException($"Single UI 已经打开：{id.Value}");

        VerifyLayer(entry.Layer);
        TView view = TakeCachedOrInstantiate<TView>(id, entry);
        ConfigureAndMount(view, entry.Key, entry.Layer, configure);
        return RegisterConfiguredView(view, id, entry, out openingId);
    }

    /// <inheritdoc />
    public Task<TView> OpenAsync<TView>(
        UiId id,
        Action<TView>? configure = null,
        Action<float>? onProgress = null,
        CancellationToken cancellationToken = default)
        where TView : Control
    {
        VerifyReady();
        PruneInvalidEntries();
        UiRuntimeConfigEntry entry = _config.Get(id);
        bool isSingle = entry.InstanceMode == UiInstanceMode.Single;
        if (isSingle && HasOpenOrOpeningSingleInstance(id))
            throw new InvalidOperationException($"Single UI 已经打开或正在打开：{id.Value}");
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<TView>(cancellationToken);
        var request = new UiOpenRequest<TView>(
            id, entry.Key, entry.Layer, configure, onProgress, cancellationToken);
        return UiOpenPipeline.Open(this, request, _cache.Contains(id), entry);
    }

    /// <inheritdoc />
    public Control Open(ResourceKey key, UiLayer layer)
    {
        VerifyReady();
        PruneInvalidEntries();
        VerifyLayer(layer);
        Control view = UiViewFactory.InstantiateView(key);
        _layers.Mount(this, view, key, layer);
        RestoreOpenedFocus(view, layer);
        return view;
    }

    /// <inheritdoc />
    public TView Open<TView>(ResourceKey key, UiLayer layer, Action<TView>? configure = null)
        where TView : Control
    {
        VerifyReady();
        PruneInvalidEntries();
        VerifyLayer(layer);
        TView view = UiViewFactory.InstantiateView<TView>(key);
        ConfigureAndMount(view, key, layer, configure);
        RestoreOpenedFocus(view, layer);
        return view;
    }

    /// <inheritdoc />
    public Task<TView> OpenAsync<TView>(
        ResourceKey key,
        UiLayer layer,
        Action<TView>? configure = null,
        Action<float>? onProgress = null,
        CancellationToken cancellationToken = default)
        where TView : Control
    {
        VerifyReady();
        PruneInvalidEntries();
        VerifyLayer(layer);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<TView>(cancellationToken);

        var request = new UiOpenRequest<TView>(
            default, key, layer, configure, onProgress, cancellationToken);
        return UiOpenPipeline.Open(this, request, fromCache: false);
    }

    private Control TakeCachedOrInstantiate(UiId id, UiRuntimeConfigEntry entry) =>
        _cache.Take(id, _focus) ?? UiViewFactory.InstantiateView(entry.Key);

    private TView TakeCachedOrInstantiate<TView>(UiId id, UiRuntimeConfigEntry entry)
        where TView : Control
    {
        _cache.VerifyViewType<TView>(id, entry.Key);
        return UiViewFactory.CastView<TView>(TakeCachedOrInstantiate(id, entry), entry.Key);
    }

    private TView RegisterConfiguredView<TView>(
        TView view,
        UiId id,
        UiRuntimeConfigEntry entry,
        out ulong openingId)
        where TView : Control
    {
        openingId = ++_lastOpeningId;
        _configuredOpenings.Add(view, new ConfiguredOpening(id, openingId));
        if (!entry.ReuseInstance || view is not IPoolable poolable)
        {
            RestoreOpenedFocus(view, entry.Layer);
            return view;
        }

        try
        {
            poolable.OnAcquire();
            RestoreOpenedFocus(view, entry.Layer);
            return view;
        }
        catch (Exception exception)
        {
            DiscardManagedView(view);
            throw new UiOpenException(
                entry.Key,
                UiOpenPhase.Committing,
                $"复用 UI 的 OnAcquire 执行失败：{id.Value}",
                exception);
        }
    }

    private TView ConfigureAndMount<TView>(
        TView view,
        ResourceKey key,
        UiLayer layer,
        Action<TView>? configure)
        where TView : Control
    {
        try
        {
            configure?.Invoke(view);
        }
        catch
        {
            _focus.Forget(view);
            view.QueueFree();
            throw;
        }

        _layers.Mount(this, view, key, layer);
        return view;
    }

    private sealed class UiOpenCancellation
    {
        private static readonly CancellationToken ServiceCancellationToken = new(true);
        private readonly TaskCompletionSource _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationToken _callerToken;
        private int _requested;
#if DEBUG
        public UiDebugOpenPhase DebugPhase { get; private set; } = UiDebugOpenPhase.Loading;
        public UiDebugOpenCancellationOrigin DebugCancellationOrigin { get; private set; }
        public ulong DebugStartedTicks { get; } = Time.GetTicksMsec();
        public string DebugSourceDisplayName { get; }
        public string DebugSourceFullName { get; }
        public bool DebugIsCancellationRequested => Volatile.Read(ref _requested) != 0;
#endif

#if DEBUG
        public UiOpenCancellation(
            CancellationToken callerToken,
            string debugSourceDisplayName,
            string debugSourceFullName)
        {
            _callerToken = callerToken;
            DebugSourceDisplayName = debugSourceDisplayName;
            DebugSourceFullName = debugSourceFullName;
        }
#else
        public UiOpenCancellation(CancellationToken callerToken)
        {
            _callerToken = callerToken;
        }
#endif

        public Task Completion => _completion.Task;

        public bool RequestFromService()
        {
#if DEBUG
            return Request(ServiceCancellationToken, UiDebugOpenCancellationOrigin.Service);
#else
            return Request(ServiceCancellationToken);
#endif
        }

        public bool RequestFromLifecycle()
        {
#if DEBUG
            return Request(ServiceCancellationToken, UiDebugOpenCancellationOrigin.Lifecycle);
#else
            return Request(ServiceCancellationToken);
#endif
        }

        public void RequestFromCaller()
        {
#if DEBUG
            _ = Request(_callerToken, UiDebugOpenCancellationOrigin.Caller);
#else
            _ = Request(_callerToken);
#endif
        }

#if DEBUG
        public void SetDebugPhase(UiDebugOpenPhase phase) => DebugPhase = phase;
#endif

        public void ThrowIfCancellationRequested()
        {
            if (_completion.Task.IsCanceled)
                _completion.Task.GetAwaiter().GetResult();
        }

        private bool Request(CancellationToken cancellationToken)
        {
            if (Interlocked.Exchange(ref _requested, 1) != 0)
                return false;

            _completion.TrySetCanceled(cancellationToken);
            return true;
        }

#if DEBUG
        private bool Request(
            CancellationToken cancellationToken,
            UiDebugOpenCancellationOrigin origin)
        {
            if (Interlocked.Exchange(ref _requested, 1) != 0)
                return false;

            DebugCancellationOrigin = origin;
            _completion.TrySetCanceled(cancellationToken);
            return true;
        }
#endif
    }

    private static void VerifyLayer(UiLayer layer)
    {
        if (layer is not UiLayer.Scene and not UiLayer.View and not UiLayer.Modal and not UiLayer.Overlay)
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "未知 UI 层。");
    }

    private bool HasOpenOrOpeningSingleInstance(UiId id) =>
        HasOpenInstance(id) || _openTracker.Contains(id);

    private static class UiViewFactory
    {
        public static Control InstantiateView(ResourceKey key)
        {
            try
            {
                PackedScene scene = ResourceHub.Load<PackedScene>(key);
                return InstantiateView(scene, key);
            }
            catch (Exception exception) when (exception is not UiOpenException)
            {
                throw new UiOpenException(
                    key,
                    UiOpenPhase.Loading,
                    $"UI 场景无法打开: {key.Value}",
                    exception);
            }
        }

        public static Control InstantiateView(PackedScene scene, ResourceKey key)
        {
            try
            {
                if (!scene.CanInstantiate())
                    throw new InvalidOperationException("PackedScene 不包含可实例化的节点。");

                Node node = scene.Instantiate();
                if (node is Control control)
                    return control;

                node.QueueFree();
                throw new InvalidOperationException("UI 场景根节点必须继承 Control。");
            }
            catch (Exception exception) when (exception is not UiOpenException)
            {
                throw new UiOpenException(
                    key,
                    UiOpenPhase.Preparing,
                    $"UI 场景无法打开：{key.Value}",
                    exception);
            }
        }

        public static TView InstantiateView<TView>(ResourceKey key)
            where TView : Control
        {
            Control view = InstantiateView(key);
            return CastView<TView>(view, key);
        }

        public static TView InstantiateView<TView>(PackedScene scene, ResourceKey key)
            where TView : Control
        {
            Control view = InstantiateView(scene, key);
            return CastView<TView>(view, key);
        }

        public static TView CastView<TView>(Control view, ResourceKey key)
            where TView : Control
        {
            if (view is TView typedView)
                return typedView;

            UiOpenException exception = CreateViewTypeMismatchException<TView>(view, key);
            view.QueueFree();
            throw exception;
        }

        public static UiOpenException CreateViewTypeMismatchException<TView>(
            Control view,
            ResourceKey key)
            where TView : Control =>
            new(
                key,
                UiOpenPhase.Preparing,
                $"UI 场景根节点类型不匹配，期望 {typeof(TView).FullName}，实际 {view.GetType().FullName}: {key.Value}");
    }
}
