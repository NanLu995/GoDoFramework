using System;
using Godot;

namespace GoDo
{
    public static partial class EventChannel
    {
        /// <summary>
        /// 将监听绑定到节点生命周期。
        /// 节点退出场景树时自动解绑；节点尚未进入场景树时只报告警告，不注册监听。
        /// </summary>
        /// <typeparam name="T">要监听的值类型消息。</typeparam>
        /// <param name="node">拥有监听生命周期且当前已经进入场景树的节点。</param>
        /// <param name="handler">同步接收事件的回调。</param>
        /// <param name="priority">执行优先级；数值越小越先执行，相同值保持注册顺序。</param>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> 或 <paramref name="handler"/> 为 <see langword="null"/>。</exception>
        /// <exception cref="InvalidOperationException">Runtime 尚未记录 Godot 主线程，或调用发生在其他线程。</exception>
        public static void Bind<T>(Node node, Action<T> handler, int priority = 0)
            where T : struct, IEventMessage
        {
            MainThreadGuard.VerifyAccess();
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            // 节点不在树里时直接 return，防止 TreeExiting 永远不触发导致泄漏。
            // 这是生命周期正确性检查，所有构建配置必须保持相同行为。
            if (!node.IsInsideTree())
            {
                ErrorHub.Warn(
                    "Bind 目标节点不在场景树中，监听未注册",
                    "EventChannel",
                    context: $"Bind<{typeof(T).Name}> node={node.Name}");
                return;
            }

            // 注册与生命周期连接必须是一个整体。重复注册被拒绝时，不能再挂接
            // TreeExiting，否则节点退出时会误删之前已经存在的监听。
#if DEBUG
            string ownerName = node.Name.ToString();
            if (!Default.TryBind(handler, priority, ownerName,
                node.IsInsideTree() ? node.GetPath().ToString() : ownerName, node.GetInstanceId()))
#else
            if (!Default.TryBind(handler, priority))
#endif
                return;

            void AutoOff()
            {
                // Godot 可以在 Runtime 已清除主线程记录后发出 TreeExiting。
                Default.Remove(handler);
                node.TreeExiting -= AutoOff; // 移除自身，防止多次触发
            }

            node.TreeExiting += AutoOff;
        }
    }
}
