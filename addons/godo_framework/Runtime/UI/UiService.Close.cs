using System;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    /// <inheritdoc />
    public void Close(Control view)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        VerifyReady();
        PruneInvalidEntries();
        if (!IsInstanceValid(view))
            throw new InvalidOperationException("目标 UI 已经释放，不再受服务管理。");

        if (!TryCloseManaged(view))
            throw new InvalidOperationException("目标 UI 不受服务管理。");
    }

    /// <inheritdoc />
    public bool TryClose(Control view)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        VerifyReady();
        PruneInvalidEntries();
        return IsInstanceValid(view) && TryCloseManaged(view);
    }

    internal void CloseConfiguredOpening(Control view, ulong openingId)
    {
        if (_configuredOpenings.TryGetValue(view, out ConfiguredOpening opening) && opening.OpeningId == openingId)
            TryClose(view);
    }

    /// <inheritdoc />
    public bool TryClose(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);

        Control? view = FindTopmostById(id);
        return view is not null && TryCloseManaged(view);
    }

    /// <inheritdoc />
    public int CloseAll(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);

        int closed = 0;
        for (int i = _layers.Overlays.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Overlays[i], id))
            {
                _layers.CloseOverlayAt(this, i);
                closed++;
            }
        }

        for (int i = _layers.Modals.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Modals[i].View, id))
            {
                _layers.CloseModalAt(this, i);
                closed++;
            }
        }

        for (int i = _layers.Views.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.Views[i], id))
            {
                _layers.CloseViewAt(this, i);
                closed++;
            }
        }

        for (int i = _layers.SceneViews.Count - 1; i >= 0; i--)
        {
            if (HasId(_layers.SceneViews[i], id))
            {
                _layers.CloseSceneAt(this, i);
                closed++;
            }
        }

        return closed;
    }

    /// <inheritdoc />
    public int CloseAll(UiLayer layer)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        return CloseAllLayer(layer);
    }

    /// <inheritdoc />
    public int CloseTo(Control view)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        VerifyReady();
        PruneInvalidEntries();
        if (!IsInstanceValid(view))
            throw new InvalidOperationException("目标 UI 已经释放，不再受服务管理。");

        return CloseToManaged(view);
    }

    /// <inheritdoc />
    public int CloseTo(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();
        _ = _config.Get(id);

        Control? view = FindTopmostById(id);
        if (view is null)
            throw new InvalidOperationException($"指定 UI 当前没有打开：{id.Value}");

        return CloseToManaged(view);
    }

    /// <inheritdoc />
    public bool TryGoBack()
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        PruneInvalidEntries();

        if (_layers.Modals.Count > 0)
        {
            _layers.CloseModalAt(this, _layers.Modals.Count - 1);
            return true;
        }

        if (_layers.Views.Count > 0)
        {
            _layers.CloseViewAt(this, _layers.Views.Count - 1);
            return true;
        }

        return false;
    }

    private void PruneInvalidEntries()
    {
        bool restoreFocus = false;
        for (int i = _layers.SceneViews.Count - 1; i >= 0; i--)
        {
            Control view = _layers.SceneViews[i];
            if (IsInstanceValid(view))
                continue;

            _layers.SceneViews.RemoveAt(i);
            RemoveMetadata(view);
        }

        bool restorePreviousView = _layers.Views.Count > 0 && !IsInstanceValid(_layers.Views[^1]);
        restoreFocus |= restorePreviousView;
        for (int i = _layers.Views.Count - 1; i >= 0; i--)
        {
            Control view = _layers.Views[i];
            if (IsInstanceValid(view))
                continue;

            _layers.Views.RemoveAt(i);
            RemoveMetadata(view);
        }

        if (restorePreviousView && _layers.Views.Count > 0)
            _layers.Views[^1].Show();

        for (int i = _layers.Modals.Count - 1; i >= 0; i--)
        {
            ModalEntry entry = _layers.Modals[i];
            bool viewValid = IsInstanceValid(entry.View);
            bool hostValid = IsInstanceValid(entry.Host);
            if (viewValid && hostValid)
                continue;

            restoreFocus |= i == _layers.Modals.Count - 1;
            _layers.Modals.RemoveAt(i);
            RemoveMetadata(entry.View);
            if (hostValid)
                entry.Host.QueueFree();
            else if (viewValid)
                entry.View.QueueFree();
        }

        for (int i = _layers.Overlays.Count - 1; i >= 0; i--)
        {
            Control overlay = _layers.Overlays[i];
            if (IsInstanceValid(overlay))
                continue;

            _layers.Overlays.RemoveAt(i);
            RemoveMetadata(overlay);
        }

        if (restoreFocus && GetViewport().GuiGetFocusOwner() is null)
            RestoreActiveFocus();
    }

    private bool TryCloseManaged(Control view)
    {
        int overlayIndex = _layers.Overlays.IndexOf(view);
        if (overlayIndex >= 0)
        {
            _layers.CloseOverlayAt(this, overlayIndex);
            return true;
        }

        int sceneIndex = _layers.SceneViews.IndexOf(view);
        if (sceneIndex >= 0)
        {
            _layers.CloseSceneAt(this, sceneIndex);
            return true;
        }

        int modalIndex = FindModalIndex(view);
        if (modalIndex >= 0)
        {
            _layers.CloseModalAt(this, modalIndex);
            return true;
        }

        int viewIndex = _layers.Views.IndexOf(view);
        if (viewIndex >= 0)
        {
            _layers.CloseViewAt(this, viewIndex);
            return true;
        }

        return false;
    }

    private int CloseToManaged(Control view)
    {
        int overlayIndex = _layers.Overlays.IndexOf(view);
        if (overlayIndex >= 0)
        {
            int closed = 0;
            while (_layers.Overlays.Count - 1 > overlayIndex)
            {
                _layers.CloseOverlayAt(this, _layers.Overlays.Count - 1);
                closed++;
            }

            return closed;
        }

        int modalIndex = FindModalIndex(view);
        if (modalIndex >= 0)
        {
            int closed = CloseAllLayer(UiLayer.Overlay);
            while (_layers.Modals.Count - 1 > modalIndex)
            {
                _layers.CloseModalAt(this, _layers.Modals.Count - 1);
                closed++;
            }

            return closed;
        }

        int viewIndex = _layers.Views.IndexOf(view);
        if (viewIndex >= 0)
        {
            int closed =
                CloseAllLayer(UiLayer.Overlay) +
                CloseAllLayer(UiLayer.Modal);
            while (_layers.Views.Count - 1 > viewIndex)
            {
                _layers.CloseViewAt(this, _layers.Views.Count - 1);
                closed++;
            }

            return closed;
        }

        if (_layers.SceneViews.IndexOf(view) >= 0)
        {
            return
                CloseAllLayer(UiLayer.Overlay) +
                CloseAllLayer(UiLayer.Modal) +
                CloseAllLayer(UiLayer.View);
        }

        throw new InvalidOperationException("目标 UI 不受服务管理。");
    }

    private int CloseAllLayer(UiLayer layer)
    {
        int closed = 0;
        switch (layer)
        {
            case UiLayer.Scene:
                while (_layers.SceneViews.Count > 0)
                {
                    _layers.CloseSceneAt(this, _layers.SceneViews.Count - 1);
                    closed++;
                }
                break;

            case UiLayer.View:
                while (_layers.Views.Count > 0)
                {
                    _layers.CloseViewAt(this, _layers.Views.Count - 1);
                    closed++;
                }
                break;

            case UiLayer.Modal:
                while (_layers.Modals.Count > 0)
                {
                    _layers.CloseModalAt(this, _layers.Modals.Count - 1);
                    closed++;
                }
                break;

            case UiLayer.Overlay:
                while (_layers.Overlays.Count > 0)
                {
                    _layers.CloseOverlayAt(this, _layers.Overlays.Count - 1);
                    closed++;
                }
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(layer), layer, "未知 UI 层。");
        }

        return closed;
    }

    private void ReleaseOrFreeView(Control view, bool allowReuse)
    {
        bool reuseInstance =
            _configuredOpenings.TryGetValue(view, out ConfiguredOpening opening) &&
            _config.TryGet(opening.Id, out UiRuntimeConfigEntry entry) &&
            entry.ReuseInstance;
        Exception? releaseException = null;
        if (reuseInstance && view is IPoolable poolable)
        {
            try
            {
                poolable.OnRelease();
            }
            catch (Exception exception)
            {
                releaseException = exception;
            }
        }

        bool cacheInstance = reuseInstance && allowReuse && releaseException is null;
        RemoveMetadata(view, preserveFocusState: cacheInstance);
        if (cacheInstance)
        {
            Node? parent = view.GetParent();
            if (parent != null && IsInstanceValid(parent))
                parent.RemoveChild(view);
            view.Hide();
            _cache.Store(opening.Id, view);
            return;
        }

        view.QueueFree();
        if (releaseException is not null)
        {
            throw new InvalidOperationException(
                $"复用 UI 的 OnRelease 执行失败：{opening.Id.Value}",
                releaseException);
        }
    }

    private void DiscardManagedView(Control view)
    {
        int overlayIndex = _layers.Overlays.IndexOf(view);
        if (overlayIndex >= 0)
        {
            _layers.Overlays.RemoveAt(overlayIndex);
            RemoveMetadata(view);
            view.QueueFree();
            return;
        }

        int sceneIndex = _layers.SceneViews.IndexOf(view);
        if (sceneIndex >= 0)
        {
            _layers.SceneViews.RemoveAt(sceneIndex);
            RemoveMetadata(view);
            view.QueueFree();
            return;
        }

        int modalIndex = FindModalIndex(view);
        if (modalIndex >= 0)
        {
            bool wasTop = modalIndex == _layers.Modals.Count - 1;
            ModalEntry modal = _layers.Modals[modalIndex];
            _layers.Modals.RemoveAt(modalIndex);
            RemoveMetadata(view);
            modal.Host.QueueFree();
            if (wasTop)
                RestoreActiveFocus();
            return;
        }

        int viewIndex = _layers.Views.IndexOf(view);
        if (viewIndex >= 0)
        {
            bool wasTop = viewIndex == _layers.Views.Count - 1;
            _layers.Views.RemoveAt(viewIndex);
            RemoveMetadata(view);
            view.QueueFree();
            if (wasTop && _layers.Views.Count > 0)
                _layers.Views[^1].Show();
            if (wasTop)
                RestoreActiveFocus();
        }
    }
}
