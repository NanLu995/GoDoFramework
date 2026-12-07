using System.Numerics;

namespace GoDo;

internal readonly struct InputActionState
{
    public InputActionValueType ValueType { get; }
    public Vector3 Value { get; }
    public bool Pressed { get; }
    public bool JustPressed { get; }
    public bool JustReleased { get; }
    public InputActionStatus Status { get; }
    public InputActionTransitions Transitions { get; }
    public float ElapsedSeconds { get; }
    public float ElapsedRatio { get; }

    public InputActionState(
        InputActionValueType valueType,
        Vector3 value,
        bool pressed,
        bool justPressed,
        bool justReleased,
        InputActionStatus status,
        InputActionTransitions transitions,
        float elapsedSeconds,
        float elapsedRatio)
    {
        ValueType = valueType;
        Value = value;
        Pressed = pressed;
        JustPressed = justPressed;
        JustReleased = justReleased;
        Status = status;
        Transitions = transitions;
        ElapsedSeconds = elapsedSeconds;
        ElapsedRatio = elapsedRatio;
    }
}
