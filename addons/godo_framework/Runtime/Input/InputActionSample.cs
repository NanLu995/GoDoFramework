using Godot;

namespace GoDo;

public readonly partial struct InputActionSample
{
    /// <summary>Action 的当前原始值。</summary>
    public Vector3 Value => new(NumericsValue.X, NumericsValue.Y, NumericsValue.Z);

    /// <summary>创建 Action 样本。</summary>
    /// <param name="value">Action 的原始三分量值；具体使用的分量由固定 Action 类型决定。</param>
    /// <param name="pressed">Action 当前是否处于按下或触发状态。</param>
    public InputActionSample(Vector3 value, bool pressed)
        : this(
            value,
            pressed,
            pressed ? InputActionStatus.Performed : InputActionStatus.Idle,
            InputActionTransitions.None,
            0f,
            pressed ? 1f : 0f)
    {
    }

    /// <summary>创建包含完整 Action 阶段信息的样本。</summary>
    /// <param name="value">Action 的当前三分量值。</param>
    /// <param name="pressed">供旧 Frame API 使用的当前按下或触发状态。</param>
    /// <param name="status">Action 当前稳定阶段。</param>
    /// <param name="transitions">本采样窗口累计的离散转换。</param>
    /// <param name="elapsedSeconds">当前求值持续秒数。</param>
    /// <param name="elapsedRatio">当前求值进度；必须位于 [0, 1]。</param>
    public InputActionSample(
        Vector3 value,
        bool pressed,
        InputActionStatus status,
        InputActionTransitions transitions,
        float elapsedSeconds,
        float elapsedRatio)
        : this(new System.Numerics.Vector3(value.X, value.Y, value.Z), pressed, status, transitions, elapsedSeconds, elapsedRatio)
    {
    }
}
