using System.Threading.Tasks;
using Godot;

#nullable enable

namespace Demo3D;

internal enum ReturnToMenuDecision
{
    Cancel,
    Confirm,
}

/// <summary>暂停期间的返回主菜单确认，完成后由所属流程关闭。</summary>
public sealed partial class ReturnToMenuConfirmation : Control
{
    [Export] public Button CancelButton { get; set; } = null!;
    [Export] public Button ConfirmButton { get; set; } = null!;

    private readonly TaskCompletionSource<ReturnToMenuDecision> _decision =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task<ReturnToMenuDecision> Decision => _decision.Task;

    public override void _Ready()
    {
        CancelButton.Pressed += Cancel;
        ConfirmButton.Pressed += OnConfirmPressed;
        CancelButton.GrabFocus();
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(CancelButton))
            CancelButton.Pressed -= Cancel;
        if (IsInstanceValid(ConfirmButton))
            ConfirmButton.Pressed -= OnConfirmPressed;
        _decision.TrySetCanceled();
    }

    internal void Cancel() => _decision.TrySetResult(ReturnToMenuDecision.Cancel);

    private void OnConfirmPressed() => _decision.TrySetResult(ReturnToMenuDecision.Confirm);
}
