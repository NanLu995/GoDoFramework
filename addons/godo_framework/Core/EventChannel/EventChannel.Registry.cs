using System;
using System.Collections.Generic;
#if DEBUG
using System.Diagnostics;
#endif

#nullable enable

namespace GoDo
{
    public static partial class EventChannel
    {
        internal sealed class Registry
        {
            // ── 注册表 ────────────────────────────────
            private readonly Dictionary<Type, object> _registry = new();
#if DEBUG
            private EventDebugCapture? _debugCapture;
#endif

            // ── 公开 API ──────────────────────────────

            internal void Emit<T>(T evt) where T : struct, IEventMessage
            {
                MainThreadGuard.VerifyAccess();
                // P1: 缓存 typeof(T)，避免重复调用
                var type = typeof(T);

                LogHub.Debug($"Emit → {type.Name}", "EventChannel");
#if DEBUG
                EventDebugCapture? capture = _debugCapture;
                if (_registry.TryGetValue(type, out var group))
                    ((HandlerGroup<T>)group).Dispatch(evt, capture);
                else
                    capture?.Record(type, successes: 0, failures: 0);
#else
                if (_registry.TryGetValue(type, out var group))
                    ((HandlerGroup<T>)group).Dispatch(evt);
#endif
            }

            internal void On<T>(Action<T> handler, int priority = 0)
                where T : struct, IEventMessage
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
#if DEBUG
                GetOrCreate<T>().Add(
                    handler,
                    priority,
                    once: false,
                    CreateDebugMetadata(handler, EventDebugRegistrationKind.On));
#else
                GetOrCreate<T>().Add(handler, priority, once: false);
#endif
            }

            internal void Once<T>(Action<T> handler)
                where T : struct, IEventMessage
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
#if DEBUG
                GetOrCreate<T>().Add(
                    handler,
                    priority: 0,
                    once: true,
                    CreateDebugMetadata(handler, EventDebugRegistrationKind.Once));
#else
                GetOrCreate<T>().Add(handler, priority: 0, once: true);
#endif
            }

            internal void OnFromScope<T>(Action<T> handler, int priority)
                where T : struct, IEventMessage
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
#if DEBUG
                GetOrCreate<T>().Add(
                    handler,
                    priority,
                    once: false,
                    CreateDebugMetadata(handler, EventDebugRegistrationKind.EventScope));
#else
                GetOrCreate<T>().Add(handler, priority, once: false);
#endif
            }

            internal void OnceFromScope<T>(Action<T> handler)
                where T : struct, IEventMessage
            {
                if (handler == null) throw new ArgumentNullException(nameof(handler));
#if DEBUG
                GetOrCreate<T>().Add(
                    handler,
                    priority: 0,
                    once: true,
                    CreateDebugMetadata(handler, EventDebugRegistrationKind.EventScope));
#else
                GetOrCreate<T>().Add(handler, priority: 0, once: true);
#endif
            }

            internal void Off<T>(Action<T> handler)
                where T : struct, IEventMessage
            {
                MainThreadGuard.VerifyAccess();
                Remove(handler);
            }

            internal void Remove<T>(Action<T> handler) where T : struct, IEventMessage
            {
                if (handler == null) return;
                if (_registry.TryGetValue(typeof(T), out var group))
                    ((HandlerGroup<T>)group).Remove(handler);
            }

            internal void ClearAll<T>() where T : struct, IEventMessage
            {
                MainThreadGuard.VerifyAccess();
#if DEBUG
                // R5: 提示开发者此操作的风险
                if (_registry.ContainsKey(typeof(T)))
                    DiagnosticOutput.Write(DiagnosticOutputKind.FallbackError, $"[EventChannel] ClearAll<{typeof(T).Name}> called — 所有监听已清除，" +
                                $"若在 Dispatch 中调用此方法请确认行为符合预期。");
#endif
                _registry.Remove(typeof(T));
            }

            // ── 调试 API ──────────────────────────────

#if DEBUG
            // 让 DumpRegistry 可以统一调用 Count，无需知道泛型类型
            private interface IHandlerGroup
            {
                int Count { get; }
                void AppendDebugListeners(List<EventDebugListenerEntry> entries, int maximumCount);
            }

            internal int GetListenerCount<T>() where T : struct, IEventMessage
            {
                MainThreadGuard.VerifyAccess();
                if (_registry.TryGetValue(typeof(T), out var group))
                    return ((HandlerGroup<T>)group).Count;
                return 0;
            }

            internal void DumpRegistry()
            {
                MainThreadGuard.VerifyAccess();
                DiagnosticOutput.Write(DiagnosticOutputKind.Information, "── EventChannel Registry ──");
                foreach (var kv in _registry)
                    DiagnosticOutput.Write(DiagnosticOutputKind.Information, $"  {kv.Key.Name}: {((IHandlerGroup)kv.Value).Count} listener(s)");
                DiagnosticOutput.Write(DiagnosticOutputKind.Information, "───────────────────────────");
            }

            internal EventDebugCapture StartDebugCapture()
            {
                MainThreadGuard.VerifyAccess();
                _debugCapture?.Stop();
                return _debugCapture = new EventDebugCapture();
            }

            internal void StopDebugCapture(EventDebugCapture capture)
            {
                MainThreadGuard.VerifyAccess();
                if (ReferenceEquals(_debugCapture, capture))
                {
                    capture.Stop();
                    _debugCapture = null;
                }
            }

            internal EventDebugEntry[] GetDebugSnapshot(EventDebugCapture? capture)
            {
                MainThreadGuard.VerifyAccess();
                int count = _registry.Count;
                if (capture is not null)
                {
                    foreach (Type type in capture.Counts.Keys)
                        if (!_registry.ContainsKey(type))
                            count++;
                }
                var snapshot = new EventDebugEntry[count];
                int index = 0;
                foreach (KeyValuePair<Type, object> item in _registry)
                {
                    snapshot[index] = new EventDebugEntry(
                        item.Key,
                        ((IHandlerGroup)item.Value).Count);
                    index++;
                }
                if (capture is not null)
                {
                    foreach (Type type in capture.Counts.Keys)
                        if (!_registry.ContainsKey(type))
                            snapshot[index++] = new EventDebugEntry(type, 0);
                }

                Array.Sort(snapshot, CompareDebugEntries);
                return snapshot;
            }

            internal EventDebugListenerEntry[] GetDebugListenerSnapshot(Type eventType)
            {
                MainThreadGuard.VerifyAccess();
                if (eventType == null)
                    throw new ArgumentNullException(nameof(eventType));
                if (!_registry.TryGetValue(eventType, out var group))
                    return Array.Empty<EventDebugListenerEntry>();

                var entries = new List<EventDebugListenerEntry>(MaxDebugListenerEntries);
                ((IHandlerGroup)group).AppendDebugListeners(entries, MaxDebugListenerEntries);
                entries.Sort(static (left, right) => right.Age.CompareTo(left.Age));
                return entries.ToArray();
            }

            private static int CompareDebugEntries(EventDebugEntry left, EventDebugEntry right) =>
                string.CompareOrdinal(left.EventType.FullName, right.EventType.FullName);

            private const int MaxDebugTextLength = 256;

            private static EventDebugMetadata CreateDebugMetadata<T>(
                Action<T> handler,
                EventDebugRegistrationKind registrationKind,
                string? ownerName = null,
                string ownerPath = "",
                ulong ownerInstanceId = 0)
                where T : struct, IEventMessage
            {
                Type? targetType = handler.Target?.GetType() ?? handler.Method.DeclaringType;
                string targetTypeName = targetType?.Name ?? "<未知类型>";
                string targetTypeFullName = targetType?.FullName ?? targetTypeName;
                string methodName = handler.Method.Name;
                string handlerDisplayName = TruncateDebugText($"{targetTypeName}.{methodName}");
                string handlerFullName = TruncateDebugText($"{targetTypeFullName}.{methodName}");

                ownerName = ownerName is not null
                    ? TruncateDebugText(ownerName)
                    : handler.Target is null
                        ? "静态"
                        : TruncateDebugText(targetTypeFullName);

                return new EventDebugMetadata(
                    handlerDisplayName,
                    handlerFullName,
                    registrationKind,
                    ownerName,
                    TruncateDebugText(ownerPath),
                    ownerInstanceId,
                    Stopwatch.GetTimestamp());
            }

            private static string TruncateDebugText(string value) =>
                value.Length <= MaxDebugTextLength ? value : value[..MaxDebugTextLength];

            private readonly struct EventDebugMetadata
            {
                public string HandlerDisplayName { get; }
                public string HandlerFullName { get; }
                public EventDebugRegistrationKind RegistrationKind { get; }
                public string OwnerName { get; }
                public string OwnerPath { get; }
                public ulong OwnerInstanceId { get; }
                public long RegisteredTimestamp { get; }

                public EventDebugMetadata(
                    string handlerDisplayName,
                    string handlerFullName,
                    EventDebugRegistrationKind registrationKind,
                    string ownerName,
                    string ownerPath,
                    ulong ownerInstanceId,
                    long registeredTimestamp)
                {
                    HandlerDisplayName = handlerDisplayName;
                    HandlerFullName = handlerFullName;
                    RegistrationKind = registrationKind;
                    OwnerName = ownerName;
                    OwnerPath = ownerPath;
                    OwnerInstanceId = ownerInstanceId;
                    RegisteredTimestamp = registeredTimestamp;
                }
            }
#endif

            internal bool TryBind<T>(Action<T> handler, int priority
#if DEBUG
                , string ownerName, string ownerPath, ulong ownerInstanceId
#endif
                ) where T : struct, IEventMessage
            {
#if DEBUG
                return GetOrCreate<T>().Add(handler, priority, once: false,
                    CreateDebugMetadata(handler, EventDebugRegistrationKind.Bind, ownerName, ownerPath, ownerInstanceId));
#else
                return GetOrCreate<T>().Add(handler, priority, once: false);
#endif
            }

            // ── 内部实现 ──────────────────────────────

            private HandlerGroup<T> GetOrCreate<T>() where T : struct, IEventMessage
            {
                MainThreadGuard.VerifyAccess();
                if (!_registry.TryGetValue(typeof(T), out var group))
                {
                    group = new HandlerGroup<T>();
                    _registry[typeof(T)] = group;
                }
                return (HandlerGroup<T>)group;
            }

            // ── HandlerGroup<T> ───────────────────────

#if DEBUG
            private class HandlerGroup<T> : IHandlerGroup where T : struct, IEventMessage
#else
            private class HandlerGroup<T> where T : struct, IEventMessage
#endif
            {
                // P3: 预设初始容量，大多数事件监听者在 4 个以内，避免首次扩容
                private readonly List<HandlerEntry> _handlers = new(4);
                private readonly List<HandlerEntry> _pendingAdd = new(2);
                private readonly List<Action<T>> _pendingRemove = new(2);
                private int _dispatchDepth;

                public int Count => _handlers.Count;

                public bool Add(
                    Action<T> handler,
                    int priority,
                    bool once
#if DEBUG
                    , EventDebugMetadata debugMetadata
#endif
                    )
                {
                    // 重复注册会改变事件语义，因此所有构建配置必须保持相同行为。
                    for (int i = 0; i < _handlers.Count; i++)
                    {
                        if (_handlers[i].Handler == handler && !Contains(_pendingRemove, handler))
                        {
                            ErrorHub.Warn("重复注册 handler，已跳过", "EventChannel", context: $"On<{typeof(T).Name}>");
                            return false;
                        }
                    }
                    for (int i = 0; i < _pendingAdd.Count; i++)
                    {
                        if (_pendingAdd[i].Handler == handler)
                        {
                            ErrorHub.Warn("派发期间重复注册 handler，已跳过", "EventChannel", context: $"On<{typeof(T).Name}>");
                            return false;
                        }
                    }

                    // P2: HandlerEntry 改为 struct，避免堆分配
                    var entry = new HandlerEntry(
                        handler,
                        priority,
                        once
#if DEBUG
                        , debugMetadata
#endif
                        );
                    if (_dispatchDepth > 0)
                        _pendingAdd.Add(entry);
                    else
                        InsertSorted(entry);
                    return true;
                }

                public void Remove(Action<T> handler)
                {
                    if (_dispatchDepth > 0)
                    {
                        if (!Contains(_pendingRemove, handler))
                            _pendingRemove.Add(handler);
                    }
                    else
                        RemoveFromList(_handlers, handler);
                }

#if DEBUG
                public void Dispatch(T evt, EventDebugCapture? capture)
#else
                public void Dispatch(T evt)
#endif
                {
#if DEBUG
                    int successes = 0;
                    int failures = 0;
#endif
                    _dispatchDepth++;

                    try
                    {
                        // P4: for 循环代替 foreach，JIT 更友好，无枚举器开销
                        for (int i = 0; i < _handlers.Count; i++)
                        {
                            var entry = _handlers[i];

                            // Off 在派发期间立即影响尚未执行的 handler；Once 在调用前
                            // 先标记移除，确保同类型事件重入时也只执行一次。
                            if (Contains(_pendingRemove, entry.Handler))
                                continue;
                            if (entry.Once)
                                _pendingRemove.Add(entry.Handler);

                            try
                            {
                                entry.Handler(evt);
#if DEBUG
                                if (capture is not null)
                                    successes++;
#endif
                            }
                            catch (Exception ex)
                            {
#if DEBUG
                                if (capture is not null)
                                    failures++;
#endif
                                ErrorHub.Report(ex, "EventChannel", context: $"Emit<{typeof(T).Name}>");
                            }
                        }
                    }
                    finally
                    {
                        _dispatchDepth--;

                        // 同类型事件可以重入。只有最外层派发结束后才能修改主列表，
                        // 否则内层派发会破坏外层正在使用的索引和顺序。
                        if (_dispatchDepth == 0)
                            ApplyPendingChanges();
#if DEBUG
                        capture?.Record(typeof(T), successes, failures);
#endif
                    }
                }

                private void ApplyPendingChanges()
                {
                    for (int i = 0; i < _pendingRemove.Count; i++) RemoveFromList(_handlers, _pendingRemove[i]);
                    for (int i = 0; i < _pendingAdd.Count; i++) InsertSorted(_pendingAdd[i]);

                    _pendingRemove.Clear();
                    _pendingAdd.Clear();
                }

                private static bool Contains(List<Action<T>> list, Action<T> handler)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] == handler)
                            return true;
                    }
                    return false;
                }

                // 反向遍历删除，零 lambda 分配，且删除后不影响未遍历的索引
                private static void RemoveFromList(List<HandlerEntry> list, Action<T> handler)
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        if (list[i].Handler == handler)
                        {
                            list.RemoveAt(i);
                            break; // handler 唯一，找到即止
                        }
                    }
                }

                private void InsertSorted(HandlerEntry entry)
                {
                    int i = 0;
                    while (i < _handlers.Count && _handlers[i].Priority <= entry.Priority) i++;
                    _handlers.Insert(i, entry);
                }

#if DEBUG
                public void AppendDebugListeners(
                    List<EventDebugListenerEntry> entries,
                    int maximumCount)
                {
                    for (int index = 0; index < _handlers.Count && entries.Count < maximumCount; index++)
                    {
                        HandlerEntry entry = _handlers[index];
                        if (Contains(_pendingRemove, entry.Handler))
                            continue;

                        EventDebugMetadata metadata = entry.DebugMetadata;
                        entries.Add(new EventDebugListenerEntry(
                            typeof(T),
                            metadata.HandlerDisplayName,
                            metadata.HandlerFullName,
                            metadata.RegistrationKind,
                            metadata.OwnerName,
                            metadata.OwnerPath,
                            metadata.OwnerInstanceId,
                            entry.Priority,
                            Stopwatch.GetElapsedTime(metadata.RegisteredTimestamp)));
                    }
                }
#endif

                // P2: 改为 struct，三个字段的值类型，零堆分配
                private struct HandlerEntry
                {
                    public readonly Action<T> Handler;
                    public readonly int Priority;
                    public readonly bool Once;
#if DEBUG
                    public readonly EventDebugMetadata DebugMetadata;
#endif

                    public HandlerEntry(
                        Action<T> handler,
                        int priority,
                        bool once
#if DEBUG
                        , EventDebugMetadata debugMetadata
#endif
                        )
                    {
                        Handler = handler;
                        Priority = priority;
                        Once = once;
#if DEBUG
                        DebugMetadata = debugMetadata;
#endif
                    }
                }
            }
        }
    }
}
