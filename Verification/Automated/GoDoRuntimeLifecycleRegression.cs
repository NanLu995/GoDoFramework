using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>GoDoRuntime 初始化、失败清理与重新启动的无交互回归入口。</summary>
public sealed partial class GoDoRuntimeLifecycleRegression : Node
{
    private int _passed;
    private GoDoRuntime? _replacement;
    private GoDoRuntime? _broken;

    /// <inheritdoc />
    public override async void _Ready()
    {
        try
        {
            PackedScene runtimeScene = GD.Load<PackedScene>(
                "res://addons/godo_framework/Bootstrap/GoDoRuntime.tscn");
            GoDoRuntime original = GetNode<GoDoRuntime>("/root/GoDoRuntime");

            await RunAsync("正常启动注册全部服务", () => VerifyInitialRuntimeAsync(original));
            await RunAsync("主线程投递、取消与异常", () => VerifyMainThreadDispatchAsync(original));
            await RunAsync("未观察任务异常进入运行时诊断", VerifyUnobservedTaskReportAsync);
            await RunAsync("关闭清理全部全局状态", () => VerifyShutdownAsync(original));
            await RunAsync("关闭回调失败后仍能清理并重启", () => VerifyShutdownFailureAsync(runtimeScene));
            await RunAsync("初始化失败后可重新启动", () => VerifyFailureRecoveryAsync(runtimeScene));
            await RunAsync("装配前拒绝冲突且不发布长期服务", async () =>
            {
                await VerifyRegistrationConflictAsync<ISaveService>(runtimeScene, new SaveService());
                await VerifyRegistrationConflictAsync<ISaveMigrationService>(runtimeScene, new SaveService().Migration);
            });
            await RunAsync("部分服务注册后初始化失败仍能清理", () => VerifyPartialRegistrationFailureAsync(runtimeScene));
            await RunAsync("共享就绪与单独取消等待", () => VerifyReadinessAsync(runtimeScene));
            await RunAsync("就绪前关闭会取消等待", () => VerifyStopBeforeReadyAsync(runtimeScene));
            await RunAsync("入树阶段失败保留异常并回滚", () => VerifyEarlyStartupFailureAsync(runtimeScene));
            await RunAsync("节点直接退树仍会清理", () => VerifyExitTreeFallbackAsync(runtimeScene));

            await ShutdownRuntimeAsync(_replacement);
            GD.Print($"[GoDoRuntimeLifecycleRegression] PASS ({_passed}/12)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            await ShutdownRuntimeAsync(_replacement);
            await ShutdownRuntimeAsync(_broken);
            GD.PushError($"[GoDoRuntimeLifecycleRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }

    private async Task RunAsync(string name, Func<Task> verification)
    {
        await verification();
        _passed++;
        GD.Print($"[GoDoRuntimeLifecycleRegression] PASS: {name}");
    }

    private async Task VerifyInitialRuntimeAsync(GoDoRuntime runtime)
    {
        await runtime.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5));
        VerifyAllServices();
        Assert(MainThreadGuard.IsInitialized, "正常启动后未记录 Godot 主线程");
        Assert(GetTree().Root.HasNode("GoDoUI"), "UiRoot 未移动到 SceneTree 根节点");
        Assert(runtime.ProcessPriority < ProcessPriority, "GoDoRuntime 必须先于默认优先级的业务节点处理帧");
    }

    private static Task VerifyUnobservedTaskReportAsync()
    {
        var error = new AggregateException(new InvalidOperationException("回归任务失败"));
        var args = new UnobservedTaskExceptionEventArgs(error);
        ErrorReport? received = null;
        void OnError(ErrorReport report)
        {
            if (ReferenceEquals(report.Exception, error))
                received = report;
        }

        ErrorHub.OnError += OnError;
        try
        {
            GoDoRuntime.OnUnobservedTaskException(null, args);
            Assert(received is { Level: ErrorLevel.Error, Module: "Runtime", Context: "UnobservedTaskException" },
                "任务异常没有进入 Runtime 诊断。");
            Assert(!args.Observed, "处理器改变了 .NET 对未观察任务异常的默认行为。");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }

        return Task.CompletedTask;
    }

    private async Task VerifyMainThreadDispatchAsync(GoDoRuntime runtime)
    {
        int mainThread = System.Environment.CurrentManagedThreadId;
        int calls = 0;
        Assert(runtime.InvokeOnMainThreadAsync(() => calls++).IsCompletedSuccessfully && calls == 1,
            "主线程投递未同步完成");

        using var cancelled = new CancellationTokenSource();
        Task pending = PostFromWorker(runtime, () => calls++, cancelled.Token);
        Assert(!pending.IsCompleted, "后台投递在主线程处理前已经完成");
        cancelled.Cancel();
        await AssertThrowsAsync<OperationCanceledException>(pending, "排队期间取消未到达调用方");
        await AssertThrowsAsync<OperationCanceledException>(
            runtime.InvokeOnMainThreadAsync(() => calls++, cancelled.Token), "已取消的主线程调用未跳过");

        using var running = new CancellationTokenSource();
        Task? active = null;
        active = PostFromWorker(runtime, () =>
        {
            Assert(System.Environment.CurrentManagedThreadId == mainThread, "后台投递没有在 Godot 主线程执行");
            Task.Run(running.Cancel).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Assert(!active!.IsCompleted, "动作执行时的取消提前完成了调用");
            calls++;
        }, running.Token);
        await active.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(calls == 2, "取消的回调仍执行，或有效回调未执行一次");

        var original = new InvalidOperationException("测试投递回调故障");
        Exception error = await AssertThrowsAsync<InvalidOperationException>(
            PostFromWorker(runtime, () => throw original).WaitAsync(TimeSpan.FromSeconds(5)),
            "回调异常未传播");
        Assert(ReferenceEquals(error, original), "投递回调的原异常被替换");
        Task callbackCancelled = PostFromWorker(runtime, static () => throw new OperationCanceledException());
        await AssertThrowsAsync<OperationCanceledException>(
            callbackCancelled.WaitAsync(TimeSpan.FromSeconds(5)), "回调抛出的取消异常未传播");
        Assert(callbackCancelled.IsFaulted, "回调异常被误判为队列取消");

        await MeasureDispatchAsync(runtime);
    }

    private static async Task MeasureDispatchAsync(GoDoRuntime runtime)
    {
        Action noop = static () => { };
        for (int index = 0; index < 256; index++)
            _ = runtime.InvokeOnMainThreadAsync(noop);

        const int inlineCount = 4_096;
        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int index = 0; index < inlineCount; index++)
            _ = runtime.InvokeOnMainThreadAsync(noop);
        double inlineNs = Stopwatch.GetElapsedTime(start).TotalNanoseconds / inlineCount;
        long inlineBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        Assert(inlineBytes == 0, "主线程同步投递产生托管分配");

        var batch = new Task[64];
        (double queueNs, long queueBytes) = Task.Run(() =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long queuedAt = Stopwatch.GetTimestamp();
            for (int index = 0; index < batch.Length; index++)
                batch[index] = runtime.InvokeOnMainThreadAsync(noop);
            double elapsedNs = Stopwatch.GetElapsedTime(queuedAt).TotalNanoseconds / batch.Length;
            return (elapsedNs, GC.GetAllocatedBytesForCurrentThread() - before);
        }).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        await Task.WhenAll(batch).WaitAsync(TimeSpan.FromSeconds(5));
        GD.Print($"[GoDoRuntimeLifecycleRegression] Dispatch: inline {inlineNs:F1} ns/op {inlineBytes} B, " +
            $"worker enqueue {queueNs:F1} ns/op {(double)queueBytes / batch.Length:F1} B/op (64)");
    }

    private static Task PostFromWorker(GoDoRuntime runtime, Action action, CancellationToken token = default) =>
        Task.Factory.StartNew(() => runtime.InvokeOnMainThreadAsync(action, token),
                CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default)
            .WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();

    private async Task VerifyShutdownAsync(GoDoRuntime original, Exception? shutdownError = null)
    {
        Task pendingDelay = Services.Get<ISchedulerService>().DelayAsync(60);
        var procedure = new ShutdownOrderProcedure(pendingDelay, shutdownError);
        await Services.Get<IProcedureService>().ChangeAsync(procedure);
        Assert(!pendingDelay.IsCompleted, "关闭前 Scheduler 等待应仍在执行");

        bool ranDuringClose = false;
        Task pendingDispatch = PostFromWorker(original, () => ranDuringClose = true);
        Task first = original.StopAsync();
        Task second = original.StopAsync();
        Assert(ReferenceEquals(first, second), "重复关闭未共享同一任务");
        Assert(!first.IsCompleted, "UI 根退树前主动关闭已完成");
        Assert(pendingDispatch.IsCanceled, "关闭请求返回前未结清排队任务");
        await AssertThrowsAsync<OperationCanceledException>(
            pendingDispatch.WaitAsync(TimeSpan.FromSeconds(5)), "主动关闭未取消排队动作");
        await AssertThrowsAsync<InvalidOperationException>(
            original.InvokeOnMainThreadAsync(() => ranDuringClose = true), "关闭后仍接受新动作");
        Task joined = first.WaitAsync(TimeSpan.FromSeconds(5));
        if (shutdownError is null)
            await joined;
        else
        {
            AggregateException failure = await AssertThrowsAsync<AggregateException>(joined, "未向主动关闭调用方返回失败");
            Assert(ReferenceEquals(shutdownError, failure.GetBaseException()), "主动关闭丢失原始清理异常");
        }
        Assert(!ranDuringClose, "已关闭实例执行了排队动作");
        Assert(ReferenceEquals(first, original.StopAsync()), "收尾后未保留同一关闭结果");

        Assert(procedure.SchedulerStoppedBeforeProcedure, "Procedure 生命周期取消前必须先关闭并注销 Scheduler");
        Assert(original.IsInsideTree() && !original.IsProcessing(), "主动关闭应停止处理并让宿主负责退树");
        Assert(!MainThreadGuard.IsInitialized, "GoDoRuntime 关闭后主线程记录未清理");
        Assert(!GetTree().Root.HasNode("GoDoUI"), "GoDoRuntime 关闭后 UiRoot 未清理");
        AssertThrows<InvalidOperationException>(
            () => Services.Get<IProcedureService>(),
            "GoDoRuntime 关闭后 Services 仍可访问");
    }

    private async Task VerifyShutdownFailureAsync(PackedScene runtimeScene)
    {
        GoDoRuntime runtime = await StartReplacementAsync(runtimeScene);
        ISaveMigrationService originalMigration = Services.Get<ISaveMigrationService>();
        var shutdownError = new InvalidOperationException("Procedure 取消回归注入异常");
        int reports = 0;

        void OnError(ErrorReport report)
        {
            if (report is { Module: "Runtime", Context: "Shutdown/Procedure", Exception: AggregateException aggregate } &&
                aggregate.InnerExceptions.Count == 1 && ReferenceEquals(aggregate.InnerException, shutdownError))
            {
                reports++;
            }
        }

        ErrorHub.OnError += OnError;
        try
        {
            await VerifyShutdownAsync(runtime, shutdownError);
            Assert(reports == 1, $"关闭异常应报告一次，实际 {reports} 次");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }

        GoDoRuntime replacement = await StartReplacementAsync(runtimeScene);
        ISaveMigrationService replacementMigration = Services.Get<ISaveMigrationService>();
        Assert(!ReferenceEquals(originalMigration, replacementMigration), "重新启动后复用了存档迁移服务");
        AssertThrows<InvalidOperationException>(
            () => originalMigration.GetMigrationBackup(SaveSlot.Create("runtime-regression")),
            "重新启动后旧存档迁移服务仍可访问");
        await ShutdownRuntimeAsync(runtime);
        await ShutdownRuntimeAsync(replacement);
    }

    private async Task VerifyFailureRecoveryAsync(PackedScene runtimeScene)
    {
        _broken = new GoDoRuntime { Name = "BrokenGoDoRuntime" };
        GetTree().Root.AddChild(_broken);
        await AssertThrowsAsync<InvalidOperationException>(
            _broken.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5)), "配置错误仍报告框架就绪");
        Assert(!_broken.IsProcessing(), "配置错误的 GoDoRuntime 未停止处理");
        Assert(!MainThreadGuard.IsInitialized, "初始化失败后主线程记录未清理");

        await ShutdownRuntimeAsync(_broken);
        await StartReplacementAsync(runtimeScene);
    }

    private async Task VerifyRegistrationConflictAsync<TService>(PackedScene runtimeScene, TService conflict)
        where TService : class
    {
        await ShutdownRuntimeAsync(_replacement);
        GoDoRuntime broken = runtimeScene.Instantiate<GoDoRuntime>();
        _broken = broken;

        void RegisterConflict() => Services.Register(conflict);
        SchedulerService scheduler = broken.GetNode<SchedulerService>(broken.SchedulerServicePath);
        scheduler.Ready += RegisterConflict;
        ErrorReport? received = null;
        bool registryWasUntouched = false;

        void OnError(ErrorReport report)
        {
            if (report is { Module: "Runtime", Level: ErrorLevel.Fatal, Context: "Startup/_Ready" })
            {
                received = report;
                registryWasUntouched = !Services.TryGet<ISchedulerService>(out _) &&
                    !Services.TryGet<IUiService>(out _) &&
                    Services.TryGet<TService>(out var registered) && ReferenceEquals(registered, conflict);
            }
        }

        ErrorHub.OnError += OnError;
        try
        {
            GetTree().Root.AddChild(broken);
            var failure = await AssertThrowsAsync<InvalidOperationException>(
                broken.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5)), "接口冲突仍报告框架就绪");
            Assert(failure.Message.Contains($"已注册: {typeof(TService).FullName}", StringComparison.Ordinal),
                "预检失败未指出冲突接口");
            Assert(ReferenceEquals(received?.Exception, failure), "启动诊断丢失注册冲突异常");
            Assert(registryWasUntouched, "报告冲突前已发布框架服务或覆盖原实例");
            Assert(!MainThreadGuard.IsInitialized, "冲突回滚未清理主线程记录");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
            if (GodotObject.IsInstanceValid(scheduler))
                scheduler.Ready -= RegisterConflict;
        }

        await ShutdownRuntimeAsync(broken);
        await StartReplacementAsync(runtimeScene);
    }

    private async Task VerifyPartialRegistrationFailureAsync(PackedScene runtimeScene)
    {
        await ShutdownRuntimeAsync(_replacement);
        GoDoRuntime broken = runtimeScene.Instantiate<GoDoRuntime>();
        _broken = broken;
        UiRoot uiRoot = broken.GetNode<UiRoot>(broken.UiRootPath);
        GetTree().Root.AddChild(broken);
        VerifyAllServices();
        uiRoot.Free();

        var failure = await AssertThrowsAsync<InvalidOperationException>(
            broken.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5)), "UI 挂载失败仍报告框架就绪");
        Assert(failure.Message.Contains("无法挂载 UI 显示根", StringComparison.Ordinal), "未报告 UI 根挂载失败");
        Assert(!broken.IsProcessing(), "服务已注册后的启动失败未停止 Runtime 处理");
        Assert(!GetTree().Root.HasNode("GoDoUI"), "服务已注册后的启动失败未清理 UI 根");
        Assert(!MainThreadGuard.IsInitialized, "服务已注册后的启动失败未清理主线程记录");

        await ShutdownRuntimeAsync(broken);
        await StartReplacementAsync(runtimeScene);
    }

    private async Task VerifyReadinessAsync(PackedScene runtimeScene)
    {
        await ShutdownRuntimeAsync(_replacement);
        _replacement = runtimeScene.Instantiate<GoDoRuntime>();
        GetTree().Root.AddChild(_replacement);

        Task ready = _replacement.WaitUntilReadyAsync();
        Assert(!ready.IsCompleted && !GetTree().Root.HasNode("GoDoUI"), "UI 根挂载前框架已经就绪");
        await AssertThrowsAsync<InvalidOperationException>(
            _replacement.InvokeOnMainThreadAsync(static () => { }), "就绪前仍接收调度");
        Assert(ReferenceEquals(ready, _replacement.WaitUntilReadyAsync()), "多次等待未共享就绪结果");
        using var cancellation = new CancellationTokenSource();
        Task cancelled = _replacement.WaitUntilReadyAsync(cancellation.Token);
        cancellation.Cancel();
        await AssertThrowsAsync<OperationCanceledException>(cancelled, "单独等待未取消");
        Assert(!ready.IsCanceled, "取消一个等待者影响了框架启动");
        await ready.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(GetTree().Root.HasNode("GoDoUI"), "就绪后找不到 UI 根");
        VerifyAllServices();
        await ShutdownRuntimeAsync(_replacement);
    }

    private async Task VerifyStopBeforeReadyAsync(PackedScene runtimeScene)
    {
        _replacement = runtimeScene.Instantiate<GoDoRuntime>();
        GetTree().Root.AddChild(_replacement);
        Task ready = _replacement.WaitUntilReadyAsync();
        Assert(!ready.IsCompleted, "测试未在 Runtime 就绪前请求关闭");
        await _replacement.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await AssertThrowsAsync<OperationCanceledException>(ready.WaitAsync(TimeSpan.FromSeconds(5)), "关闭后未取消就绪任务");
        Assert(!GetTree().Root.HasNode("GoDoUI"), "关闭后仍执行了已排队的 UI 根挂载");
        Assert(!MainThreadGuard.IsInitialized, "就绪前关闭未清理主线程记录");
        await ShutdownRuntimeAsync(_replacement);
    }

    private async Task VerifyEarlyStartupFailureAsync(PackedScene runtimeScene)
    {
        _broken = runtimeScene.Instantiate<GoDoRuntime>();
        var error = new InvalidOperationException("启动回归注入日志初始化异常");
        _broken.CreateFileLogWriter = () => throw error;
        ErrorReport? received = null;
        void OnError(ErrorReport report)
        {
            if (ReferenceEquals(report.Exception, error))
                received = report;
        }

        ErrorHub.OnError += OnError;
        try
        {
            GetTree().Root.AddChild(_broken);
            var failure = await AssertThrowsAsync<InvalidOperationException>(
                _broken.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5)), "早期启动失败仍报告框架就绪");
            Assert(ReferenceEquals(failure, error), "早期启动回滚丢失原始异常");
            Assert(received is { Level: ErrorLevel.Fatal, Context: "Startup/_EnterTree" }, "未记录早期失败阶段");
            Assert(!MainThreadGuard.IsInitialized && !_broken.IsProcessing(), "早期启动失败后 Runtime 仍在运行");
            Assert(_broken.GetChildCount() == 0 && !GetTree().Root.HasNode("GoDoUI"), "早期启动失败后框架节点仍挂载");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }

        await ShutdownRuntimeAsync(_broken);
    }

    private async Task VerifyExitTreeFallbackAsync(PackedScene runtimeScene)
    {
        GoDoRuntime runtime = await StartReplacementAsync(runtimeScene);
        bool ranAfterExit = false;
        Task pending = PostFromWorker(runtime, () => ranAfterExit = true);
        GetTree().Root.RemoveChild(runtime);
        runtime.QueueFree();
        await AssertThrowsAsync<OperationCanceledException>(
            pending.WaitAsync(TimeSpan.FromSeconds(5)), "直接退树未取消排队动作");
        await NextFrameAsync();
        await NextFrameAsync();
        Assert(!ranAfterExit, "旧运行时退树后仍执行了动作");
        Assert(!MainThreadGuard.IsInitialized, "直接退树未清理主线程记录");
        Assert(!GetTree().Root.HasNode("GoDoUI"), "直接退树未清理 UI 根");
        AssertThrows<InvalidOperationException>(
            () => Services.Get<IProcedureService>(), "直接退树后 Services 仍可访问");

        runtime = await StartReplacementAsync(runtimeScene);
        Task stop = runtime.StopAsync();
        GetTree().Root.RemoveChild(runtime);
        Assert(!stop.IsCompleted, "退树接管主动关闭时提前报告 UI 清理完成");
        await stop.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(!GetTree().Root.HasNode("GoDoUI"), "退树接管后共享关闭早于 UI 退树");
        runtime.QueueFree();
    }

    private async Task<GoDoRuntime> StartReplacementAsync(PackedScene runtimeScene)
    {
        _replacement = runtimeScene.Instantiate<GoDoRuntime>();
        GetTree().Root.AddChild(_replacement);
        await _replacement.WaitUntilReadyAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert(GodotObject.IsInstanceValid(_replacement), "失败清理后无法创建新 GoDoRuntime");
        VerifyAllServices();
        return _replacement;
    }

    private static void VerifyAllServices()
    {
        _ = Services.Get<ISchedulerService>();
        _ = Services.Get<ISceneService>();
        _ = Services.Get<ICameraService>();
        _ = Services.Get<IInputService>();
        _ = Services.Get<IInputActionRouter>();
        _ = Services.Get<IAudioService>();
        _ = Services.Get<ILocalizationService>();
        _ = Services.Get<IDataTableService>();
        _ = Services.Get<IUiService>();
        _ = Services.Get<ISaveService>();
        _ = Services.Get<ISaveMigrationService>();
        _ = Services.Get<ISettingsService>();
        _ = Services.Get<IProcedureService>();
    }

    private async Task ShutdownRuntimeAsync(GoDoRuntime? runtime)
    {
        if (!GodotObject.IsInstanceValid(runtime) || !runtime.IsInsideTree())
            return;

        runtime.QueueFree();
        await NextFrameAsync();
        await NextFrameAsync();
    }

    private async Task NextFrameAsync() =>
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private sealed class ShutdownOrderProcedure(Task pendingDelay, Exception? shutdownError) : IProcedure
    {
        public string Name => nameof(ShutdownOrderProcedure);
        public bool SchedulerStoppedBeforeProcedure { get; private set; }

        public Task EnterAsync(ProcedureContext context)
        {
            context.LifetimeToken.Register(RecordSchedulerState);
            return Task.CompletedTask;
        }

        public Task ExitAsync(ProcedureContext context) => Task.CompletedTask;

        private void RecordSchedulerState()
        {
            SchedulerStoppedBeforeProcedure = pendingDelay.IsCanceled && !Services.TryGet<ISchedulerService>(out _);
            if (shutdownError is not null)
                throw shutdownError;
        }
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

    private static async Task<TException> AssertThrowsAsync<TException>(Task task, string message)
        where TException : Exception
    {
        try
        {
            await task;
        }
        catch (TException exception)
        {
            return exception;
        }

        throw new InvalidOperationException(message);
    }
}
