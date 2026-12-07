using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    private sealed class UiOpenTracker
    {
        private readonly Dictionary<UiId, List<UiOpenCancellation>> _openingCancellations = new();
        private readonly Dictionary<UiLayer, List<DirectUiOpenRequest>> _directOpeningRequests = new();

        public bool HasConfiguredRequests => _openingCancellations.Count > 0;

        public bool Contains(UiId id) => _openingCancellations.ContainsKey(id);

        public int Count(UiId id) =>
            _openingCancellations.TryGetValue(id, out List<UiOpenCancellation>? cancellations)
                ? cancellations.Count
                : 0;

        public void Clear()
        {
            _openingCancellations.Clear();
            _directOpeningRequests.Clear();
        }

#if DEBUG
        public IReadOnlyDictionary<UiId, List<UiOpenCancellation>> Configured => _openingCancellations;

        public IReadOnlyDictionary<UiLayer, List<DirectUiOpenRequest>> Direct => _directOpeningRequests;
#endif

        public int CancelLayer(UiLayer layer, UiConfigRegistry config, bool lifecycle = false)
        {
            int canceled = 0;
            foreach (KeyValuePair<UiId, List<UiOpenCancellation>> pair in _openingCancellations)
            {
                if (config.Get(pair.Key).Layer == layer)
                    canceled += CancelOpenRequestsCore(pair.Value, lifecycle);
            }
            if (_directOpeningRequests.TryGetValue(
                    layer,
                    out List<DirectUiOpenRequest>? directRequests))
            {
                canceled += CancelDirectOpenRequestsCore(directRequests, lifecycle);
            }

            return canceled;
        }

        public void AddOpening(UiId id, UiOpenCancellation cancellation)
        {
            if (!_openingCancellations.TryGetValue(id, out List<UiOpenCancellation>? cancellations))
            {
                cancellations = new List<UiOpenCancellation>();
                _openingCancellations.Add(id, cancellations);
            }

            cancellations.Add(cancellation);
        }

        public void RemoveOpening(UiId id, UiOpenCancellation cancellation)
        {
            if (!_openingCancellations.TryGetValue(
                    id,
                    out List<UiOpenCancellation>? cancellations))
            {
                return;
            }

            cancellations.Remove(cancellation);
            if (cancellations.Count == 0)
                _openingCancellations.Remove(id);
        }

        public int Cancel(UiId id) =>
            _openingCancellations.TryGetValue(
                id,
                out List<UiOpenCancellation>? cancellations)
                ? CancelOpenRequestsCore(cancellations)
                : 0;

        private static int CancelOpenRequestsCore(
            List<UiOpenCancellation> cancellations,
            bool lifecycle = false)
        {
            int canceled = 0;
            for (int index = 0; index < cancellations.Count; index++)
            {
                bool requested = lifecycle
                    ? cancellations[index].RequestFromLifecycle()
                    : cancellations[index].RequestFromService();
                if (requested)
                    canceled++;
            }

            return canceled;
        }

        public int CancelAll(bool lifecycle)
        {
            int canceled = 0;
            foreach (List<UiOpenCancellation> cancellations in _openingCancellations.Values)
                canceled += CancelOpenRequestsCore(cancellations, lifecycle);
            foreach (List<DirectUiOpenRequest> requests in _directOpeningRequests.Values)
                canceled += CancelDirectOpenRequestsCore(requests, lifecycle);
            return canceled;
        }

        private static int CancelDirectOpenRequestsCore(
            List<DirectUiOpenRequest> requests,
            bool lifecycle = false)
        {
            int canceled = 0;
            for (int index = 0; index < requests.Count; index++)
            {
                bool requested = lifecycle
                    ? requests[index].Cancellation.RequestFromLifecycle()
                    : requests[index].Cancellation.RequestFromService();
                if (requested)
                    canceled++;
            }

            return canceled;
        }

        public void AddDirectOpening(
            UiLayer layer,
            ResourceKey key,
            UiOpenCancellation cancellation)
        {
            if (!_directOpeningRequests.TryGetValue(
                    layer,
                    out List<DirectUiOpenRequest>? requests))
            {
                requests = new List<DirectUiOpenRequest>();
                _directOpeningRequests.Add(layer, requests);
            }

            requests.Add(new DirectUiOpenRequest(key, cancellation));
        }

        public void RemoveDirectOpening(UiLayer layer, UiOpenCancellation cancellation)
        {
            if (!_directOpeningRequests.TryGetValue(
                    layer,
                    out List<DirectUiOpenRequest>? requests))
            {
                return;
            }

            for (int index = requests.Count - 1; index >= 0; index--)
            {
                if (ReferenceEquals(requests[index].Cancellation, cancellation))
                {
                    requests.RemoveAt(index);
                    break;
                }
            }

            if (requests.Count == 0)
                _directOpeningRequests.Remove(layer);
        }
    }

    private readonly struct DirectUiOpenRequest
    {
        public ResourceKey Key { get; }
        public UiOpenCancellation Cancellation { get; }

        public DirectUiOpenRequest(ResourceKey key, UiOpenCancellation cancellation)
        {
            Key = key;
            Cancellation = cancellation;
        }
    }
}
