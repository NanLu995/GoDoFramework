using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    private readonly UiFocusManager _focus = new();

    private void PrepareFocusForOpen(UiLayer layer)
    {
        if (!ShouldManageFocusForOpen(layer))
            return;

        Viewport viewport = GetViewport();
        Control? focusOwner = viewport.GuiGetFocusOwner();
        if (focusOwner is null)
            return;

        Control? managedView = FindManagedFocusView(focusOwner);
        if (managedView is null)
            return;

        _focus.RememberAndRelease(viewport, managedView, focusOwner);
    }

    private void RestoreOpenedFocus(Control view, UiLayer layer)
    {
        if (ShouldManageFocusForOpen(layer))
            _focus.TryRestore(view);
    }

    private bool ShouldManageFocusForOpen(UiLayer layer) =>
        layer == UiLayer.Modal ||
        layer == UiLayer.View && _layers.Modals.Count == 0;

    private void RestoreActiveFocus()
    {
        if (GetViewport().GuiGetFocusOwner() is not null)
            return;

        Control? activeView =
            _layers.Modals.Count > 0
                ? _layers.Modals[^1].View
                : _layers.Views.Count > 0
                    ? _layers.Views[^1]
                    : _layers.SceneViews.Count > 0
                        ? _layers.SceneViews[^1]
                        : null;
        if (activeView is not null)
            _focus.TryRestore(activeView);
    }

    private Control? FindManagedFocusView(Control focusOwner)
    {
        for (int index = _layers.Modals.Count - 1; index >= 0; index--)
        {
            if (UiFocusManager.Contains(_layers.Modals[index].View, focusOwner))
                return _layers.Modals[index].View;
        }

        for (int index = _layers.Views.Count - 1; index >= 0; index--)
        {
            if (UiFocusManager.Contains(_layers.Views[index], focusOwner))
                return _layers.Views[index];
        }

        for (int index = _layers.SceneViews.Count - 1; index >= 0; index--)
        {
            if (UiFocusManager.Contains(_layers.SceneViews[index], focusOwner))
                return _layers.SceneViews[index];
        }

        return null;
    }

    private sealed class UiFocusManager
    {
        private readonly Dictionary<Control, Control> _lastFocusedControls = new();

        public void Clear() => _lastFocusedControls.Clear();

        public void Forget(Control view) => _lastFocusedControls.Remove(view);

        public void RememberAndRelease(Viewport viewport, Control view, Control focusOwner)
        {
            _lastFocusedControls[view] = focusOwner;
            viewport.GuiReleaseFocus();
        }

        public bool PrepareForClose(Viewport viewport, Control view, bool restoreWhenNoFocus)
        {
            Control? focusOwner = viewport.GuiGetFocusOwner();
            if (focusOwner is null)
                return restoreWhenNoFocus;
            if (!Contains(view, focusOwner))
                return false;

            RememberAndRelease(viewport, view, focusOwner);
            return true;
        }

        public void TryRestore(Control view)
        {
            if (!_lastFocusedControls.TryGetValue(view, out Control? focusTarget))
                return;

            if (!IsInstanceValid(view) ||
                !IsInstanceValid(focusTarget) ||
                focusTarget.IsQueuedForDeletion() ||
                !focusTarget.IsInsideTree() ||
                !focusTarget.IsVisibleInTree() ||
                focusTarget is BaseButton { Disabled: true } ||
                focusTarget.GetFocusModeWithOverride() == Control.FocusModeEnum.None ||
                !Contains(view, focusTarget))
            {
                _lastFocusedControls.Remove(view);
                return;
            }

            focusTarget.GrabFocus();
        }

        public static bool Contains(Control view, Control focusTarget) =>
            view == focusTarget || view.IsAncestorOf(focusTarget);
    }
}
