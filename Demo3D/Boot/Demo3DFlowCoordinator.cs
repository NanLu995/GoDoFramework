using System;
using System.Collections.Generic;
using Godot;
using GoDo;

#nullable enable

namespace Demo3D;

/// <summary>协调 Demo3D 跨主场景的返回输入和流程失败恢复。</summary>
internal sealed partial class Demo3DFlowCoordinator : Node
{
    private const string CoordinatorName = "Demo3DFlowCoordinator";
    private static readonly StringName CancelAction = "ui_cancel";

    private IProcedureService? _procedures;
    private InputEventJoypadButton? _cancelBinding;
    private readonly HashSet<PauseRequest> _pauseRequests = new();
    private bool _pausedBeforeRequests;

    public static void EnsureInstalled(SceneTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        Node? existing = tree.Root.GetNodeOrNull(CoordinatorName);
        if (existing is Demo3DFlowCoordinator)
            return;
        if (existing is not null)
        {
            throw new InvalidOperationException(
                $"SceneTree.Root 已存在同名节点: {CoordinatorName}");
        }

        tree.Root.AddChild(new Demo3DFlowCoordinator
        {
            Name = CoordinatorName,
            ProcessMode = ProcessModeEnum.Always,
        });
    }

    public override void _Ready()
    {
        _procedures = Services.Get<IProcedureService>();
        _procedures.RequestedChangeFailed += OnRequestedChangeFailed;
        _cancelBinding = AddControllerBinding(CancelAction, JoyButton.B);
    }

    public override void _ExitTree()
    {
        if (_procedures is not null)
            _procedures.RequestedChangeFailed -= OnRequestedChangeFailed;

        _procedures = null;
        RemoveControllerBinding(CancelAction, _cancelBinding);
        _cancelBinding = null;
        if (_pauseRequests.Count > 0)
        {
            _pauseRequests.Clear();
            GetTree().Paused = _pausedBeforeRequests;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(CancelAction) &&
            _procedures is { IsChanging: false, Current: GameplayProcedure gameplay } &&
            gameplay.TryHandleCancel())
        {
            GetViewport().SetInputAsHandled();
        }
    }

    internal static InputEventJoypadButton? AddControllerBinding(StringName action, JoyButton button)
    {
        var binding = new InputEventJoypadButton { ButtonIndex = button, Device = -1 };
        if (InputMap.ActionHasEvent(action, binding))
        {
            binding.Dispose();
            return null;
        }

        InputMap.ActionAddEvent(action, binding);
        return binding;
    }

    internal static void RemoveControllerBinding(StringName action, InputEventJoypadButton? binding)
    {
        if (binding is null)
            return;

        InputMap.ActionEraseEvent(action, binding);
        binding.Dispose();
    }

    internal static IDisposable AcquirePause(SceneTree tree)
    {
        Demo3DFlowCoordinator coordinator = tree.Root.GetNodeOrNull<Demo3DFlowCoordinator>(CoordinatorName) ??
            throw new InvalidOperationException("Demo3D 流程协调器尚未安装。");
        if (coordinator._pauseRequests.Count == 0)
        {
            coordinator._pausedBeforeRequests = tree.Paused;
            tree.Paused = true;
        }

        var request = new PauseRequest(coordinator);
        coordinator._pauseRequests.Add(request);
        return request;
    }

    private void ReleasePause(PauseRequest request)
    {
        if (_pauseRequests.Remove(request) && _pauseRequests.Count == 0)
            GetTree().Paused = _pausedBeforeRequests;
    }

    private sealed class PauseRequest(Demo3DFlowCoordinator owner) : IDisposable
    {
        public void Dispose() => owner.ReleasePause(this);
    }

    private async void OnRequestedChangeFailed(ProcedureChangeException exception)
    {
        IProcedureService? procedures = _procedures;
        if (procedures is null)
            return;

        LogHub.Warn(DescribeFailure(exception), nameof(Demo3DFlowCoordinator));
        if (procedures.Current is not null || procedures.IsChanging)
            return;

        try
        {
            await procedures.ChangeAsync<MainMenuProcedure>();
        }
        catch (Exception recoveryException)
        {
            ErrorHub.Report(
                recoveryException,
                nameof(Demo3DFlowCoordinator),
                "Demo3D 流程恢复到主菜单失败");
        }
    }

    private static string DescribeFailure(ProcedureChangeException exception)
    {
        string detail = $"Procedure={exception.ProcedureName}, Phase={exception.Phase}";
        return exception.InnerException switch
        {
            SceneChangeException scene =>
                $"{detail}, Scene={scene.Key.Value}, ScenePhase={scene.Phase}",
            UiOpenException ui =>
                $"{detail}, UI={ui.Key.Value}, UiPhase={ui.Phase}",
            _ => detail,
        };
    }
}
