using System;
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
            await RunAsync("未观察任务异常进入运行时诊断", VerifyUnobservedTaskReportAsync);
            await RunAsync("关闭清理全部全局状态", () => VerifyShutdownAsync(original));
            await RunAsync("关闭回调失败后仍能清理并重启", () => VerifyShutdownFailureAsync(runtimeScene));
            await RunAsync("初始化失败后可重新启动", () => VerifyFailureRecoveryAsync(runtimeScene));
            await RunAsync("部分服务注册后初始化失败仍能清理", () => VerifyPartialRegistrationFailureAsync(runtimeScene));

            await ShutdownRuntimeAsync(_replacement);
            GD.Print($"[GoDoRuntimeLifecycleRegression] PASS ({_passed}/6)");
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
        await NextFrameAsync();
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

    private async Task VerifyShutdownAsync(GoDoRuntime original, Exception? shutdownError = null)
    {
        Task pendingDelay = Services.Get<ISchedulerService>().DelayAsync(60);
        var procedure = new ShutdownOrderProcedure(pendingDelay, shutdownError);
        await Services.Get<IProcedureService>().ChangeAsync(procedure);
        Assert(!pendingDelay.IsCompleted, "关闭前 Scheduler 等待应仍在执行");

        original.QueueFree();
        await NextFrameAsync();
        await NextFrameAsync();

        Assert(procedure.SchedulerStoppedBeforeProcedure, "Procedure 生命周期取消前必须先关闭并注销 Scheduler");
        Assert(!GodotObject.IsInstanceValid(original), "GoDoRuntime 关闭后实例仍有效");
        Assert(!MainThreadGuard.IsInitialized, "GoDoRuntime 关闭后主线程记录未清理");
        Assert(!GetTree().Root.HasNode("GoDoRuntime"), "GoDoRuntime 关闭后仍留在根节点");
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
        await ShutdownRuntimeAsync(replacement);
    }

    private async Task VerifyFailureRecoveryAsync(PackedScene runtimeScene)
    {
        _broken = new GoDoRuntime { Name = "BrokenGoDoRuntime" };
        GetTree().Root.AddChild(_broken);
        await NextFrameAsync();
        await NextFrameAsync();

        Assert(
            !GodotObject.IsInstanceValid(_broken) || !_broken.IsInsideTree(),
            "配置错误的 GoDoRuntime 留下了半初始化实例");
        Assert(!MainThreadGuard.IsInitialized, "初始化失败后主线程记录未清理");

        await StartReplacementAsync(runtimeScene);
    }

    private async Task VerifyPartialRegistrationFailureAsync(PackedScene runtimeScene)
    {
        await ShutdownRuntimeAsync(_replacement);
        GoDoRuntime broken = runtimeScene.Instantiate<GoDoRuntime>();
        _broken = broken;
        broken.GetNode<SchedulerService>(broken.SchedulerServicePath).Ready += RegisterConflictingSaveService;
        bool reported = false;
        bool uiWasRegistered = false;

        void OnError(ErrorReport report)
        {
            if (report is { Module: "Runtime", Level: ErrorLevel.Fatal, Exception: InvalidOperationException error } &&
                error.Message.Contains($"已注册: {typeof(ISaveService).FullName}", StringComparison.Ordinal))
            {
                reported = true;
                uiWasRegistered = Services.TryGet<IUiService>(out _);
            }
        }

        ErrorHub.OnError += OnError;
        try
        {
            GetTree().Root.AddChild(broken);
            await NextFrameAsync();
            await NextFrameAsync();
            Assert(reported, "未报告 Save 服务的重复注册错误");
            Assert(uiWasRegistered, "失败应发生在 UI 服务已经注册之后");
            Assert(!GodotObject.IsInstanceValid(broken), "部分注册失败后 Runtime 仍有效");
            Assert(!GetTree().Root.HasNode("GoDoUI"), "部分注册失败后 UiRoot 未清理");
            Assert(!MainThreadGuard.IsInitialized, "部分注册失败后主线程记录未清理");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }

        await StartReplacementAsync(runtimeScene);
    }

    private static void RegisterConflictingSaveService() =>
        Services.Register<ISaveService>(new SaveService());

    private async Task<GoDoRuntime> StartReplacementAsync(PackedScene runtimeScene)
    {
        _replacement = runtimeScene.Instantiate<GoDoRuntime>();
        GetTree().Root.AddChild(_replacement);
        await NextFrameAsync();
        await NextFrameAsync();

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
}
