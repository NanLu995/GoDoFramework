using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>
/// 管理屏幕空间 UI 的显示层、生命周期与返回顺序。
/// <para>本服务必须位于场景树中，并且所有调用都必须发生在 Godot 主线程。</para>
/// <para>
/// View 与 Modal 会隔离并恢复受管理 UI 的键盘/手柄焦点，但不会自动推断首次打开界面的默认焦点。
/// </para>
/// </summary>
public sealed partial class UiService : Node, IUiService
{
    private readonly UiLayerController _layers = new();
    private readonly UiConfigRegistry _config = new();
    private readonly Dictionary<Control, ConfiguredOpening> _configuredOpenings = new();
    private readonly UiOpenTracker _openTracker = new();
    private readonly UiInstanceCache _cache = new();
    private UiRoot? _root;
    private int _sceneVersion;
    private ulong _lastOpeningId;

    internal void Initialize(UiRoot root)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(root);
        if (_root != null)
            throw new InvalidOperationException("UiService 已经完成初始化。");
        if (!IsInsideTree() || !root.IsInsideTree() || !root.IsInitialized)
            throw new InvalidOperationException("UiService 和 UiRoot 必须完成场景树初始化。");

        _root = root;
        EventChannel.Bind<FrameworkMainSceneChangedEvent>(this, OnMainSceneChanged);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        _openTracker.CancelAll(lifecycle: true);
        ClearCachedInstancesCore();
        _layers.SceneViews.Clear();
        _layers.Views.Clear();
        _layers.Modals.Clear();
        _layers.Overlays.Clear();
        _config.Clear();
        _configuredOpenings.Clear();
        _openTracker.Clear();
        _focus.Clear();
#if DEBUG
        _debug.ClearKeys();
#endif
        _root = null;
    }

    /// <inheritdoc />
    public void LoadUiConfig(ResourceKey key)
    {
        VerifyReady();
        PruneInvalidEntries();
        if (_layers.SceneViews.Count > 0 || _layers.Views.Count > 0 || _layers.Modals.Count > 0 ||
            _layers.Overlays.Count > 0 ||
            _openTracker.HasConfiguredRequests)
        {
            throw new InvalidOperationException("存在已打开或正在打开的受管理 UI 时不能替换 UiConfig。");
        }

        Dictionary<UiId, UiRuntimeConfigEntry> entries = UiConfigRegistry.LoadEntries(key);
        ClearCachedInstancesCore();
        _config.Replace(entries);
    }

    /// <inheritdoc />
    public bool IsOpen(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);
        return HasOpenInstance(id);
    }

    /// <inheritdoc />
    public int GetOpenCount(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);

        int count = 0;
        foreach (ConfiguredOpening opening in _configuredOpenings.Values)
        {
            if (opening.Id == id)
                count++;
        }

        return count;
    }

    /// <inheritdoc />
    public bool IsOpening(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        _ = _config.Get(id);
        return _openTracker.Contains(id);
    }

    /// <inheritdoc />
    public int GetOpeningCount(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        _ = _config.Get(id);
        return _openTracker.Count(id);
    }

    /// <inheritdoc />
    public int CancelOpenRequests(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        _ = _config.Get(id);
        return _openTracker.Cancel(id);
    }

    /// <inheritdoc />
    public int CancelOpenRequests(UiLayer layer)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        VerifyLayer(layer);
        return _openTracker.CancelLayer(layer, _config);
    }

    /// <inheritdoc />
    public bool TryGetTop(UiId id, out Control? view)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);

        view = FindTopmostById(id);
        return view is not null;
    }

    /// <inheritdoc />
    public bool TryGetTop<TView>(UiId id, out TView? view)
        where TView : Control
    {
        if (!TryGetTop(id, out Control? control))
        {
            view = null;
            return false;
        }

        Control openView = control!;
        if (openView is TView typedView)
        {
            view = typedView;
            return true;
        }

        throw new InvalidCastException(
            $"UI 根节点类型不匹配，期望 {typeof(TView).FullName}，实际 {openView.GetType().FullName}：{id.Value}");
    }

    /// <inheritdoc />
    public bool TryGetTop(UiLayer layer, out Control? view)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();

        view = layer switch
        {
            UiLayer.Scene => _layers.SceneViews.Count > 0 ? _layers.SceneViews[^1] : null,
            UiLayer.View => _layers.Views.Count > 0 ? _layers.Views[^1] : null,
            UiLayer.Modal => _layers.Modals.Count > 0 ? _layers.Modals[^1].View : null,
            UiLayer.Overlay => _layers.Overlays.Count > 0 ? _layers.Overlays[^1] : null,
            _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "未知 UI 层。")
        };
        return view is not null;
    }

    private int FindModalIndex(Control view)
    {
        for (int i = _layers.Modals.Count - 1; i >= 0; i--)
        {
            if (_layers.Modals[i].View == view)
                return i;
        }

        return -1;
    }

    private Control? FindTopmostById(UiId id)
    {
        for (int i = _layers.Overlays.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Overlays[i], id))
                return _layers.Overlays[i];
        }

        for (int i = _layers.Modals.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Modals[i].View, id))
                return _layers.Modals[i].View;
        }

        for (int i = _layers.Views.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Views[i], id))
                return _layers.Views[i];
        }

        for (int i = _layers.SceneViews.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.SceneViews[i], id))
                return _layers.SceneViews[i];
        }

        return null;
    }

    private bool HasOpenInstance(UiId id) => FindTopmostById(id) is not null;

    private bool HasId(Control view, UiId id) =>
        _configuredOpenings.TryGetValue(view, out ConfiguredOpening opening) && opening.Id == id;

    private void RemoveMetadata(Control view, bool preserveFocusState = false)
    {
        _configuredOpenings.Remove(view);
        if (!preserveFocusState)
            _focus.Forget(view);
#if DEBUG
        _debug.RemoveKey(view);
#endif
    }

    private void OnMainSceneChanged(FrameworkMainSceneChangedEvent _)
    {
        _sceneVersion++;
        _openTracker.CancelLayer(UiLayer.Scene, _config, lifecycle: true);
        for (int i = _layers.SceneViews.Count - 1; i >= 0; i--)
            _layers.CloseSceneAt(this, i, allowReuse: false);
        ClearCachedInstancesCore(UiLayer.Scene);
    }

    private void VerifyReady()
    {
        MainThreadGuard.VerifyAccess();
        if (!IsInsideTree() || !IsInstanceValid(_root) || !_root.IsInitialized)
            throw new InvalidOperationException("UiService 必须完成 UiRoot 初始化后才能使用。");
    }

    private readonly record struct ConfiguredOpening(UiId Id, ulong OpeningId);
}
