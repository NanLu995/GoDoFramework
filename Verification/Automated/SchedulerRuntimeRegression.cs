using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>SchedulerService 真实帧采样、暂停语义与 Runtime 注册的无交互回归入口。</summary>
public sealed partial class SchedulerRuntimeRegression : Node
{
    private int _passed;

    /// <inheritdoc />
    public override async void _Ready()
    {
        try
        {
            ProcessMode = ProcessModeEnum.Always;
            ISchedulerService service = Services.Get<ISchedulerService>();

            await RunAsync("Runtime 注册 Scheduler 服务", () => VerifyRuntimeRegistrationAsync(service));
            await RunAsync("Process 与 Physics 真实阶段派发", () => VerifyRuntimePhasesAsync(service));
            await RunAsync("TimeScale 只影响 GameTime", () => VerifyRuntimeTimeScaleAsync(service));
            await RunAsync("场景树暂停只推进 RealTime", () => VerifyRuntimePauseAsync(service));
            await RunAsync("全局暂停令牌跟随 Owner 与控制器清理", VerifyPauseControllerLifecycleAsync);
            await RunAsync("持续低 FPS 不补发重复任务", () => VerifySustainedLowFpsAsync(service));
            await RunAsync("Owner 退出取消运行时任务", () => VerifyRuntimeOwnerAsync(service));
            await RunAsync("SchedulerService 退出取消等待", VerifyServiceExitAsync);
            await RunAsync("事件载荷、同帧竞争与清理", () => VerifyEventWaitRaceAsync(service));
            await RunAsync("事件等待校验、Token 与 Owner 取消", () => VerifyEventWaitCancellationAsync(service));
            await RunAsync("Runtime 关闭取消事件等待", () => VerifyEventWaitRuntimeStopAsync(service));

            GD.Print($"[SchedulerRuntimeRegression] PASS ({_passed}/11)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            Engine.TimeScale = 1d;
            GetTree().Paused = false;
            GD.PushError($"[SchedulerRuntimeRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }

    private async Task RunAsync(string name, Func<Task> verification)
    {
        await verification();
        _passed++;
        GD.Print($"[SchedulerRuntimeRegression] PASS: {name}");
    }

    private static Task VerifyRuntimeRegistrationAsync(ISchedulerService service)
    {
        Assert(service is SchedulerService scheduler && scheduler.IsInsideTree(),
            "Services 返回的不是已进入场景树的 SchedulerService");
#if DEBUG
        SchedulerDebugSnapshot snapshot = ((SchedulerService)service).GetDebugSnapshot();
        Assert(snapshot.ActiveCount == 0, "新注册 Scheduler 的 Debug 快照不是空状态");
#endif
        return Task.CompletedTask;
    }

    private async Task VerifyRuntimePhasesAsync(ISchedulerService service)
    {
        int processCount = 0;
        int physicsCount = 0;
        service.Schedule(0d, () => processCount++);
        service.Schedule(
            0d,
            () => physicsCount++,
            new ScheduleOptions(phase: SchedulePhase.Physics));

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        Assert(processCount == 1, "Process 任务没有在真实 Process 阶段执行一次");
        Assert(physicsCount == 1, "Physics 任务没有在真实 Physics 阶段执行一次");
    }

    private static async Task VerifyRuntimeTimeScaleAsync(ISchedulerService service)
    {
        double previousTimeScale = Engine.TimeScale;
        bool gameTriggered = false;
        bool unscaledTriggered = false;
        bool realTriggered = false;

        try
        {
            Engine.TimeScale = 0.1d;
            service.Schedule(0.03d, () => gameTriggered = true);
            service.Schedule(
                0.03d,
                () => unscaledTriggered = true,
                ScheduleOptions.UnscaledGameTime);
            service.Schedule(0.03d, () => realTriggered = true, ScheduleOptions.RealTime);

            await service.DelayAsync(0.1d, ScheduleOptions.RealTime);

            Assert(!gameTriggered, "GameTime 没有受较低 TimeScale 影响");
            Assert(unscaledTriggered, "UnscaledGameTime 错误受 TimeScale 影响");
            Assert(realTriggered, "RealTime 没有按真实时间执行");

            Engine.TimeScale = 1d;
            await service.DelayAsync(0.05d, ScheduleOptions.RealTime);
            Assert(gameTriggered, "恢复正常 TimeScale 后 GameTime 任务没有完成");
        }
        finally
        {
            Engine.TimeScale = previousTimeScale;
        }
    }

    private async Task VerifyRuntimePauseAsync(ISchedulerService service)
    {
        ScenePauseController controller = ScenePauseController.Install(GetTree());
        IDisposable? pause = null;
        bool gameTriggered = false;
        bool unscaledTriggered = false;
        bool realTriggered = false;

        try
        {
            service.Schedule(0.03d, () => gameTriggered = true);
            service.Schedule(
                0.03d,
                () => unscaledTriggered = true,
                ScheduleOptions.UnscaledGameTime);
            service.Schedule(0.03d, () => realTriggered = true, ScheduleOptions.RealTime);
            pause = controller.Acquire();

            await service.DelayAsync(0.08d, ScheduleOptions.RealTime);

            Assert(!gameTriggered, "暂停期间 GameTime 仍在推进");
            Assert(!unscaledTriggered, "暂停期间 UnscaledGameTime 仍在推进");
            Assert(realTriggered, "暂停期间 RealTime 没有推进");

            pause.Dispose();
            await service.DelayAsync(0.06d, ScheduleOptions.RealTime);
            Assert(gameTriggered && unscaledTriggered, "恢复后游戏时钟任务没有继续完成");
        }
        finally
        {
            pause?.Dispose();
        }
    }

    private async Task VerifyPauseControllerLifecycleAsync()
    {
        SceneTree tree = GetTree();
        ScenePauseController controller = ScenePauseController.Install(tree);
        Assert(ReferenceEquals(ScenePauseController.Install(tree), controller), "重复安装创建了第二个控制器");

        var owner = new Node();
        try
        {
            controller.Acquire(owner).Dispose();
            throw new InvalidOperationException("未入树的 Owner 取得了暂停令牌");
        }
        catch (ArgumentException)
        {
            Assert(!tree.Paused, "无效 Owner 改变了场景树暂停状态");
        }

        AddChild(owner);
        using IDisposable ownerLease = controller.Acquire(owner);
        using IDisposable otherLease = controller.Acquire();
        RemoveChild(owner);
        owner.Free();
        Assert(tree.Paused, "Owner 退树覆盖了另一方暂停");

        await AssertFailsAsync<InvalidOperationException>(Task.Run(otherLease.Dispose));
        Assert(tree.Paused, "工作线程释放改变了场景树暂停状态");
        otherLease.Dispose();
        Assert(!tree.Paused, "Owner 退树后仍遗留暂停令牌");

        using IDisposable oldLease = controller.Acquire(this);
        tree.Root.RemoveChild(controller);
        Assert(!tree.Paused, "控制器退出时没有恢复原状态");
        controller.Free();

        tree.Paused = true;
        ScenePauseController replacement = ScenePauseController.Install(tree);
        using IDisposable newLease = replacement.Acquire();
        oldLease.Dispose();
        Assert(tree.Paused, "旧控制器令牌影响了新控制器");
        tree.Root.RemoveChild(replacement);
        replacement.Free();
        Assert(tree.Paused && !ReferenceEquals(controller, replacement), "重新安装后的退出未还原已有暂停");
        tree.Paused = false;
    }

    private async Task VerifySustainedLowFpsAsync(ISchedulerService service)
    {
        int previousMaxFps = Engine.MaxFps;
        int callbackCount = 0;
        ScheduleHandle handle = default;

        try
        {
            Engine.MaxFps = 10;
            handle = service.ScheduleRepeating(
                0.02d,
                () => callbackCount++,
                ScheduleOptions.RealTime);

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            int previousCallbackCount = callbackCount;
            var stopwatch = Stopwatch.StartNew();

            for (int frame = 0; frame < 8; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                int callbacksThisFrame = callbackCount - previousCallbackCount;
                Assert(callbacksThisFrame <= 1, "持续低 FPS 时重复任务在单帧补发多次");
                previousCallbackCount = callbackCount;
            }

            stopwatch.Stop();
            Assert(stopwatch.Elapsed.TotalSeconds >= 0.5d, "低 FPS 验证没有形成足够长的真实低帧区间");
            Assert(callbackCount >= 4, "持续低 FPS 时重复任务没有保持逐帧推进");
        }
        finally
        {
            if (handle.IsValid)
                service.Cancel(handle);
            Engine.MaxFps = previousMaxFps;
        }
    }

    private async Task VerifyRuntimeOwnerAsync(ISchedulerService service)
    {
        var owner = new Node();
        AddChild(owner);
        bool callbackTriggered = false;
        ScheduleOptions options = new(owner: owner);
        service.Schedule(0.03d, () => callbackTriggered = true, options);
        Task delay = service.DelayAsync(0.03d, options);

        RemoveChild(owner);

        Assert(delay.IsCanceled, "Owner 退出没有取消运行时 DelayAsync");
        await service.DelayAsync(0.05d, ScheduleOptions.RealTime);
        Assert(!callbackTriggered, "Owner 退出后运行时回调仍被执行");
        owner.Free();
    }

    private async Task VerifyServiceExitAsync()
    {
        var service = new SchedulerService();
        AddChild(service);
        Task delay = service.DelayAsync(1d, ScheduleOptions.RealTime);

        RemoveChild(service);

        Assert(delay.IsCanceled, "SchedulerService 退出场景树没有取消等待");
        service.Free();
        await Task.CompletedTask;
    }

    private static async Task VerifyEventWaitRaceAsync(ISchedulerService service)
    {
        service.Schedule(0d, () => EventChannel.Emit(new SchedulerWaitEvent(7)));
        Task<SchedulerWaitEvent> eventFirst = service.WaitForEventAsync<SchedulerWaitEvent>(0d);
        Assert((await eventFirst).Value == 7, "事件先到时应返回事件载荷");

        Task<SchedulerWaitEvent> timeoutFirst = service.WaitForEventAsync<SchedulerWaitEvent>(0d);
        service.Schedule(0d, () => EventChannel.Emit(new SchedulerWaitEvent(8)));
        await AssertFailsAsync<TimeoutException>(timeoutFirst);

        Task<SchedulerWaitEvent> earlyEvent = service.WaitForEventAsync<SchedulerWaitEvent>(60d);
        EventChannel.Emit(new SchedulerWaitEvent(9));
        Assert((await earlyEvent).Value == 9, "提前到达的事件未完成等待");
        await service.DelayAsync(0d);
#if DEBUG
        Assert(EventChannel.GetListenerCount<SchedulerWaitEvent>() == 0, "等待结算后仍有事件监听");
        Assert(((SchedulerService)service).GetDebugSnapshot().ActiveCount == 0, "事件先到后超时任务仍在调度");
#endif
    }

    private async Task VerifyEventWaitCancellationAsync(ISchedulerService service)
    {
        await AssertFailsAsync<ArgumentOutOfRangeException>(service.WaitForEventAsync<SchedulerWaitEvent>(-1d));

        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();
        var preCanceledFailure = await AssertFailsAsync<OperationCanceledException>(
            service.WaitForEventAsync<SchedulerWaitEvent>(60d, cancellationToken: preCanceled.Token));
        Assert(preCanceledFailure.CancellationToken == preCanceled.Token, "预取消未保留调用方的 Token");

        using var backgroundCancellation = new CancellationTokenSource();
        Task<SchedulerWaitEvent> backgroundWait = service.WaitForEventAsync<SchedulerWaitEvent>(
            60d, cancellationToken: backgroundCancellation.Token);
        await Task.Run(backgroundCancellation.Cancel);
        var backgroundFailure = await AssertFailsAsync<OperationCanceledException>(backgroundWait);
        Assert(backgroundFailure.CancellationToken == backgroundCancellation.Token, "后台取消未保留调用方的 Token");

        var owner = new Node();
        AddChild(owner);
        Task<SchedulerWaitEvent> ownerWait = service.WaitForEventAsync<SchedulerWaitEvent>(
            60d, new ScheduleOptions(owner: owner));
        RemoveChild(owner);
        owner.Free();
        EventChannel.Emit(new SchedulerWaitEvent(10));
        await AssertFailsAsync<OperationCanceledException>(ownerWait);
#if DEBUG
        Assert(EventChannel.GetListenerCount<SchedulerWaitEvent>() == 0, "取消后仍有事件监听");
        Assert(((SchedulerService)service).GetDebugSnapshot().ActiveCount == 0, "取消后仍有超时任务");
#endif
    }

    private async Task VerifyEventWaitRuntimeStopAsync(ISchedulerService service)
    {
        var runtime = GetNode<GoDoRuntime>("/root/GoDoRuntime");
        Task<SchedulerWaitEvent> wait = service.WaitForEventAsync<SchedulerWaitEvent>(60d);
        await runtime.StopAsync();
        await AssertFailsAsync<OperationCanceledException>(wait);
    }

    private static async Task<TException> AssertFailsAsync<TException>(Task task) where TException : Exception
    {
        try
        {
            await task;
        }
        catch (TException exception)
        {
            return exception;
        }

        throw new InvalidOperationException($"预期等待以 {typeof(TException).Name} 结束");
    }

    private readonly record struct SchedulerWaitEvent(int Value) : IEventMessage;

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
