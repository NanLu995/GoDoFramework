using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
#if DEBUG
    internal const int MaxDebugOpeningEntries = 64;
    private const int MaxDebugSourceTextLength = 256;
    private readonly UiDebugRecorder _debug = new();
#endif

#if DEBUG
    internal UiDebugSnapshot GetDebugSnapshot()
    {
        MainThreadGuard.VerifyAccess();
        PruneInvalidEntries();
        _cache.PruneInvalid(_focus);
        Control? focusOwner = GetViewport().GuiGetFocusOwner();
        var entries =
            new UiDebugEntry[
                _layers.SceneViews.Count +
                _layers.Views.Count +
                _layers.Modals.Count +
                _layers.Overlays.Count +
                _cache.Count];
        int entryIndex = 0;
        for (int index = 0; index < _layers.SceneViews.Count; index++)
            entries[entryIndex++] =
                CreateDebugEntry(_layers.SceneViews[index], UiLayer.Scene, index, focusOwner);
        for (int index = 0; index < _layers.Views.Count; index++)
            entries[entryIndex++] =
                CreateDebugEntry(_layers.Views[index], UiLayer.View, index, focusOwner);
        for (int index = 0; index < _layers.Modals.Count; index++)
            entries[entryIndex++] =
                CreateDebugEntry(_layers.Modals[index].View, UiLayer.Modal, index, focusOwner);
        for (int index = 0; index < _layers.Overlays.Count; index++)
            entries[entryIndex++] =
                CreateDebugEntry(_layers.Overlays[index], UiLayer.Overlay, index, focusOwner);
        foreach (KeyValuePair<UiId, Control> pair in _cache)
        {
            UiRuntimeConfigEntry configEntry = _config.Get(pair.Key);
            entries[entryIndex++] = CreateDebugEntry(
                pair.Value,
                configEntry.Layer,
                -1,
                focusOwner,
                configEntry.Key,
                pair.Key,
                isCached: true);
        }

        var openings = new List<UiDebugOpeningEntry>(
            Math.Min(MaxDebugOpeningEntries, _openTracker.Configured.Count));
        int totalOpeningRequestCount = 0;
        ulong currentTicks = Time.GetTicksMsec();
        foreach (KeyValuePair<UiId, List<UiOpenCancellation>> pair in _openTracker.Configured)
        {
            UiRuntimeConfigEntry configEntry = _config.Get(pair.Key);
            for (int index = 0; index < pair.Value.Count; index++)
            {
                UiOpenCancellation cancellation = pair.Value[index];
                if (cancellation.DebugIsCancellationRequested)
                    continue;

                totalOpeningRequestCount++;
                if (openings.Count >= MaxDebugOpeningEntries)
                    continue;
                openings.Add(new UiDebugOpeningEntry(
                    pair.Key,
                    configEntry.Layer,
                    configEntry.Key,
                    1,
                    cancellation.DebugPhase,
                    cancellation.DebugSourceDisplayName,
                    cancellation.DebugSourceFullName,
                    currentTicks - cancellation.DebugStartedTicks));
            }
        }

        foreach (KeyValuePair<UiLayer, List<DirectUiOpenRequest>> pair in _openTracker.Direct)
        {
            for (int index = 0; index < pair.Value.Count; index++)
            {
                DirectUiOpenRequest request = pair.Value[index];
                UiOpenCancellation cancellation = request.Cancellation;
                if (cancellation.DebugIsCancellationRequested)
                    continue;

                totalOpeningRequestCount++;
                if (openings.Count >= MaxDebugOpeningEntries)
                    continue;
                openings.Add(new UiDebugOpeningEntry(
                    default,
                    pair.Key,
                    request.Key,
                    1,
                    cancellation.DebugPhase,
                    cancellation.DebugSourceDisplayName,
                    cancellation.DebugSourceFullName,
                    currentTicks - cancellation.DebugStartedTicks));
            }
        }

        return _debug.Snapshot(entries, openings.ToArray(), totalOpeningRequestCount);
    }

    private UiDebugEntry CreateDebugEntry(
        Control view,
        UiLayer layer,
        int index,
        Control? focusOwner,
        ResourceKey key = default,
        UiId id = default,
        bool isCached = false)
    {
        bool isValid = IsInstanceValid(view);
        if (!key.IsValid)
            _debug.TryGetKey(view, out key);
        if (!id.IsValid && _configuredOpenings.TryGetValue(view, out ConfiguredOpening opening))
            id = opening.Id;
        bool hasFocus =
            isValid &&
            !isCached &&
            IsInstanceValid(focusOwner) &&
            UiFocusManager.Contains(view, focusOwner!);
        return new UiDebugEntry(
            layer,
            index,
            key,
            id,
            isValid ? view.Name.ToString() : "<已释放>",
            isValid && !isCached && view.Visible,
            isValid,
            isCached,
            hasFocus,
            hasFocus ? focusOwner!.Name.ToString() : string.Empty);
    }

    private sealed class UiDebugRecorder
    {
        private readonly Dictionary<Control, ResourceKey> _debugKeys = new();
        private UiId _debugLastOpenId;
        private UiLayer _debugLastOpenLayer;
        private ResourceKey _debugLastOpenKey;
        private UiDebugOpenPhase _debugLastOpenPhase;
        private UiDebugOpenResult _debugLastOpenResult;
        private string? _debugLastOpenDetail;
        private ulong _debugLastOpenDurationMilliseconds;

        public void ClearKeys() => _debugKeys.Clear();

        public void RecordKey(Control view, ResourceKey key) => _debugKeys[view] = key;

        public void RemoveKey(Control view) => _debugKeys.Remove(view);

        public bool TryGetKey(Control view, out ResourceKey key) => _debugKeys.TryGetValue(view, out key);

        public UiDebugSnapshot Snapshot(UiDebugEntry[] entries, UiDebugOpeningEntry[] openings, int totalOpeningRequestCount)
        {
            return new UiDebugSnapshot(
                entries,
                openings,
                totalOpeningRequestCount,
                _debugLastOpenId,
                _debugLastOpenLayer,
                _debugLastOpenKey,
                _debugLastOpenPhase,
                _debugLastOpenResult,
                _debugLastOpenDetail,
                _debugLastOpenDurationMilliseconds);
        }

        public void RecordOpenSuccess(
            UiId id,
            ResourceKey key,
            UiLayer layer,
            UiOpenCancellation cancellation)
        {
            RecordDebugOpenResult(
                id,
                key,
                layer,
                cancellation,
                UiDebugOpenResult.Succeeded,
                null);
        }

        public void RecordOpenCancellation(
            UiId id,
            ResourceKey key,
            UiLayer layer,
            UiOpenCancellation cancellation,
            OperationCanceledException exception)
        {
            UiDebugOpenResult result = cancellation.DebugCancellationOrigin switch
            {
                UiDebugOpenCancellationOrigin.Caller => UiDebugOpenResult.CallerCanceled,
                UiDebugOpenCancellationOrigin.Service => UiDebugOpenResult.ServiceCanceled,
                UiDebugOpenCancellationOrigin.Lifecycle => UiDebugOpenResult.LifecycleCanceled,
                _ => UiDebugOpenResult.LifecycleCanceled,
            };
            RecordDebugOpenResult(id, key, layer, cancellation, result, exception.Message);
        }

        public void RecordOpenFailure(
            UiId id,
            ResourceKey key,
            UiLayer layer,
            UiOpenCancellation cancellation,
            Exception exception)
        {
            RecordDebugOpenResult(
                id,
                key,
                layer,
                cancellation,
                UiDebugOpenResult.Failed,
                exception.GetBaseException().Message);
        }

        private void RecordDebugOpenResult(
            UiId id,
            ResourceKey key,
            UiLayer layer,
            UiOpenCancellation cancellation,
            UiDebugOpenResult result,
            string? detail)
        {
            if (detail?.Length > 256)
                detail = detail[..256];
            _debugLastOpenId = id;
            _debugLastOpenLayer = layer;
            _debugLastOpenKey = key;
            _debugLastOpenPhase = cancellation.DebugPhase;
            _debugLastOpenResult = result;
            _debugLastOpenDetail = detail;
            _debugLastOpenDurationMilliseconds =
                Time.GetTicksMsec() - cancellation.DebugStartedTicks;
        }
    }
#endif
}
