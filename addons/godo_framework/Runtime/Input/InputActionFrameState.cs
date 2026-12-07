using Godot;

namespace GoDo;

public readonly partial struct InputActionFrameState
{
    /// <summary>Action 当前三分量值；有效分量由 <see cref="ValueType"/> 决定。</summary>
    public Vector3 Value => new(_value.X, _value.Y, _value.Z);
}
