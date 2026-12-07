using System.Numerics;

namespace GoDo;

/// <summary>后端写入预分配缓冲区的单个 Action 当前值。</summary>
public readonly partial struct InputActionSample
{
    internal Vector3 NumericsValue { get; }

    /// <summary>Action 当前是否处于按下或触发状态。</summary>
    public bool Pressed { get; }

    /// <summary>Action 当前稳定阶段。</summary>
    public InputActionStatus Status { get; }

    /// <summary>两次采样之间累计的离散转换。</summary>
    public InputActionTransitions Transitions { get; }

    /// <summary>Action 当前求值已经持续的秒数。</summary>
    public float ElapsedSeconds { get; }

    /// <summary>Action 当前求值进度；后端必须提供 [0, 1] 范围内的有限值。</summary>
    public float ElapsedRatio { get; }

    internal InputActionSample(
        Vector3 value,
        bool pressed,
        InputActionStatus status,
        InputActionTransitions transitions,
        float elapsedSeconds,
        float elapsedRatio)
    {
        NumericsValue = value;
        Pressed = pressed;
        Status = status;
        Transitions = transitions;
        ElapsedSeconds = elapsedSeconds;
        ElapsedRatio = elapsedRatio;
    }
}
