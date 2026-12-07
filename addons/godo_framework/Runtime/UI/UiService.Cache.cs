using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    /// <inheritdoc />
    public bool HasCachedInstance(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        _ = _config.Get(id);

        return _cache.HasValidInstance(id, _focus);
    }

    /// <inheritdoc />
    public bool ClearCachedInstance(UiId id)
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        _ = _config.Get(id);

        return _cache.Clear(id, _focus);
    }

    /// <inheritdoc />
    public int ClearCachedInstances()
    {
        MainThreadGuard.VerifyAccess();
        VerifyReady();
        return ClearCachedInstancesCore();
    }

    private int ClearCachedInstancesCore(UiLayer? layer = null) =>
        _cache.ClearAll(_config, _focus, layer);

    private sealed class UiInstanceCache
    {
        private readonly Dictionary<UiId, Control> _instances = new();

        public bool Contains(UiId id) => _instances.ContainsKey(id);

        public void Store(UiId id, Control view) => _instances[id] = view;

        public bool HasValidInstance(UiId id, UiFocusManager focus)
        {
            if (!_instances.TryGetValue(id, out Control? view))
                return false;

            if (IsUsable(view))
                return true;

            _instances.Remove(id);
            focus.Forget(view);
            return false;
        }

        public Control? Take(UiId id, UiFocusManager focus)
        {
            if (!_instances.Remove(id, out Control? view))
                return null;

            if (!IsUsable(view))
            {
                focus.Forget(view);
                return null;
            }

            view.Show();
            return view;
        }

        public void VerifyViewType<TView>(UiId id, ResourceKey key)
            where TView : Control
        {
            if (_instances.TryGetValue(id, out Control? view) && IsUsable(view) && view is not TView)
                throw UiViewFactory.CreateViewTypeMismatchException<TView>(view, key);
        }

        public bool Clear(UiId id, UiFocusManager focus)
        {
            if (!_instances.Remove(id, out Control? view))
                return false;

            Release(view, focus);
            return true;
        }

        public int ClearAll(
            UiConfigRegistry config,
            UiFocusManager focus,
            UiLayer? layer)
        {
            if (_instances.Count == 0)
                return 0;

            var ids = new List<UiId>(_instances.Count);
            foreach (KeyValuePair<UiId, Control> pair in _instances)
            {
                if (layer is not null &&
                    (!config.TryGet(pair.Key, out UiRuntimeConfigEntry entry) ||
                     entry.Layer != layer.Value))
                {
                    continue;
                }

                ids.Add(pair.Key);
                Release(pair.Value, focus);
            }

            for (int i = 0; i < ids.Count; i++)
                _instances.Remove(ids[i]);
            return ids.Count;
        }

#if DEBUG
        public Dictionary<UiId, Control>.Enumerator GetEnumerator() => _instances.GetEnumerator();

        public int Count => _instances.Count;

        public void PruneInvalid(UiFocusManager focus)
        {
            if (_instances.Count == 0)
                return;

            var ids = new List<UiId>();
            foreach (KeyValuePair<UiId, Control> pair in _instances)
            {
                if (!IsUsable(pair.Value))
                {
                    ids.Add(pair.Key);
                    focus.Forget(pair.Value);
                }
            }

            for (int index = 0; index < ids.Count; index++)
                _instances.Remove(ids[index]);
        }
#endif

        private static void Release(Control view, UiFocusManager focus)
        {
            focus.Forget(view);
            if (IsUsable(view))
                view.QueueFree();
        }

        private static bool IsUsable(Control view) => IsInstanceValid(view) && !view.IsQueuedForDeletion();
    }
}
