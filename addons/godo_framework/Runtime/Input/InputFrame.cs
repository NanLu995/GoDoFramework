using System;
using Godot;

#nullable enable

namespace GoDo;

public readonly partial struct InputFrame
{
    /// <summary>读取 Axis2D Action 的当前值。</summary>
    /// <param name="action">后端声明为 Axis2D 的已注册 Action ID。</param>
    /// <returns>当前二维轴值。</returns>
    /// <exception cref="InvalidOperationException">当前值是默认 Frame。</exception>
    /// <exception cref="ArgumentException"><paramref name="action"/> 是默认 ID。</exception>
    /// <exception cref="InputOperationException">Frame 已过期、Action 未注册或类型不是 Axis2D。</exception>
    public Vector2 Axis2(InputActionId action)
    {
        System.Numerics.Vector3 value = Resolve(action, InputActionValueType.Axis2D).Value;
        return new Vector2(value.X, value.Y);
    }

    /// <summary>读取 Axis3D Action 的当前值。</summary>
    /// <param name="action">后端声明为 Axis3D 的已注册 Action ID。</param>
    /// <returns>当前三维轴值。</returns>
    /// <exception cref="InvalidOperationException">当前值是默认 Frame。</exception>
    /// <exception cref="ArgumentException"><paramref name="action"/> 是默认 ID。</exception>
    /// <exception cref="InputOperationException">Frame 已过期、Action 未注册或类型不是 Axis3D。</exception>
    public Vector3 Axis3(InputActionId action)
    {
        System.Numerics.Vector3 value = Resolve(action, InputActionValueType.Axis3D).Value;
        return new Vector3(value.X, value.Y, value.Z);
    }
}
