using System;

namespace GoDo;

/// <summary>用于玩家确认交换的两项当前绑定快照。</summary>
/// <remarks>仅可交回创建它的后端。两项在交换后互换已绑定输入。</remarks>
public abstract class InputBindingSwap
{
    /// <summary>玩家选中修改的槽位及当前绑定。</summary>
    public InputBindingInfo Target { get; }

    /// <summary>当前占用候选输入的槽位及其绑定。</summary>
    public InputBindingInfo Conflicting { get; }

    /// <summary>由输入后端创建双槽位交换预览。</summary>
    /// <param name="target">要重新绑定的槽位。</param>
    /// <param name="conflicting">占用候选输入的另一槽位。</param>
    /// <exception cref="ArgumentException">任一槽位 ID 为默认值，或两个槽位相同。</exception>
    protected InputBindingSwap(InputBindingInfo target, InputBindingInfo conflicting)
    {
        if (target.BindingId.IsEmpty || conflicting.BindingId.IsEmpty || target.BindingId == conflicting.BindingId)
            throw new ArgumentException("交换需要两个不同的有效绑定槽位。");

        Target = target;
        Conflicting = conflicting;
    }
}
