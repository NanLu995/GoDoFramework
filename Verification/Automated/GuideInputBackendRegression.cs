using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using GoDo;
using GoDo.GuideInput;
using GuideCs;
using GodotFileAccess = Godot.FileAccess;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>GoDo GUIDE 输入适配包的安装、Context 与采样回归入口。</summary>
public sealed partial class GuideInputBackendRegression : Node
{
    private const string FixtureRoot = "res://Verification/Automated/Fixtures/GuideInput";
    private const string PersistenceSlotName = "godo-regression-input-bindings";
    private static readonly SaveSlot PersistenceSlot = SaveSlot.Create(PersistenceSlotName);
    private static readonly InputActionId Look = InputActionId.Create("gameplay.look");
    private static readonly InputActionId Jump = InputActionId.Create("gameplay.jump");
    private static readonly InputActionId Confirm = InputActionId.Create("ui.confirm");
    private static readonly InputContextId Gameplay = InputContextId.Create("gameplay");
    private static readonly InputContextId Menu = InputContextId.Create("menu");
    private static readonly InputBindingId JumpKeyboard = InputBindingId.Create("gameplay.jump.keyboard");
    private static readonly InputBindingId JumpGamepad = InputBindingId.Create("gameplay.jump.gamepad");
    private static readonly InputBindingId ConfirmKeyboard = InputBindingId.Create("ui.confirm.keyboard");

    private InputService? _service;
    private ISaveService? _saveService;
    private Node _guideNode = null!;
    private int _originalGuideProcessPriority;
    private int _bindingChangeCount;

    /// <inheritdoc />
    public override async void _Ready()
    {
        try
        {
            _guideNode = GetNode<Node>("/root/GUIDE");
            _originalGuideProcessPriority = _guideNode.ProcessPriority;
            _service = Services.Get<IInputService>() as InputService ??
                throw new InvalidOperationException("IInputService 不是 InputService 实例。");
            _saveService = Services.Get<ISaveService>();
            _saveService.Delete(PersistenceSlot);

            GuideInputProfile profile = CreateProfile();
            Assert(
                (new GuideInputBackend(profile).Capabilities &
                    InputBackendCapabilities.RebindingPersistence) == 0,
                "未配置 SaveService 的旧构造方式错误声明了持久化能力");
            var installer = new GuideInputBackendInstaller
            {
                Profile = profile,
                PersistenceSlot = PersistenceSlotName,
            };
            AddChild(installer);

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            Assert(_service.IsReady, "Installer 没有安装 GUIDE 后端");
            VerifyRuntimeOrder();
            EventChannel.Bind<InputBindingsChangedEvent>(this, OnBindingsChanged);
            VerifyTransitionAggregation(profile);
            VerifyGameplayContext();
            await AdvanceInputFrames();
            Assert(!_service.Frame.Pressed(Jump), "Jump 释放后缓存仍处于按下状态");
            VerifyMenuIsolation();
            await AdvanceInputFrames();
            VerifyLookSampling();
            VerifyDeviceTracking();
            VerifyPromptQuery();
            await VerifyRebinding();
            await VerifyBindingSwap();
            await VerifyPersistence();
            MeasureBackendAllocations();
            VerifyShutdown();

            GD.Print("[GuideInputBackendRegression] PASS (12/12)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            _service?.Shutdown();
            GD.PushError($"[GuideInputBackendRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
        finally
        {
            try
            {
                _saveService?.Delete(PersistenceSlot);
            }
            catch (Exception cleanupException)
            {
                GD.PushError($"[GuideInputBackendRegression] 清理持久化测试槽位失败: {cleanupException}");
            }
        }
    }

    private void VerifyGameplayContext()
    {
        _service!.SetBaseContext(Gameplay);
        InjectKey(Key.Space, pressed: true);
        EvaluateAndSample();

        InputFrame frame = _service.Frame;
        Assert(frame.Pressed(Jump), "Gameplay Context 没有输出 Jump");
        Assert(frame.JustPressed(Jump), "Jump 首次触发没有进入 JustPressed");
        Assert(!frame.Pressed(Confirm), "Gameplay Context 错误输出 Confirm");

        InjectKey(Key.Space, pressed: false);
        EvaluateAndSample();
    }

    private void VerifyRuntimeOrder()
    {
        Node runtime = GetNode<Node>("/root/GoDoRuntime");
        Node guideCs = GetNode<Node>("/root/GuideCs");
        Assert(_guideNode.ProcessMode == ProcessModeEnum.Always, "GUIDE 未使用 ProcessMode.Always");
        Assert(guideCs.ProcessMode == ProcessModeEnum.Always, "GuideCs 未使用 ProcessMode.Always");
        Assert(runtime.ProcessMode == ProcessModeEnum.Always, "GoDoRuntime 未使用 ProcessMode.Always");
        Assert(_guideNode.ProcessPriority < runtime.ProcessPriority,
            "GuideInputBackend 未显式保证 GUIDE 先于 GoDoRuntime 更新");
    }

    private void VerifyTransitionAggregation(GuideInputProfile profile)
    {
        _service!.SetBaseContext(Gameplay);
        GuideAction action = Utility.GetCachedOrNew<GuideAction>(
            profile.Actions[1].GuideActionResource) ??
            throw new InvalidOperationException("无法取得 Jump GUIDE Action 包装。");

        action.BaseGuideObject.Call("_completed", Vector3.Zero);
        _service.Update();

        action.BaseGuideObject.Call("_started", Vector3.One);
        action.BaseGuideObject.Call("_ongoing", Vector3.One, 0.05f);
        _service.Update();
        InputActionFrameState holdStarted = _service.Frame.GetState(Jump);
        Assert(holdStarted.Status == InputActionStatus.Ongoing,
            "Hold 开始后的 GUIDE Action 状态不是 Ongoing");
        Assert(holdStarted.Transitions == InputActionTransitions.Started,
            $"Started + Ongoing 错误重复产生 Transition: {holdStarted.Transitions}");

        action.BaseGuideObject.Call("_triggered", Vector3.One, 0.1f);
        action.BaseGuideObject.Call("_completed", Vector3.Zero);
        _service.Update();
        InputActionFrameState holdOneShot = _service.Frame.GetState(Jump);
        Assert(
            holdOneShot.Transitions ==
                (InputActionTransitions.Performed | InputActionTransitions.Completed),
            $"Hold one-shot 的 Performed + Completed 累积错误: {holdOneShot.Transitions}");

        action.BaseGuideObject.Call("_started", Vector3.One);
        action.BaseGuideObject.Call("_triggered", Vector3.One, 0.1f);
        action.BaseGuideObject.Call("_completed", Vector3.Zero);
        _service.Update();
        InputActionFrameState combined = _service.Frame.GetState(Jump);
        Assert(combined.Status == InputActionStatus.Idle, "完成后的 GUIDE Action 状态不是 Idle");
        Assert(
            combined.Transitions ==
                (InputActionTransitions.Started |
                 InputActionTransitions.Performed |
                 InputActionTransitions.Completed),
            $"Tap/Pulse 同窗口 Transition 累积错误: {combined.Transitions}");

        _service.Update();
        Assert(_service.Frame.GetState(Jump).Transitions == InputActionTransitions.None,
            "GUIDE Sample 后没有清空 Transition 累积");

        action.BaseGuideObject.Call("_started", Vector3.One);
        action.BaseGuideObject.Call("_triggered", Vector3.One, 0.1f);
        _service.Update();
        Assert(_service.Frame.GetState(Jump).Transitions ==
            (InputActionTransitions.Started | InputActionTransitions.Performed),
            "Hold continuous 首次触发没有产生 Started + Performed");

        action.BaseGuideObject.Call("_triggered", Vector3.One, 0.1f);
        action.BaseGuideObject.Call("_triggered", Vector3.One, 0.1f);
        _service.Update();
        InputActionFrameState holdContinuous = _service.Frame.GetState(Jump);
        Assert(holdContinuous.Status == InputActionStatus.Performed,
            "Hold continuous 重复 Triggered 后没有保持 Performed");
        Assert(holdContinuous.Transitions == InputActionTransitions.None,
            "Hold continuous 的重复 Triggered 再次产生 Performed Transition");

        action.BaseGuideObject.Call("_completed", Vector3.Zero);
        _service.Update();
        action.BaseGuideObject.Call("_started", Vector3.One);
        action.BaseGuideObject.Call("_cancelled", Vector3.Zero);
        _service.Update();
        InputActionFrameState cancelled = _service.Frame.GetState(Jump);
        Assert((cancelled.Transitions & InputActionTransitions.Cancelled) != 0,
            "GUIDE Cancelled 未进入 Transition 累积");
        Assert((cancelled.Transitions & InputActionTransitions.Completed) == 0,
            "GUIDE Cancelled 后紧随的 Completed 未被归并");

        action.BaseGuideObject.Set("_trigger_hold_threshold", 0.1f);
        action.BaseGuideObject.Call("_started", Vector3.One);
        action.BaseGuideObject.Call("_ongoing", Vector3.One, 0.2f);
        _service.Update();
        Assert(_service.Frame.GetState(Jump).ElapsedRatio == 1f,
            "GUIDE 越界 ElapsedRatio 未在适配边界规范化");
        action.BaseGuideObject.Call("_cancelled", Vector3.Zero);
        _service.Update();
    }

    private void VerifyMenuIsolation()
    {
        _service!.SetBaseContext(Menu);
        InjectKey(Key.Space, pressed: true);
        EvaluateAndSample();

        InputFrame frame = _service.Frame;
        Assert(frame.Pressed(Confirm), "Menu Context 没有输出 Confirm");
        Assert(!frame.Pressed(Jump), "切换 Menu 后 Gameplay Jump 仍被触发");

        InjectKey(Key.Space, pressed: false);
        EvaluateAndSample();
    }

    private void VerifyLookSampling()
    {
        _service!.SetBaseContext(Gameplay);
        Guide.InjectInput(new InputEventMouseMotion { Relative = new Vector2(6f, -3f) });
        EvaluateAndSample();

        Assert(
            _service.Frame.Axis2(Look).IsEqualApprox(new Vector2(6f, -3f)),
            "GUIDE Look 没有通过 InputFrame 输出");
    }

    private void VerifyShutdown()
    {
        GuideInputDeviceTracker tracker = GetNode<GuideInputDeviceTracker>(
            $"/root/GoDoRuntime/{GuideInputDeviceTracker.NodeName}");
        _service!.Shutdown();
        Assert(!_service.IsReady, "关闭后 InputService 仍处于就绪状态");
        Assert(Guide.GetEnabledMappingContexts().Count == 0, "关闭后 GUIDE Context 没有清空");
        Assert(tracker.IsQueuedForDeletion(), "关闭后设备跟踪节点没有进入释放队列");
        Assert(_guideNode.ProcessPriority == _originalGuideProcessPriority,
            "关闭后没有恢复 GUIDE 原 ProcessPriority");
    }

    private void VerifyDeviceTracking()
    {
        Assert(
            (_service!.Capabilities & InputBackendCapabilities.DeviceTracking) != 0,
            "GUIDE 后端没有声明 DeviceTracking 能力");
        GuideInputDeviceTracker tracker = GetNode<GuideInputDeviceTracker>(
            $"/root/GoDoRuntime/{GuideInputDeviceTracker.NodeName}");

        tracker._Input(new InputEventJoypadMotion { Device = 0, AxisValue = 0.24f });
        _service.Update();
        Assert(_service.ActiveDevice == InputDeviceKind.Unknown, "摇杆噪声错误切换到手柄");

        tracker._Input(new InputEventJoypadMotion { Device = 0, AxisValue = 0.25f });
        _service.Update();
        Assert(_service.ActiveDevice == InputDeviceKind.Gamepad, "有效摇杆输入没有切换到手柄");

        tracker._Input(new InputEventMouseButton { Device = -1, Pressed = true });
        _service.Update();
        Assert(_service.ActiveDevice == InputDeviceKind.Gamepad, "模拟鼠标事件错误覆盖了实体设备");

        tracker._Input(new InputEventKey { Pressed = true, Echo = false });
        _service.Update();
        Assert(_service.ActiveDevice == InputDeviceKind.KeyboardMouse, "键盘输入没有切换设备");

        tracker._Input(new InputEventJoypadButton { Device = -2, Pressed = true });
        _service.Update();
        Assert(_service.ActiveDevice == InputDeviceKind.Touch, "虚拟摇杆没有归类为触摸");
    }

    private async Task VerifyRebinding()
    {
        Assert(
            (_service!.Capabilities & InputBackendCapabilities.Rebinding) != 0,
            "GUIDE 后端没有声明 Rebinding 能力");
        Assert(_service.TryGetRebinding(out IInputRebinding? rebinding), "GUIDE 后端没有提供重绑定接口");

        InputBindingInfo initial = rebinding!.GetBinding(JumpKeyboard);
        Assert(initial.CurrentDisplayText == "Space", "Jump 默认绑定显示错误");
        Assert(initial.IsDefault, "Jump 初始绑定没有标记为默认值");
        Assert(rebinding.GetBindings(Gameplay).Count == 2, "Gameplay 重绑定槽位数量错误");

        InputBindingCandidate space = await CaptureKey(rebinding, JumpKeyboard, Key.Space);
        IReadOnlyList<InputBindingInfo> conflicts = rebinding.FindConflicts(JumpKeyboard, space);
        Assert(conflicts.Count == 1, "Space 冲突数量错误");
        Assert(conflicts[0].BindingId == ConfirmKeyboard, "Space 没有命中 Menu Confirm 冲突");

        InputBindingCandidate keyJ = await CaptureKey(rebinding, JumpKeyboard, Key.J);
        Assert(rebinding.FindConflicts(JumpKeyboard, keyJ).Count == 0, "J 错误报告冲突");
        int beforeApply = _bindingChangeCount;
        rebinding.Apply(JumpKeyboard, keyJ);
        Assert(_bindingChangeCount == beforeApply + 1, "应用绑定没有发布变化通知");
        Assert(rebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J", "应用后绑定查询没有更新");

        _service.SetBaseContext(Gameplay);
        _service.Update();
        Assert(!_service.Frame.Pressed(Jump), "改绑测试前 Jump 缓存仍处于按下状态");
        InjectKey(Key.Space, pressed: true);
        EvaluateAndSample();
        Assert(!_service.Frame.Pressed(Jump), "改绑后 Space 仍触发 Jump");
        InjectKey(Key.Space, pressed: false);
        EvaluateAndSample();
        await AdvanceInputFrames();
        InjectKey(Key.J, pressed: true);
        EvaluateAndSample();
        Assert(_service.Frame.Pressed(Jump), "改绑后 J 没有触发 Jump");
        InjectKey(Key.J, pressed: false);
        EvaluateAndSample();
        await AdvanceInputFrames();

        int beforeRestore = _bindingChangeCount;
        rebinding.RestoreDefault(JumpKeyboard);
        Assert(_bindingChangeCount == beforeRestore + 1, "恢复默认绑定没有发布变化通知");
        Assert(rebinding.GetBinding(JumpKeyboard).IsDefault, "恢复后 Jump 不是默认绑定");

        Task<InputBindingCandidate?> cancelled = rebinding.CaptureAsync(JumpKeyboard);
        Assert(rebinding.IsCapturing, "捕获开始后 IsCapturing 为 false");
        rebinding.CancelCapture();
        Assert(await cancelled == null, "取消捕获没有返回 null");
        Assert(!rebinding.IsCapturing, "取消后 IsCapturing 仍为 true");
    }

    private async Task VerifyBindingSwap()
    {
        Assert(_service!.TryGetRebinding(out IInputRebinding? rebinding), "没有重绑定服务");
        var swaps = rebinding as IInputRebindingSwap ?? throw new InvalidOperationException("后端未提供交换能力");
        var guideRebinding = (GuideInputRebinding)rebinding!;
        InputBindingCandidate keyJ = await CaptureKey(guideRebinding, JumpKeyboard, Key.J);
        guideRebinding.Apply(JumpKeyboard, keyJ);
        InputBindingCandidate space = await CaptureKey(guideRebinding, JumpKeyboard, Key.Space);

        int changesBefore = _bindingChangeCount;
        Assert(swaps.PrepareSwap(JumpKeyboard, keyJ) is null, "允许交换相同输入");
        Assert(swaps.PrepareSwap(JumpGamepad, keyJ) is null, "允许跨设备种类交换");
        Assert(_bindingChangeCount == changesBefore, "拒绝的预览发布了绑定变化");

        guideRebinding.Apply(JumpGamepad, space);
        changesBefore = _bindingChangeCount;
        Assert(swaps.PrepareSwap(JumpKeyboard, space) is null, "多个候选冲突仍生成了交换预览");
        Assert(_bindingChangeCount == changesBefore, "多重冲突拒绝发布了绑定变化");

        guideRebinding.Apply(JumpGamepad, keyJ);
        changesBefore = _bindingChangeCount;
        Assert(swaps.PrepareSwap(JumpKeyboard, space) is null, "反向绑定还有冲突仍生成了交换预览");
        Assert(_bindingChangeCount == changesBefore, "反向冲突拒绝发布了绑定变化");
        guideRebinding.RestoreDefault(JumpGamepad);

        InputBindingSwap stale = swaps.PrepareSwap(JumpKeyboard, space) ??
            throw new InvalidOperationException("有效冲突没有生成交换预览");
        Assert(stale.Target.BindingId == JumpKeyboard && stale.Target.CurrentDisplayText == "J" &&
            stale.Conflicting.BindingId == ConfirmKeyboard && stale.Conflicting.CurrentDisplayText == "Space",
            "交换预览未准确展示两个槽位和原按键");

        InputBindingCandidate keyK = await CaptureKey(guideRebinding, ConfirmKeyboard, Key.K);
        guideRebinding.Apply(ConfirmKeyboard, keyK);
        changesBefore = _bindingChangeCount;
        Assert(!swaps.TryApplySwap(stale), "绑定改变后仍接受了旧预览");
        Assert(_bindingChangeCount == changesBefore &&
            guideRebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J" &&
            guideRebinding.GetBinding(ConfirmKeyboard).CurrentDisplayText == "K", "过期预览改变了原绑定");
        guideRebinding.RestoreDefault(ConfirmKeyboard);

        GuideRemappingConfig previous = guideRebinding.GetConfiguration();
        changesBefore = _bindingChangeCount;
        InputBindingSwap plan = swaps.PrepareSwap(JumpKeyboard, space) ??
            throw new InvalidOperationException("恢复单一冲突后无法预览");
        Assert(_bindingChangeCount == changesBefore, "有效预览修改了绑定");

        bool bothBindingsVisible = false;
        void ObserveSwap(InputBindingsChangedEvent _) =>
            bothBindingsVisible = guideRebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "Space" &&
                guideRebinding.GetBinding(ConfirmKeyboard).CurrentDisplayText == "J";
        EventChannel.On<InputBindingsChangedEvent>(ObserveSwap);
        try
        {
            Assert(swaps.TryApplySwap(plan), "确认后没有应用双槽位交换");
        }
        finally
        {
            EventChannel.Off<InputBindingsChangedEvent>(ObserveSwap);
        }

        Assert(_bindingChangeCount == changesBefore + 1 && bothBindingsVisible, "交换未通过一次通知呈现两个新绑定");
        Assert(!swaps.TryApplySwap(plan) && _bindingChangeCount == changesBefore + 1, "已应用的预览可被重放");
        await VerifySwappedKey(Gameplay, Jump, Key.Space);
        await VerifySwappedKey(Menu, Confirm, Key.J);

        Assert(_service.TryGetRebindingPersistence(out IInputRebindingPersistence? persistence), "没有重绑定持久化服务");
        persistence!.Save();
        guideRebinding.ApplyConfiguration(previous);
        Assert(guideRebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J" &&
            guideRebinding.GetBinding(ConfirmKeyboard).CurrentDisplayText == "Space", "交换污染了修改前的配置快照");
        Assert(persistence.LoadAndApply() == InputBindingLoadStatus.Loaded &&
            guideRebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "Space" &&
            guideRebinding.GetBinding(ConfirmKeyboard).CurrentDisplayText == "J", "重载后没有恢复交换的两个绑定");
        guideRebinding.ApplyConfiguration(new GuideRemappingConfig());
    }

    private async Task VerifySwappedKey(InputContextId context, InputActionId action, Key key)
    {
        _service!.SetBaseContext(context);
        await AdvanceInputFrames();
        InjectKey(key, pressed: true);
        try
        {
            EvaluateAndSample();
            Assert(_service.Frame.Pressed(action), $"交换后的 {key} 未触发 {action.Value}");
        }
        finally
        {
            InjectKey(key, pressed: false);
            EvaluateAndSample();
        }
        await AdvanceInputFrames();
    }

    private void VerifyPromptQuery()
    {
        Assert(
            (_service!.Capabilities & InputBackendCapabilities.PromptQuery) != 0,
            "GUIDE 后端没有声明 PromptQuery 能力");
        Assert(_service.TryGetPromptQuery(out IInputPromptQuery? prompts), "GUIDE 后端没有提供提示查询接口");

        IReadOnlyList<InputPromptInfo> keyboard = prompts!.GetPrompts(
            Gameplay,
            Jump,
            InputDeviceKind.KeyboardMouse);
        Assert(keyboard.Count == 1, "Keyboard Jump 提示数量错误");
        Assert(keyboard[0].BindingId == JumpKeyboard, "Keyboard Jump 提示 Binding 错误");
        Assert(keyboard[0].DisplayText == "Space", "Keyboard Jump 提示文本错误");

        IReadOnlyList<InputPromptInfo> gamepad = prompts.GetPrompts(
            Gameplay,
            Jump,
            InputDeviceKind.Gamepad);
        Assert(gamepad.Count == 1, "Gamepad Jump 提示数量错误");
        Assert(gamepad[0].BindingId == JumpGamepad, "Gamepad Jump 提示 Binding 错误");
        Assert(gamepad[0].DisplayText == "Gamepad A", "Gamepad Jump 提示文本错误");
        Assert(
            prompts.GetPrompts(Gameplay, Jump, InputDeviceKind.Touch).Count == 0,
            "没有 Touch 绑定的 Action 返回了提示");
        AssertThrows<ArgumentOutOfRangeException>(
            () => prompts.GetPrompts(Gameplay, Jump, InputDeviceKind.Unknown),
            "GUIDE 提示查询接受了 Unknown 设备");
    }

    private async Task VerifyPersistence()
    {
        Assert(
            (_service!.Capabilities & InputBackendCapabilities.RebindingPersistence) != 0,
            "GUIDE 后端没有声明 RebindingPersistence 能力");
        Assert(
            _service.TryGetRebindingPersistence(out IInputRebindingPersistence? persistence),
            "GUIDE 后端没有提供绑定持久化接口");
        Assert(_service.TryGetRebinding(out IInputRebinding? rebinding), "GUIDE 后端没有提供重绑定接口");

        InputBindingCandidate keyJ = await CaptureKey(rebinding!, JumpKeyboard, Key.J);
        rebinding!.Apply(JumpKeyboard, keyJ);
        persistence!.Save();
        rebinding.RestoreDefault(JumpKeyboard);
        Assert(rebinding.GetBinding(JumpKeyboard).IsDefault, "持久化加载前没有恢复默认绑定");

        int beforeLoad = _bindingChangeCount;
        InputBindingLoadStatus loaded = persistence.LoadAndApply();
        Assert(_bindingChangeCount == beforeLoad + 1, "加载绑定没有发布变化通知");
        Assert(loaded == InputBindingLoadStatus.Loaded, "正式绑定配置加载状态错误");
        Assert(rebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J", "保存的 J 绑定没有恢复");

        persistence.Save();
        rebinding.RestoreDefault(JumpKeyboard);
        persistence.Save();
        CorruptPrimaryPersistenceFile();

        InputBindingLoadStatus recovered = persistence.LoadAndApply();
        Assert(recovered == InputBindingLoadStatus.RecoveredFromBackup, "损坏正式配置没有从备份恢复");
        Assert(rebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J", "备份没有恢复 J 绑定");

        var guideRebinding = (GuideInputRebinding)rebinding;
        var codec = new GuideInputRemappingCodec();
        _saveService!.Save(PersistenceSlot, guideRebinding.GetConfiguration(), 99, codec);
        _saveService.Save(PersistenceSlot, guideRebinding.GetConfiguration(), 99, codec);
        int beforeFailedLoad = _bindingChangeCount;
        AssertThrows<SaveException>(
            () => persistence.LoadAndApply(),
            "未知版本的正式配置与备份没有失败");
        Assert(_bindingChangeCount == beforeFailedLoad, "加载失败错误发布了绑定变化通知");
        Assert(rebinding.GetBinding(JumpKeyboard).CurrentDisplayText == "J", "加载失败改变了当前绑定");

        _saveService.Delete(PersistenceSlot);
        InputBindingLoadStatus defaults = persistence.LoadAndApply();
        Assert(defaults == InputBindingLoadStatus.DefaultsApplied, "缺少配置时加载状态错误");
        Assert(rebinding.GetBinding(JumpKeyboard).IsDefault, "缺少配置时没有应用默认绑定");
    }

    private void OnBindingsChanged(InputBindingsChangedEvent _) => _bindingChangeCount++;

    private static void CorruptPrimaryPersistenceFile()
    {
        string path = $"user://saves/{PersistenceSlotName}.gdsave";
        using GodotFileAccess file = GodotFileAccess.Open(path, GodotFileAccess.ModeFlags.Write) ??
            throw new InvalidOperationException("无法打开绑定配置正式文件进行损坏模拟。");
        file.StoreBuffer(new byte[] { 1, 2, 3 });
    }

    private Task<InputBindingCandidate> CaptureKey(
        IInputRebinding rebinding,
        InputBindingId binding,
        Key key)
    {
        Task<InputBindingCandidate?> capture = rebinding.CaptureAsync(binding);
        GuideInputDetector detector = GetNode<GuideInputDetector>(
            $"/root/GoDoRuntime/{GuideInputRebinding.DetectorNodeName}");
        detector.AbortDetection();
        var detected = new GuideInputKey
        {
            Key = key,
            AllowAdditionalModifiers = true,
        };
        detector.BaseGuideDetector.EmitSignal("input_detected", detected.BaseGuideObject);

        return AwaitCandidate(capture);
    }

    private static async Task<InputBindingCandidate> AwaitCandidate(Task<InputBindingCandidate?> capture) =>
        await capture ?? throw new InvalidOperationException("模拟输入捕获错误返回 null。");

    private void MeasureBackendAllocations()
    {
        for (int index = 0; index < 10; index++)
            _service!.Update();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 1_000; index++)
            _service!.Update();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        GD.Print($"[GuideInputBackendRegression] PERF: 3 Actions x 1000 samples allocated {allocated} bytes");
        Assert(allocated == 0, $"GuideInputBackend Sample 稳态产生托管分配: {allocated} bytes");
    }

    private void EvaluateAndSample()
    {
        _guideNode.Call("_process", 1.0 / 60.0);
        _service!.Update();
    }

    private async Task AdvanceInputFrames()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static GuideInputProfile CreateProfile()
    {
        var profile = new GuideInputProfile();
        profile.Actions.Add(CreateAction("gameplay.look", "look.tres"));
        profile.Actions.Add(CreateAction("gameplay.jump", "jump.tres"));
        profile.Actions.Add(CreateAction("ui.confirm", "confirm.tres"));
        profile.Contexts.Add(CreateContext("gameplay", "gameplay_context.tres"));
        profile.Contexts.Add(CreateContext("menu", "menu_context.tres"));
        profile.Bindings.Add(CreateBinding("gameplay.jump.keyboard", "gameplay", "gameplay.jump", 0));
        profile.Bindings.Add(CreateBinding("gameplay.jump.gamepad", "gameplay", "gameplay.jump", 1));
        profile.Bindings.Add(CreateBinding("ui.confirm.keyboard", "menu", "ui.confirm", 0));
        return profile;
    }

    private static GuideInputActionBinding CreateAction(string id, string fileName) => new()
    {
        ActionId = id,
        GuideActionResource = LoadResource(fileName),
    };

    private static GuideInputContextBinding CreateContext(string id, string fileName) => new()
    {
        ContextId = id,
        GuideContextResource = LoadResource(fileName),
    };

    private static GuideInputBindingDefinition CreateBinding(
        string bindingId,
        string contextId,
        string actionId,
        int mappingIndex) => new()
    {
        BindingId = bindingId,
        ContextId = contextId,
        ActionId = actionId,
        MappingIndex = mappingIndex,
    };

    private static Resource LoadResource(string fileName) =>
        ResourceLoader.Load<Resource>($"{FixtureRoot}/{fileName}") ??
        throw new InvalidOperationException($"无法加载 GUIDE 回归资源: {fileName}");

    private static void InjectKey(Key key, bool pressed)
    {
        Guide.InjectInput(new InputEventKey
        {
            PhysicalKeycode = key,
            Keycode = key,
            Pressed = pressed,
        });
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertThrows<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }
}
