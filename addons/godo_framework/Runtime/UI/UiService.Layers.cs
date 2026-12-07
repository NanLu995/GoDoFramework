using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    private sealed class UiLayerController
    {
        public readonly List<Control> SceneViews = new();
        public readonly List<Control> Views = new();
        public readonly List<ModalEntry> Modals = new();
        public readonly List<Control> Overlays = new();

        public Control Mount(UiService service, Control view, ResourceKey key, UiLayer layer)
        {
            service.PrepareFocusForOpen(layer);
            try
            {
                return layer switch
                {
                    UiLayer.Scene => MountSceneView(service, view, key),
                    UiLayer.View => MountStackView(service, view, key),
                    UiLayer.Modal => MountModal(service, view, key),
                    UiLayer.Overlay => MountOverlay(service, view, key),
                    _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "未知 UI 层。")
                };
            }
            catch
            {
                service._focus.Forget(view);
                service.RestoreActiveFocus();
                throw;
            }
        }

        private Control MountSceneView(UiService service, Control view, ResourceKey key)
        {
            AddToRoot(view, service._root!.SceneRoot, key, UiLayer.Scene);
            SceneViews.Add(view);
#if DEBUG
            service._debug.RecordKey(view, key);
#endif
            return view;
        }

        private Control MountStackView(UiService service, Control view, ResourceKey key)
        {
            AddToRoot(view, service._root!.ViewRoot, key, UiLayer.View);
            if (Views.Count > 0)
                Views[^1].Hide();
            Views.Add(view);
#if DEBUG
            service._debug.RecordKey(view, key);
#endif
            return view;
        }

        private Control MountModal(UiService service, Control view, ResourceKey key)
        {
            var host = new Control
            {
                Name = "ModalHost",
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            host.AddChild(view);

            try
            {
                service._root!.ModalRoot.AddChild(host);
            }
            catch (Exception exception)
            {
                host.QueueFree();
                throw new UiOpenException(
                    key,
                    UiOpenPhase.Committing,
                    $"UI 模态无法加入场景树: {key.Value}",
                    exception);
            }

            Modals.Add(new ModalEntry(view, host));
#if DEBUG
            service._debug.RecordKey(view, key);
#endif
            return view;
        }

        private Control MountOverlay(UiService service, Control view, ResourceKey key)
        {
            AddToRoot(view, service._root!.OverlayRoot, key, UiLayer.Overlay);
            Overlays.Add(view);
#if DEBUG
            service._debug.RecordKey(view, key);
#endif
            return view;
        }

        private static void AddToRoot(Control view, Control root, ResourceKey key, UiLayer layer)
        {
            try
            {
                root.AddChild(view);
            }
            catch (Exception exception)
            {
                view.QueueFree();
                throw new UiOpenException(
                    key,
                    UiOpenPhase.Committing,
                    $"UI 无法加入 {layer} 层: {key.Value}",
                    exception);
            }
        }

        public void CloseSceneAt(UiService service, int index, bool allowReuse = true)
        {
            Control view = SceneViews[index];
            SceneViews.RemoveAt(index);
            service.ReleaseOrFreeView(view, allowReuse);
        }

        public void CloseViewAt(UiService service, int index, bool allowReuse = true)
        {
            bool wasTop = index == Views.Count - 1;
            Control view = Views[index];
            bool restoreFocus = service._focus.PrepareForClose(service.GetViewport(), view, wasTop);
            Views.RemoveAt(index);
            try
            {
                service.ReleaseOrFreeView(view, allowReuse);
            }
            finally
            {
                if (wasTop && Views.Count > 0)
                    Views[^1].Show();
                if (restoreFocus)
                    service.RestoreActiveFocus();
            }
        }

        public void CloseModalAt(UiService service, int index, bool allowReuse = true)
        {
            bool wasTop = index == Modals.Count - 1;
            ModalEntry entry = Modals[index];
            bool restoreFocus = service._focus.PrepareForClose(service.GetViewport(), entry.View, wasTop);
            Modals.RemoveAt(index);
            try
            {
                service.ReleaseOrFreeView(entry.View, allowReuse);
            }
            finally
            {
                entry.Host.QueueFree();
                if (restoreFocus)
                    service.RestoreActiveFocus();
            }
        }

        public void CloseOverlayAt(UiService service, int index, bool allowReuse = true)
        {
            Control overlay = Overlays[index];
            Overlays.RemoveAt(index);
            service.ReleaseOrFreeView(overlay, allowReuse);
        }
    }

    private readonly struct ModalEntry
    {
        public Control View { get; }
        public Control Host { get; }

        public ModalEntry(Control view, Control host)
        {
            View = view;
            Host = host;
        }
    }
}
