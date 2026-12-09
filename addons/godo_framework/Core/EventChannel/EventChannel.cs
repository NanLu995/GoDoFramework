// ==========================================
// EventChannel.cs —— GoDo 事件系统核心
// ==========================================
using System;
#if DEBUG
using System.Collections.Generic;
#endif

namespace GoDo
{
    /// <summary>
    /// GoDo 的进程内事件通道，用于跨系统的一对多通知。
    /// <para>仅允许在 Godot 主线程调用；本类型不提供线程安全保证。</para>
    /// <para>
    /// 需要返回结果时使用直接方法调用；场景树内关系明确的对象优先使用 Godot Signal；
    /// 发送者不应感知接收者的一对多通知才使用本类型。
    /// </para>
    /// </summary>
    public static partial class EventChannel
    {
        private static readonly Registry Default = new();

        /// <summary>
        /// 按优先级同步广播一个事件。监听者异常会报告给 ErrorHub，不会阻断后续监听者或从本方法抛出。
        /// </summary>
        /// <typeparam name="T">实现 <see cref="IEventMessage"/> 的值类型消息。</typeparam>
        /// <param name="evt">要传递给当前监听者的事件值。</param>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void Emit<T>(T evt) where T : struct, IEventMessage => Default.Emit(evt);

        /// <summary>
        /// 按优先级同步广播一个使用默认值、不携带数据的事件。
        /// </summary>
        /// <typeparam name="T">实现 <see cref="IEventMessage"/> 且可使用默认值表示事件的值类型消息。</typeparam>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void Emit<T>() where T : struct, IEventMessage => Default.Emit(new T());

        /// <summary>
        /// 持续监听某类事件。
        /// 相同委托的重复注册会被忽略并通过 ErrorHub 发出警告。
        /// </summary>
        /// <typeparam name="T">要监听的值类型消息。</typeparam>
        /// <param name="handler">同步接收事件的回调。</param>
        /// <param name="priority">执行优先级；数值越小越先执行，相同值保持注册顺序。</param>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> 为 <see langword="null"/>。</exception>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void On<T>(Action<T> handler, int priority = 0)
            where T : struct, IEventMessage => Default.On(handler, priority);

        /// <summary>
        /// 监听一次。回调执行前即标记移除，因此同类型重入或回调抛出异常都不会导致再次执行。
        /// </summary>
        /// <typeparam name="T">要监听的值类型消息。</typeparam>
        /// <param name="handler">同步接收首个事件的回调。</param>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> 为 <see langword="null"/>。</exception>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void Once<T>(Action<T> handler)
            where T : struct, IEventMessage => Default.Once(handler);

        /// <summary>
        /// 手动取消监听。回调未注册或参数为 <see langword="null"/> 时不执行任何操作。
        /// </summary>
        /// <typeparam name="T">要停止监听的值类型消息。</typeparam>
        /// <param name="handler">注册时使用的同一个委托；为 <see langword="null"/> 时忽略。</param>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void Off<T>(Action<T> handler)
            where T : struct, IEventMessage => Default.Off(handler);

        internal static void OnFromScope<T>(Action<T> handler, int priority)
            where T : struct, IEventMessage => Default.OnFromScope(handler, priority);

        internal static void OnceFromScope<T>(Action<T> handler)
            where T : struct, IEventMessage => Default.OnceFromScope(handler);

        internal static void ClearAll<T>() where T : struct, IEventMessage => Default.ClearAll<T>();

#if DEBUG
        internal const int MaxDebugListenerEntries = 64;

        /// <summary>
        /// [仅 Debug 模式] 返回当前某事件类型的监听数量。
        /// </summary>
        /// <typeparam name="T">要统计的值类型事件。</typeparam>
        /// <returns>当前监听数量；没有监听时为零。</returns>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static int GetListenerCount<T>() where T : struct, IEventMessage => Default.GetListenerCount<T>();

        /// <summary>
        /// [仅 Debug 模式] 打印所有已注册的事件类型及监听数量。
        /// </summary>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void DumpRegistry() => Default.DumpRegistry();

#nullable enable
        internal static EventDebugEntry[] GetDebugSnapshot(EventDebugCapture? capture = null) =>
            Default.GetDebugSnapshot(capture);
#nullable restore

        internal static EventDebugCapture StartDebugCapture() => Default.StartDebugCapture();

        internal static void StopDebugCapture(EventDebugCapture capture) => Default.StopDebugCapture(capture);

        internal readonly record struct EventDebugCounts(
            long Publications, long WithoutCallbacks, long SuccessfulCallbacks, long FailedCallbacks);

        internal sealed class EventDebugCapture
        {
            internal const int MaxTypes = 64;
            private readonly Dictionary<Type, EventDebugCounts> _counts = new(MaxTypes);

            internal IReadOnlyDictionary<Type, EventDebugCounts> Counts => _counts;
            internal bool IsActive { get; private set; } = true;
            internal long OmittedPublications { get; private set; }
            internal long RecordedPublications { get; private set; }

            internal void Stop() => IsActive = false;

            internal void Record(Type type, int successes, int failures)
            {
                if (!IsActive)
                    return;
                if (!_counts.TryGetValue(type, out EventDebugCounts counts) && _counts.Count == MaxTypes)
                {
                    OmittedPublications++;
                    return;
                }

                _counts[type] = new EventDebugCounts(
                    counts.Publications + 1,
                    counts.WithoutCallbacks + (successes == 0 && failures == 0 ? 1 : 0),
                    counts.SuccessfulCallbacks + successes,
                    counts.FailedCallbacks + failures);
                RecordedPublications++;
            }
        }

        internal static EventDebugListenerEntry[] GetDebugListenerSnapshot(Type eventType) =>
            Default.GetDebugListenerSnapshot(eventType);

        internal readonly struct EventDebugEntry
        {
            public Type EventType { get; }
            public int ListenerCount { get; }

            public EventDebugEntry(Type eventType, int listenerCount)
            {
                EventType = eventType;
                ListenerCount = listenerCount;
            }
        }

        internal enum EventDebugRegistrationKind
        {
            On,
            Once,
            Bind,
            EventScope,
        }

        internal readonly struct EventDebugListenerEntry
        {
            public Type EventType { get; }
            public string HandlerDisplayName { get; }
            public string HandlerFullName { get; }
            public EventDebugRegistrationKind RegistrationKind { get; }
            public string OwnerName { get; }
            public string OwnerPath { get; }
            public ulong OwnerInstanceId { get; }
            public int Priority { get; }
            public TimeSpan Age { get; }

            public EventDebugListenerEntry(
                Type eventType,
                string handlerDisplayName,
                string handlerFullName,
                EventDebugRegistrationKind registrationKind,
                string ownerName,
                string ownerPath,
                ulong ownerInstanceId,
                int priority,
                TimeSpan age)
            {
                EventType = eventType;
                HandlerDisplayName = handlerDisplayName;
                HandlerFullName = handlerFullName;
                RegistrationKind = registrationKind;
                OwnerName = ownerName;
                OwnerPath = ownerPath;
                OwnerInstanceId = ownerInstanceId;
                Priority = priority;
                Age = age;
            }
        }
#endif
    }
}
