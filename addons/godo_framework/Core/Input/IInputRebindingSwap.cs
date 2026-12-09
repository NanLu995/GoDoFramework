namespace GoDo;

#nullable enable

/// <summary>支持交换两个已绑定槽位的可选重绑定能力。</summary>
/// <remarks>从 <see cref="IInputService.TryGetRebinding"/> 返回的对象检查此接口。所有调用都必须在 Godot 主线程执行。</remarks>
public interface IInputRebindingSwap
{
    /// <summary>创建可向玩家展示的交换预览。</summary>
    /// <param name="target">玩家要重新绑定的稳定槽位 ID。</param>
    /// <param name="candidate">由当前后端捕获的会话内输入候选。</param>
    /// <returns>候选只与一个可交换槽位冲突时返回预览。条件不满足或正在捕获时返回 <see langword="null"/>。此调用不修改绑定。</returns>
    /// <exception cref="System.ArgumentException"><paramref name="target"/> 为默认值，或 <paramref name="candidate"/> 为 null。</exception>
    /// <exception cref="InputOperationException">目标未注册、候选属于其他后端，或后端已关闭。</exception>
    InputBindingSwap? PrepareSwap(InputBindingId target, InputBindingCandidate candidate);

    /// <summary>重新验证并应用玩家已确认的两项交换。</summary>
    /// <param name="swap">当前后端创建的预览。</param>
    /// <returns>两项同时应用时为 <see langword="true"/>。预览已过期、冲突条件变化或正在捕获时为 <see langword="false"/>，且保留现有绑定。</returns>
    /// <remarks>成功后发布一次 <see cref="InputBindingsChangedEvent"/>。如需持久化，由调用方显式保存。</remarks>
    /// <exception cref="System.ArgumentNullException"><paramref name="swap"/> 为 null。</exception>
    /// <exception cref="InputOperationException">预览属于其他后端、后端已关闭，或应用与恢复时发生错误。</exception>
    bool TryApplySwap(InputBindingSwap swap);
}
