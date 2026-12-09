using System;
using System.Threading.Tasks;
using Demo3D;
using Friflo.Engine.ECS;
using Godot;
using GoDo;
using GoDo.GuideInput;
using GuideCs;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>验证 Demo3D 的 Procedure、Scene 与 UI 完整业务调用链。</summary>
public sealed partial class Demo3DFlowRegression : Node
{
    private const int MaxWaitFrames = 300;

    public override async void _Ready()
    {
        SceneTree tree = GetTree();
        try
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            Reparent(tree.Root);
            var placeholder = new Node { Name = "Demo3DFlowPlaceholder" };
            tree.Root.AddChild(placeholder);
            tree.CurrentScene = placeholder;
            Demo3DFlowCoordinator.EnsureInstalled(tree);
            Demo3DFlowCoordinator? coordinator =
                tree.Root.GetNodeOrNull<Demo3DFlowCoordinator>("Demo3DFlowCoordinator");
            Assert(coordinator is not null, "Demo3D 流程协调节点没有安装到 SceneTree.Root");

            IInputService input = Services.Get<IInputService>();
            await WaitUntilAsync(() => input.IsReady, "输入后端没有就绪");

            IProcedureService procedures = Services.Get<IProcedureService>();
            IUiService ui = Services.Get<IUiService>();

            await procedures.ChangeAsync<MainMenuProcedure>();
            AssertProcedure<MainMenuProcedure>(procedures, "首次进入主菜单");
            AssertCurrentScene("MainMenuScene");
            AssertTopView<MainMenuView>(ui, UiLayer.View, "主菜单 View");
#if DEBUG
            AssertDebugState<MainMenuProcedure>(
                procedures,
                ui,
                Demo3DKeys.MainMenuScene,
                sceneCount: 0,
                viewCount: 1,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 2);
#endif
            EventChannel.Emit<StartGameSelectedEvent>();
            await WaitForProcedureAsync<GameplayProcedure>(procedures);
            AssertCurrentScene("GameplayScene");
            AssertTopView<GameplayHud>(ui, UiLayer.Scene, "Gameplay HUD");
            AssertNoTopView(ui, UiLayer.View, "进入 Gameplay 后主菜单 View 仍然打开");
            Assert(!tree.Paused, "进入 Gameplay 后 SceneTree 错误地处于暂停状态");
            EcsSwarmDemo firstSwarm = RequireEcsSwarmDemo();
            await WaitUntilAsync(
                () => firstSwarm.VisualSyncCount >= 2,
                "ECS 群体没有同步到 MultiMesh");
            Assert(firstSwarm.Store.Count == EcsSwarmDemo.SwarmEntityCount,
                "ECS 群体实体数量不正确");
            Assert(firstSwarm.IsSimulationRunning, "ECS 群体宿主没有开始运行");
            EntityStore firstSwarmStore = firstSwarm.Store;
#if DEBUG
            AssertDebugState<GameplayProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 1,
                viewCount: 0,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 3);
#endif
            await VerifyReturnPriorityAsync(tree, input, ui);
            PushCancelKey(tree, pressed: true);
            Assert(tree.Paused, "暂停请求没有暂停 SceneTree");
            AssertTopView<PauseModal>(ui, UiLayer.Modal, "Pause Modal");
            int pausedSyncCount = firstSwarm.VisualSyncCount;
            int pausedUpdateCount = firstSwarm.SimulationUpdateCount;
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            Assert(firstSwarm.VisualSyncCount == pausedSyncCount,
                "SceneTree 暂停后 ECS 可视同步仍在推进");
            Assert(firstSwarm.SimulationUpdateCount == pausedUpdateCount,
                "SceneTree 暂停后 ECS System 仍在推进");
#if DEBUG
            AssertDebugState<GameplayProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 1,
                viewCount: 0,
                modalCount: 1,
                overlayCount: 0,
                cleanupCount: 3);
#endif

            PushCancelKey(tree, pressed: true, echo: true);
            PushCancelKey(tree, pressed: false);
            Assert(tree.Paused, "重复或释放 Esc 关闭了暂停菜单");
            PushControllerButton(tree, JoyButton.B, pressed: true);
            PushControllerButton(tree, JoyButton.B, pressed: false);
            Assert(!tree.Paused, "恢复请求没有恢复 SceneTree");
            AssertNoTopView(ui, UiLayer.Modal, "恢复后 Pause Modal 仍然打开");
            await WaitUntilAsync(
                () => firstSwarm.VisualSyncCount > pausedSyncCount,
                "SceneTree 恢复后 ECS 可视同步没有继续");
            Assert(firstSwarm.SimulationUpdateCount > pausedUpdateCount,
                "SceneTree 恢复后 ECS System 没有继续");
#if DEBUG
            AssertDebugState<GameplayProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 1,
                viewCount: 0,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 3);
#endif

            VerifyPauseOwnership(tree, ui);
            await VerifyLateHudProgressAsync(procedures, ui);

            for (int index = 3; index < 5; index++)
                EventChannel.Emit<CollectibleCollectedEvent>();

            await WaitForProcedureAsync<ResultProcedure>(procedures);
            Assert(tree.Paused, "进入 Result 后 Gameplay 没有暂停");
            AssertTopView<ResultView>(ui, UiLayer.View, "Result View");
            AssertNoTopView(ui, UiLayer.Scene, "进入 Result 后 Gameplay HUD 仍然打开");
#if DEBUG
            AssertDebugState<ResultProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 0,
                viewCount: 1,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 2);
#endif
            EventChannel.Emit<RetrySelectedEvent>();
            await WaitForProcedureAsync<GameplayProcedure>(procedures);
            Assert(!tree.Paused, "Retry 进入 Gameplay 后 SceneTree 仍然暂停");
            Assert(ReadHudProgress(GetGameplayHud(ui)) == "能量核心：0 / 5", "Retry 后 HUD 沿用了旧关卡进度");
            AssertNoTopView(ui, UiLayer.View, "Retry 后 Result View 仍然打开");
            EcsSwarmDemo secondSwarm = RequireEcsSwarmDemo();
            Assert(secondSwarm.Store.Count == EcsSwarmDemo.SwarmEntityCount,
                "Retry 后 ECS 群体实体数量不正确");
            Assert(!ReferenceEquals(firstSwarmStore, secondSwarm.Store),
                "Retry 后 ECS 群体复用了旧场景 World");
#if DEBUG
            AssertDebugState<GameplayProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 1,
                viewCount: 0,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 3);
#endif
            EventChannel.Emit<PauseRequestedEvent>();
#if DEBUG
            AssertDebugState<GameplayProcedure>(
                procedures,
                ui,
                Demo3DKeys.GameplayScene,
                sceneCount: 1,
                viewCount: 0,
                modalCount: 1,
                overlayCount: 0,
                cleanupCount: 3);
#endif
            await VerifyConfirmationCancellationAsync(tree, procedures, ui);
            AssertTopView<PauseModal>(ui, UiLayer.Modal, "确认前的暂停窗");
            EventChannel.Emit<ReturnToMenuSelectedEvent>();
            ReturnToMenuConfirmation confirmation = RequireConfirmation(ui);
            Button confirm = confirmation.ConfirmButton;
            confirm.EmitSignal(BaseButton.SignalName.Pressed);
            confirm.EmitSignal(BaseButton.SignalName.Pressed);
            await WaitForProcedureAsync<MainMenuProcedure>(procedures);
            AssertCurrentScene("MainMenuScene");
            AssertTopView<MainMenuView>(ui, UiLayer.View, "返回后的主菜单 View");
            AssertNoTopView(ui, UiLayer.Scene, "返回主菜单后 Gameplay HUD 仍然打开");
            AssertNoTopView(ui, UiLayer.Modal, "返回主菜单后 Pause Modal 仍然打开");
            Assert(!tree.Paused, "返回主菜单后 SceneTree 仍然暂停");
            Assert(
                GodotObject.IsInstanceValid(coordinator) && coordinator!.GetParent() == tree.Root,
                "Demo3D 流程协调节点没有跨主场景切换存活");
#if DEBUG
            AssertDebugState<MainMenuProcedure>(
                procedures,
                ui,
                Demo3DKeys.MainMenuScene,
                sceneCount: 0,
                viewCount: 1,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 2);
#endif

            await procedures.ChangeAsync(new FinishedProcedure());
            AssertNoTopView(ui, UiLayer.View, "结束回归后主菜单 View 仍然打开");
#if DEBUG
            AssertDebugState<FinishedProcedure>(
                procedures,
                ui,
                Demo3DKeys.MainMenuScene,
                sceneCount: 0,
                viewCount: 0,
                modalCount: 0,
                overlayCount: 0,
                cleanupCount: 0);
#endif
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            GD.Print("[Demo3DFlowRegression] PASS (1/1)");
            tree.Quit(0);
        }
        catch (Exception exception)
        {
            tree.Paused = false;
            GD.PushError($"[Demo3DFlowRegression] FAIL: {exception}");
            tree.Quit(1);
        }
    }

    private async Task VerifyConfirmationCancellationAsync(SceneTree tree, IProcedureService procedures, IUiService ui)
    {
        AssertTopView<PauseModal>(ui, UiLayer.Modal, "确认框下方的暂停窗");
        ui.TryGetTop(UiLayer.Modal, out Control? top);
        var pause = (PauseModal)top!;
        Button returnButton = pause.GetNode<Button>(pause.ReturnToMenuButtonPath);

        returnButton.GrabFocus();
        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        ReturnToMenuConfirmation confirmation = RequireConfirmation(ui);
        Assert(tree.Paused && tree.Root.GuiGetFocusOwner() == confirmation.CancelButton, "确认框默认焦点不是取消");
        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        Assert(RequireConfirmation(ui) == confirmation, "连续请求打开了第二个确认框");
        confirmation.CancelButton.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitForPauseModalAsync(ui, pause);
        Assert(tree.Paused && tree.Root.GuiGetFocusOwner() == returnButton, "取消后未恢复暂停菜单与焦点");

        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        RequireConfirmation(ui);
        PushCancelKey(tree, pressed: true);
        PushCancelKey(tree, pressed: false);
        await WaitForPauseModalAsync(ui, pause);
        Assert(tree.Paused, "Esc 关闭确认框时恢复了游戏");

        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        RequireConfirmation(ui);
        PushControllerButton(tree, JoyButton.B, pressed: true);
        PushControllerButton(tree, JoyButton.B, pressed: false);
        await WaitForPauseModalAsync(ui, pause);
        Assert(tree.Paused, "手柄 B 关闭确认框时恢复了游戏");

        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        RequireConfirmation(ui);
        PushControllerButton(tree, JoyButton.A, pressed: true);
        PushControllerButton(tree, JoyButton.A, pressed: false);
        await WaitForPauseModalAsync(ui, pause);
        Assert(tree.Paused, "手柄 A 激活默认取消按钮时恢复了游戏");

        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        confirmation = RequireConfirmation(ui);
        Task<ReturnToMenuDecision> closedDecision = confirmation.Decision;
        ui.Close(confirmation);
        await WaitUntilAsync(() => closedDecision.IsCanceled, "外部关闭后确认结果仍在等待");
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        AssertProcedure<GameplayProcedure>(procedures, "外部关闭确认框");
        Assert(tree.Paused, "外部关闭确认框时恢复了游戏");

        returnButton.EmitSignal(BaseButton.SignalName.Pressed);
        Task<ReturnToMenuDecision> interruptedDecision = RequireConfirmation(ui).Decision;
        await procedures.ChangeAsync<MainMenuProcedure>();
        await WaitUntilAsync(() => interruptedDecision.IsCanceled, "流程退出后确认结果仍在等待");
        AssertNoTopView(ui, UiLayer.Modal, "流程退出后仍有暂停界面");
        Assert(!tree.Paused, "流程退出后暂停请求仍有效");

        await procedures.ChangeAsync<GameplayProcedure>();
        EventChannel.Emit<PauseRequestedEvent>();
    }

    private Task WaitForPauseModalAsync(IUiService ui, PauseModal pause) =>
        WaitUntilAsync(() => ui.TryGetTop(UiLayer.Modal, out Control? view) && view == pause,
            "确认框未返回到原暂停菜单");

    private static ReturnToMenuConfirmation RequireConfirmation(IUiService ui)
    {
        if (ui.TryGetTop(UiLayer.Modal, out Control? view) && view is ReturnToMenuConfirmation confirmation)
            return confirmation;

        throw new InvalidOperationException("未打开返回主菜单确认框");
    }

    private static void VerifyPauseOwnership(SceneTree tree, IUiService ui)
    {
        Assert(ui.TryGetTop(UiLayer.Scene, out Control? view) && view is GameplayHud, "缺少 Gameplay HUD");
        var panel = view!.GetNode<SchedulerVerificationPanel>("SchedulerVerificationPanel");
        Button toggle = panel.GetNode<Button>(panel.PauseButtonPath);

        toggle.EmitSignal(BaseButton.SignalName.Pressed);
        EventChannel.Emit<PauseRequestedEvent>();
        EventChannel.Emit<ResumeSelectedEvent>();
        Assert(tree.Paused, "关闭暂停菜单覆盖了面板仍持有的暂停");
        Assert(Input.MouseMode == Input.MouseModeEnum.Visible, "仍暂停时重新锁定了鼠标");
        toggle.EmitSignal(BaseButton.SignalName.Pressed);
        Assert(!tree.Paused, "最后一个暂停请求未恢复运行");

        EventChannel.Emit<PauseRequestedEvent>();
        toggle.EmitSignal(BaseButton.SignalName.Pressed);
        Assert(tree.Paused, "面板取得暂停请求时改变了菜单的暂停状态");
        toggle.EmitSignal(BaseButton.SignalName.Pressed);
        Assert(tree.Paused, "释放面板的暂停覆盖了仍打开的暂停菜单");
        EventChannel.Emit<ResumeSelectedEvent>();
        Assert(!tree.Paused, "释放菜单的最后一个暂停请求后仍未恢复");

        tree.Paused = true;
        try
        {
            EventChannel.Emit<PauseRequestedEvent>();
            EventChannel.Emit<ResumeSelectedEvent>();
            Assert(tree.Paused, "最后一个请求未还原原有的暂停状态");
        }
        finally
        {
            tree.Paused = false;
        }

        using IDisposable first = Demo3DFlowCoordinator.AcquirePause(tree);
        using IDisposable second = Demo3DFlowCoordinator.AcquirePause(tree);
        first.Dispose();
        first.Dispose();
        Assert(tree.Paused, "同一个令牌重复释放导致另一个暂停请求失效");
        second.Dispose();
        Assert(!tree.Paused, "重复释放验证后未恢复场景状态");
    }

    private async Task VerifyReturnPriorityAsync(SceneTree tree, IInputService input, IUiService ui)
    {
        Assert(ui.TryGetTop(UiLayer.Scene, out Control? view) && view is GameplayHud, "缺少 Gameplay HUD");
        var hud = (GameplayHud)view!;
        Button button = hud.GetNode<Button>(hud.PauseButtonPath);
        bool guiHandled = false;
        void OnGuiInput(InputEvent inputEvent)
        {
            if (!inputEvent.IsActionPressed("ui_cancel"))
                return;

            guiHandled = true;
            button.AcceptEvent();
        }

        button.GrabFocus();
        button.GuiInput += OnGuiInput;
        try
        {
            PushCancelKey(tree, pressed: true);
            Assert(guiHandled && !tree.Paused, "GUI 消费的 Esc 触发了暂停");
        }
        finally
        {
            button.GuiInput -= OnGuiInput;
            button.ReleaseFocus();
        }

        PushCancelKey(tree, pressed: false);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Assert(input.TryGetRebinding(out IInputRebinding? rebinding), "缺少改键后端");
        GuideInputDetector detector = GetNode<GuideInputDetector>(
            $"/root/GoDoRuntime/{GuideInputRebinding.DetectorNodeName}");
        bool detectionStarted = false;
        void OnDetectionStarted() => detectionStarted = true;

        detector.DetectionStarted += OnDetectionStarted;
        try
        {
            Task<InputBindingCandidate?> capture = rebinding!.CaptureAsync(InputBindingId.Create("gameplay.jump.primary"));
            await WaitUntilAsync(() => detectionStarted, "GUIDE 未进入改键检测阶段");
            PushCancelKey(tree, pressed: true);
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            PushCancelKey(tree, pressed: false);
            await WaitUntilAsync(() => capture.IsCompleted, "Esc 没有结束改键采集");
            Assert(!tree.Paused, "改键期间的 Esc 触发了暂停");
            Assert(await capture is null, "Esc 被采集为新键");
            Assert(!rebinding.IsCapturing, "Esc 取消后仍在采集");
        }
        finally
        {
            detector.DetectionStarted -= OnDetectionStarted;
            if (rebinding!.IsCapturing)
                rebinding.CancelCapture();
        }
    }

    private static void PushCancelKey(SceneTree tree, bool pressed, bool echo = false)
    {
        using var key = new InputEventKey
        {
            Device = (int)InputEvent.DeviceIdKeyboard,
            Keycode = Key.Escape,
            PhysicalKeycode = Key.Escape,
            Pressed = pressed,
            Echo = echo,
        };
        tree.Root.PushInput(key);
    }

    private static void PushControllerButton(SceneTree tree, JoyButton button, bool pressed)
    {
        using var input = new InputEventJoypadButton { Device = 1, ButtonIndex = button, Pressed = pressed };
        tree.Root.PushInput(input);
    }

    private async Task VerifyLateHudProgressAsync(IProcedureService procedures, IUiService ui)
    {
        var gameplay = (GameplayProcedure)procedures.Current!;
        GameplayHud original = GetGameplayHud(ui);
        EventChannel.Emit<CollectibleCollectedEvent>();
        Assert(ReadHudProgress(original) == "能量核心：1 / 5", "原 HUD 没收到收集进度");
        using UiScope<GameplayHud> late = gameplay.OpenHud(ui);
        Assert(ReadHudProgress(late.View) == ReadHudProgress(original), "晚打开的 HUD 没收到当前进度");

        EventChannel.Emit<CollectibleCollectedEvent>();
        Assert(ReadHudProgress(original) == "能量核心：2 / 5" &&
            ReadHudProgress(late.View) == ReadHudProgress(original),
            "两个 HUD 没有同步更新进度");

        int callbackErrors = 0;
        void CountObservableErrors(ErrorReport report)
        {
            if (report.Module == nameof(ObservableValue<int>))
                callbackErrors++;
        }

        ErrorHub.OnError += CountObservableErrors;
        try
        {
            GameplayHud closingHud = late.View;
            late.Dispose();
            await WaitUntilAsync(() => !GodotObject.IsInstanceValid(closingHud), "晚打开的 HUD 关闭后未释放");
            EventChannel.Emit<CollectibleCollectedEvent>();
            Assert(ReadHudProgress(original) == "能量核心：3 / 5" && callbackErrors == 0,
                "关闭的 HUD 未解除观察，或仍在显示的 HUD 未更新");
        }
        finally
        {
            ErrorHub.OnError -= CountObservableErrors;
        }
    }

    private static GameplayHud GetGameplayHud(IUiService ui) =>
        ui.TryGetTop(UiLayer.Scene, out Control? view) && view is GameplayHud hud
            ? hud
            : throw new InvalidOperationException("缺少 Gameplay HUD");

    private static string ReadHudProgress(GameplayHud hud) =>
        hud.GetNode<Label>(hud.ProgressLabelPath).Text;

    private async Task WaitForProcedureAsync<TProcedure>(IProcedureService procedures)
        where TProcedure : IProcedure
    {
        await WaitUntilAsync(
            () => !procedures.IsChanging && procedures.Current is TProcedure,
            $"等待 Procedure {typeof(TProcedure).Name} 超时");
    }

    private async Task WaitUntilAsync(Func<bool> predicate, string failureMessage)
    {
        for (int frame = 0; frame < MaxWaitFrames; frame++)
        {
            if (predicate())
                return;

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        throw new InvalidOperationException(failureMessage);
    }

    private static void AssertProcedure<TProcedure>(
        IProcedureService procedures,
        string description)
        where TProcedure : IProcedure
    {
        Assert(
            procedures.Current is TProcedure && !procedures.IsChanging,
            $"{description}没有进入 {typeof(TProcedure).Name}");
    }

    private void AssertCurrentScene(string expectedName)
    {
        Node? scene = GetTree().CurrentScene;
        Assert(
            GodotObject.IsInstanceValid(scene) && scene!.Name == expectedName,
            $"当前主场景不是 {expectedName}");
    }

    private EcsSwarmDemo RequireEcsSwarmDemo()
    {
        EcsSwarmDemo? swarm = GetTree().CurrentScene?
            .GetNodeOrNull<EcsSwarmDemo>("EcsSwarmDemo");
        Assert(GodotObject.IsInstanceValid(swarm), "GameplayScene 缺少 EcsSwarmDemo");
        return swarm!;
    }

    private static void AssertTopView<TView>(
        IUiService ui,
        UiLayer layer,
        string description)
        where TView : Control
    {
        Assert(
            ui.TryGetTop(layer, out Control? view) && view is TView,
            $"{description}没有位于 {layer} 层顶部");
    }

    private static void AssertNoTopView(IUiService ui, UiLayer layer, string failureMessage)
    {
        Assert(!ui.TryGetTop(layer, out _), failureMessage);
    }

#if DEBUG
    private static void AssertDebugState<TProcedure>(
        IProcedureService procedures,
        IUiService ui,
        ResourceKey expectedSceneKey,
        int sceneCount,
        int viewCount,
        int modalCount,
        int overlayCount,
        int cleanupCount)
        where TProcedure : IProcedure
    {
        if (procedures is not ProcedureService procedureService)
            throw new InvalidOperationException("Demo3D 回归需要内置 ProcedureService Debug 快照。");
        if (ui is not UiService uiService)
            throw new InvalidOperationException("Demo3D 回归需要内置 UiService Debug 快照。");
        if (Services.Get<ISceneService>() is not SceneService sceneService)
            throw new InvalidOperationException("Demo3D 回归需要内置 SceneService Debug 快照。");

        ProcedureDebugSnapshot procedure = procedureService.GetDebugSnapshot();
        Assert(procedures.Current is TProcedure,
            $"当前 Procedure 不是 {typeof(TProcedure).Name}");
        Assert(procedure.CurrentName == procedures.Current?.Name,
            "Procedure Debug 当前流程与运行时状态不一致");
        Assert(procedure.LastSucceededName == procedures.Current?.Name,
            $"Procedure Debug 最近成功不是 {typeof(TProcedure).Name}");
        Assert(procedure.LastPhase == ProcedureDebugPhase.Entering,
            "Procedure Debug 最近阶段不是 Entering");
        Assert(procedure.LastResult == ProcedureDebugResult.Succeeded,
            "Procedure Debug 最近结果不是 Succeeded");
        Assert(procedure.HasActiveContext, "Procedure Debug 没有激活 Context");
        Assert(procedure.CleanupCount == cleanupCount,
            $"Procedure Debug 待清理项不是 {cleanupCount}");

        SceneDebugSnapshot scene = sceneService.GetDebugSnapshot();
        Assert(scene.CurrentPhase == SceneDebugPhase.Idle,
            "Scene Debug 完成后没有回到 Idle");
        Assert(scene.LastChangeKey == expectedSceneKey,
            $"Scene Debug 最近目标不是 {expectedSceneKey.Value}");
        Assert(scene.LastPhase == SceneDebugPhase.Committing,
            "Scene Debug 最近阶段不是 Committing");
        Assert(scene.LastResult == SceneDebugResult.Succeeded,
            "Scene Debug 最近结果不是 Succeeded");

        UiDebugSnapshot uiSnapshot = uiService.GetDebugSnapshot();
        Assert(uiSnapshot.Openings.Length == 0, "UI Debug 仍有未完成异步打开请求");
        Assert(uiSnapshot.LastResult == UiDebugOpenResult.None,
            "Demo3D 同步 UI 打开错误地污染了异步打开诊断");
        Assert(CountUiEntries(uiSnapshot, UiLayer.Scene) == sceneCount,
            $"UI Debug Scene 层数量不是 {sceneCount}");
        Assert(CountUiEntries(uiSnapshot, UiLayer.View) == viewCount,
            $"UI Debug View 层数量不是 {viewCount}");
        Assert(CountUiEntries(uiSnapshot, UiLayer.Modal) == modalCount,
            $"UI Debug Modal 层数量不是 {modalCount}");
        Assert(CountUiEntries(uiSnapshot, UiLayer.Overlay) == overlayCount,
            $"UI Debug Overlay 层数量不是 {overlayCount}");
    }

    private static int CountUiEntries(UiDebugSnapshot snapshot, UiLayer layer)
    {
        int count = 0;
        for (int index = 0; index < snapshot.Entries.Length; index++)
        {
            UiDebugEntry entry = snapshot.Entries[index];
            if (entry.Layer == layer && !entry.IsCached)
                count++;
        }

        return count;
    }
#endif

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class FinishedProcedure : IProcedure
    {
        public string Name => "Demo3DFlowFinished";

        public Task EnterAsync(ProcedureContext context) => Task.CompletedTask;

        public Task ExitAsync(ProcedureContext context) => Task.CompletedTask;
    }
}
