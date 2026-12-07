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
            await RunAsync("初始化失败后可重新启动", () => VerifyFailureRecoveryAsync(runtimeScene));

            await ShutdownRuntimeAsync(_replacement);
            GD.Print($"[GoDoRuntimeLifecycleRegression] PASS ({_passed}/4)");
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

    private async Task VerifyShutdownAsync(GoDoRuntime original)
    {
        Task pendingDelay = Services.Get<ISchedulerService>().DelayAsync(60);
        var procedure = new ShutdownOrderProcedure(pendingDelay);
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

        _replacement = runtimeScene.Instantiate<GoDoRuntime>();
        GetTree().Root.AddChild(_replacement);
        await NextFrameAsync();
        await NextFrameAsync();

        Assert(GodotObject.IsInstanceValid(_replacement), "失败清理后无法创建新 GoDoRuntime");
        VerifyAllServices();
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

    private sealed class ShutdownOrderProcedure(Task pendingDelay) : IProcedure
    {
        public string Name => nameof(ShutdownOrderProcedure);
        public bool SchedulerStoppedBeforeProcedure { get; private set; }

        public Task EnterAsync(ProcedureContext context)
        {
            context.LifetimeToken.Register(RecordSchedulerState);
            return Task.CompletedTask;
        }

        public Task ExitAsync(ProcedureContext context) => Task.CompletedTask;

        private void RecordSchedulerState() =>
            SchedulerStoppedBeforeProcedure = pendingDelay.IsCanceled && !Services.TryGet<ISchedulerService>(out _);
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
