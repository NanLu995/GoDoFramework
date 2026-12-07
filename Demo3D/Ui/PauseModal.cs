using System;
using Godot;
using GoDo;

#nullable enable

namespace Demo3D;

/// <summary>暂停期间保持响应的 Gameplay 模态界面。</summary>
public sealed partial class PauseModal : Control
{
    [Export] public NodePath ResumeButtonPath { get; set; } = null!;
    [Export] public NodePath ReturnToMenuButtonPath { get; set; } = null!;

    private Button? _resumeButton;
    private Button? _returnToMenuButton;
    private static readonly StringName AcceptAction = "ui_accept";
    private InputEventJoypadButton? _acceptBinding;

    public override void _Ready()
    {
        _resumeButton = RequireButton(ResumeButtonPath, "继续游戏");
        _returnToMenuButton = RequireButton(ReturnToMenuButtonPath, "返回主菜单");
        _resumeButton.Pressed += OnResumePressed;
        _returnToMenuButton.Pressed += OnReturnToMenuPressed;
        _acceptBinding = Demo3DFlowCoordinator.AddControllerBinding(AcceptAction, JoyButton.A);
        _resumeButton.GrabFocus();
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_resumeButton))
            _resumeButton!.Pressed -= OnResumePressed;
        if (IsInstanceValid(_returnToMenuButton))
            _returnToMenuButton!.Pressed -= OnReturnToMenuPressed;

        _resumeButton = null;
        _returnToMenuButton = null;
        Demo3DFlowCoordinator.RemoveControllerBinding(AcceptAction, _acceptBinding);
        _acceptBinding = null;
    }

    private void OnResumePressed() => RequestResume();

    internal void RequestResume()
    {
        if (_resumeButton!.Disabled)
            return;

        SetButtonsDisabled(true);
        EventChannel.Emit<ResumeSelectedEvent>();
    }

    private void OnReturnToMenuPressed()
    {
        if (_returnToMenuButton!.Disabled)
            return;

        EventChannel.Emit<ReturnToMenuSelectedEvent>();
    }

    private Button RequireButton(NodePath path, string description)
    {
        Button? button = GetNodeOrNull<Button>(path);
        if (!IsInstanceValid(button))
            throw new InvalidOperationException($"PauseModal 缺少{description}按钮引用。");

        return button!;
    }

    private void SetButtonsDisabled(bool disabled)
    {
        _resumeButton!.Disabled = disabled;
        _returnToMenuButton!.Disabled = disabled;
    }
}
