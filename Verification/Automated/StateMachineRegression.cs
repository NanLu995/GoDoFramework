using System;
using Godot;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>纯 C# 泛型状态机的无交互回归验证入口。</summary>
public sealed partial class StateMachineRegression : Node
{
    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            int passed = StateMachineRegressionCases.Run(
                name => GD.Print($"[StateMachineRegression] PASS: {name}"));
            GD.Print($"[StateMachineRegression] PASS ({passed}/{StateMachineRegressionCases.ExpectedCount})");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[StateMachineRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }
}
