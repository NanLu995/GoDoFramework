using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>
/// GoDo 框架的全局运行时入口。
/// <para>
/// 本节点由 <c>GoDoRuntime.tscn</c> 作为 Autoload 创建，在整个游戏进程中常驻，
/// 负责安装进程级异常监听，并在退出时对称清理。
/// 单个清理步骤失败时报告异常，并继续尝试执行其余步骤。
/// </para>
/// <para>
/// 这里只管理框架生命周期，不承载具体游戏流程。后续框架服务应从这里统一初始化，
/// 不要分散到业务场景或测试场景中。
/// </para>
/// </summary>
public sealed partial class GoDoRuntime : Node
{
#if DEBUG
    private static readonly ResourceKey DebuggerSceneKey =
        ResourceKey.Create("res://addons/godo_framework/Debugger/DebuggerOverlay.tscn");
#endif

    private static GoDoRuntime? _instance;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource? _stop;
    private Exception? _earlyStartupError;
    private Exception? _startupFailure;
    private int _mainThreadId;
    private bool _subscribed;
    private bool _isShuttingDown;
    private bool _isCompletingStop;
    private SchedulerService? _schedulerService;
    private SceneService? _sceneService;
    private CameraService? _cameraService;
    private InputService? _inputService;
    private InputActionRouter? _inputActionRouter;
    private AudioService? _audioService;
    private UiService? _uiService;
    private UiRoot? _uiRoot;
    private SaveService? _saveService;
    private LocalizationService? _localizationService;
    private DataTableService? _dataTableService;
    private SettingsService? _settingsService;
    private ProcedureService? _procedureService;
    private RollingFileLogWriter? _fileLogWriter;
#if DEBUG
    private DebuggerOverlay? _debuggerOverlay;
#endif

    /// <summary>SceneService 子节点路径。</summary>
    [Export]
    public NodePath SceneServicePath { get; set; } = null!;

    /// <summary>SchedulerService 子节点路径。</summary>
    [Export]
    public NodePath SchedulerServicePath { get; set; } = null!;

    /// <summary>AudioService 子节点路径。</summary>
    [Export]
    public NodePath AudioServicePath { get; set; } = null!;

    /// <summary>DataTableService 子节点路径。</summary>
    [Export]
    public NodePath DataTableServicePath { get; set; } = null!;

    /// <summary>UiService 子节点路径。</summary>
    [Export]
    public NodePath UiServicePath { get; set; } = null!;

    /// <summary>启动阶段随运行时实例化、随后移动到 /root 的 UI 显示根路径。</summary>
    [Export]
    public NodePath UiRootPath { get; set; } = null!;

    internal Func<RollingFileLogWriter>? CreateFileLogWriter { get; set; }

    /// <summary>等待长期服务注册完成且 GoDoUI 已挂到场景树根节点。</summary>
    /// <param name="cancellationToken">只取消本次等待，其他等待者和框架启动继续执行。</param>
    /// <returns>启动成功时完成。启动失败时在回滚后传递原始异常，未就绪即关闭时取消。</returns>
    /// <remarks>启动结果在同一实例内保持有效。实例停止后再次等待，仍会得到原先的启动结果。宿主应单独管理退出期间对服务的访问。</remarks>
    public Task WaitUntilReadyAsync(CancellationToken cancellationToken = default) =>
        _ready.Task.WaitAsync(cancellationToken);

    /// <summary>在 Godot 主线程请求关闭框架。业务收尾应先完成，再等待此方法后退出场景树。</summary>
    /// <returns>本实例共享的关闭任务，在清理及框架 UI 根退树后完成。若清理步骤失败，任务在尝试其余步骤后以 <see cref="AggregateException"/> 失败。</returns>
    /// <exception cref="InvalidOperationException">在运行时入树前或从 Godot 主线程以外请求关闭。</exception>
    /// <remarks>主动停止后，Autoload 由宿主随场景树释放。业务保存等需要使用框架服务的操作应在请求停止前完成。</remarks>
    public Task StopAsync()
    {
        if (_mainThreadId != System.Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("只能在 GoDoRuntime 入树后从 Godot 主线程请求关闭。");

        if (_stop is not null)
            return _stop.Task;
        if (_instance != this)
            return Task.CompletedTask;

        _stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StopMainThreadInvocations();
        SetProcess(false);
        Callable.From(() => CompleteStop(releaseNodes: true)).CallDeferred();
        return _stop.Task;
    }

    /// <inheritdoc />
    public override void _EnterTree()
    {
        _mainThreadId = System.Environment.CurrentManagedThreadId;
        if (_ready.Task.IsCompleted)
        {
            SetProcess(false);
            return;
        }

        if (IsInstanceValid(_instance) && _instance != this)
        {
            ErrorHub.Warn(
                "检测到重复的框架运行时入口，已释放后创建的实例",
                "Runtime",
                context: GetPath().ToString());
            _ready.TrySetCanceled();
            QueueFree();
            return;
        }

        _instance = this;
        try
        {
            MainThreadGuard.Initialize();
            DiagnosticOutput.SetSink(WriteGodotDiagnostic);
            ErrorHub.Initialize();
            ResourceHub.Initialize();
            _fileLogWriter = CreateFileLogWriter?.Invoke() ?? new RollingFileLogWriter(
                ProjectSettings.GlobalizePath("user://logs"));
            ErrorHub.AddReporter(_fileLogWriter);
            LogHub.Initialize(_fileLogWriter);
            _localizationService = new LocalizationService();
        }
        catch (Exception exception)
        {
            // Children enter after this callback and may still require the main-thread guard during their own setup.
            _earlyStartupError = exception;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        if (_instance != this || _subscribed)
            return;

        if (_earlyStartupError is { } earlyError)
        {
            _earlyStartupError = null;
            FailStartup(earlyError, nameof(_EnterTree));
            return;
        }
        if (_stop is not null)
            return;

        try
        {
            InitializeServices();
            CallDeferred(MethodName.ReparentUiRoot);
        }
        catch (Exception exception)
        {
            FailStartup(exception, nameof(_Ready));
        }
    }

    private void FailStartup(Exception exception, string stage)
    {
        _startupFailure = exception;
        SetProcess(false);
        try
        {
            ErrorHub.Fatal(exception, module: "Runtime", context: $"Startup/{stage}");
        }
        finally
        {
            Callable.From(() => ShutdownFramework(releaseNodes: true)).CallDeferred();
        }
    }

    private void InitializeServices()
    {
        VerifyServiceRegistrations();

        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        _subscribed = true;

        if (_localizationService == null)
            throw new InvalidOperationException("GoDoRuntime 未能初始化 LocalizationService。");

        _schedulerService = GetNodeOrNull<SchedulerService>(SchedulerServicePath);
        if (!IsInstanceValid(_schedulerService))
            throw new InvalidOperationException("GoDoRuntime 未配置 SchedulerService 子节点。");

        _sceneService = GetNodeOrNull<SceneService>(SceneServicePath);
        if (!IsInstanceValid(_sceneService))
            throw new InvalidOperationException("GoDoRuntime 未配置 SceneService 子节点。");

        _audioService = GetNodeOrNull<AudioService>(AudioServicePath);
        if (!IsInstanceValid(_audioService) || !_audioService.IsInitialized)
            throw new InvalidOperationException("GoDoRuntime 未配置或未能初始化 AudioService 子节点。");

        _dataTableService = GetNodeOrNull<DataTableService>(DataTableServicePath);
        if (!IsInstanceValid(_dataTableService))
            throw new InvalidOperationException("GoDoRuntime 未配置 DataTableService 子节点。");

        _uiService = GetNodeOrNull<UiService>(UiServicePath);
        if (!IsInstanceValid(_uiService))
            throw new InvalidOperationException("GoDoRuntime 未配置 UiService 子节点。");

        _uiRoot = GetNodeOrNull<UiRoot>(UiRootPath);
        if (!IsInstanceValid(_uiRoot) || !_uiRoot.IsInitialized)
            throw new InvalidOperationException("GoDoRuntime 未配置或未能初始化 UiRoot 子节点。");

        _uiService.Initialize(_uiRoot);

        foreach (RuntimeModule module in Modules)
            module.Register(this);

#if DEBUG
        PackedScene debuggerScene = ResourceHub.Load<PackedScene>(DebuggerSceneKey);
        _debuggerOverlay = debuggerScene.Instantiate<DebuggerOverlay>();
        AddChild(_debuggerOverlay);
#endif
    }

    /// <inheritdoc />
    /// <param name="delta">Godot 传入的当前 Process 帧间隔秒数；本实现不读取该值。</param>
    public override void _Process(double delta)
    {
        foreach (Action<GoDoRuntime> update in FrameUpdates)
            update(this);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_stop is null)
            ShutdownFramework(releaseNodes: false);
        else
            CompleteStop(releaseNodes: false);
    }

    private void CompleteStop(bool releaseNodes)
    {
        if (_stop is not { } completion || _isShuttingDown || _isCompletingStop)
            return;

        _isCompletingStop = true;
        UiRoot? uiRoot = _uiRoot;
        var failures = new List<Exception>();
        ShutdownFramework(releaseNodes, failures);

        if (IsInstanceValid(uiRoot) && uiRoot.IsInsideTree() && uiRoot.IsQueuedForDeletion())
            uiRoot.TreeExited += Finish;
        else
            Finish();

        void Finish()
        {
            if (failures.Count == 0)
                completion.TrySetResult();
            else
                completion.TrySetException(new AggregateException("GoDoRuntime 关闭失败。", failures));
        }
    }

    private void ShutdownFramework(bool releaseNodes, List<Exception>? failures = null)
    {
        if (_instance != this || _isShuttingDown)
            return;

        _isShuttingDown = true;
        StopMainThreadInvocations();
        try
        {
            if (_subscribed)
            {
                AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
                _subscribed = false;
            }

            foreach (RuntimeModule module in ShutdownModules)
                RunShutdownStep(() => module.Stop(this), module.Order.ToString(), failures);

            RunShutdownStep(Services.Clear, nameof(Services), failures);
            if (releaseNodes)
                ReleaseRuntimeNodes(failures);
            else if (IsInstanceValid(_uiRoot))
                RunShutdownStep(_uiRoot.QueueFree, nameof(UiRoot), failures);
            RunShutdownStep(ResourceHub.Shutdown, nameof(ResourceHub), failures);
            RunShutdownStep(LogHub.Shutdown, nameof(LogHub), failures);
            RunShutdownStep(ErrorHub.Shutdown, nameof(ErrorHub), failures);
            if (_fileLogWriter is not null)
                RunShutdownStep(_fileLogWriter.Dispose, nameof(RollingFileLogWriter), failures);
        }
        finally
        {
            DiagnosticOutput.SetSink(null);
            _fileLogWriter = null;
            _instance = null;
            _uiRoot = null;
#if DEBUG
            _debuggerOverlay = null;
#endif
            MainThreadGuard.Reset();
            _isShuttingDown = false;
            if (_startupFailure is { } startupFailure)
            {
                _ready.TrySetException(startupFailure);
                // The diagnostic already reported this failure, even if no caller waits on readiness.
                _ = _ready.Task.Exception;
                _startupFailure = null;
            }
            else
                _ready.TrySetCanceled();
        }
    }

    private void ReleaseRuntimeNodes(List<Exception>? failures)
    {
        foreach (Node child in GetChildren())
        {
            if (child is SchedulerService or SceneService or AudioService or DataTableService or UiService or UiRoot
#if DEBUG
                or DebuggerOverlay
#endif
                )
                RunShutdownStep(() => DetachAndQueueFree(child), child.GetType().Name, failures);
        }

        if (IsInstanceValid(_uiRoot) && _uiRoot.IsInsideTree())
            RunShutdownStep(() => DetachAndQueueFree(_uiRoot), nameof(UiRoot), failures);
    }

    private static void DetachAndQueueFree(Node node)
    {
        node.QueueFree();
        node.GetParent()?.RemoveChild(node);
    }

    private static void RunShutdownStep(Action action, string step, List<Exception>? failures)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            failures?.Add(exception);
            string context = $"Shutdown/{step}";
            try
            {
                ErrorHub.Report(exception, "Runtime", context);
            }
            catch (Exception reportError)
            {
                DiagnosticOutput.Write(DiagnosticOutputKind.FallbackError,
                    $"[Runtime] {context}: {exception.GetType().Name}，诊断失败：{reportError.GetType().Name}");
            }
        }
    }

    private void ReparentUiRoot()
    {
        if (_instance != this || _stop is not null || _startupFailure is not null)
            return;

        try
        {
            if (!IsInsideTree() || !IsInstanceValid(_uiRoot))
                throw new InvalidOperationException("GoDoRuntime 无法挂载 UI 显示根。");

            Window root = GetTree().Root;
            if (_uiRoot.GetParent() != root)
                _uiRoot.Reparent(root);
            if (_uiRoot.GetParent() != root)
                throw new InvalidOperationException("GoDoRuntime 未能将 UI 显示根挂到场景树根节点。");

            LogHub.Debug("GoDo 运行时初始化完成", "Runtime");
            if (_stop is null)
                _ready.TrySetResult();
        }
        catch (Exception exception)
        {
            FailStartup(exception, nameof(ReparentUiRoot));
        }
    }

    private static void WriteGodotDiagnostic(DiagnosticOutputKind kind, string message)
    {
        switch (kind)
        {
            case DiagnosticOutputKind.Information:
                GD.Print(message);
                break;
            case DiagnosticOutputKind.Warning:
                GD.PushWarning(message);
                break;
            case DiagnosticOutputKind.Error:
                GD.PushError(message);
                break;
            case DiagnosticOutputKind.FallbackError:
                GD.PrintErr(message);
                break;
        }
    }

    internal static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args) =>
        ErrorHub.Report(args.Exception, "Runtime", context: "UnobservedTaskException");

    private static void OnDomainUnhandledException(
        object sender,
        UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            ErrorHub.Fatal(
                exception,
                module: "Runtime",
                context: e.IsTerminating ? "UnhandledException; IsTerminating=true" : "UnhandledException");
            return;
        }

        ErrorHub.Fatal(
            $"未知未处理异常对象: {e.ExceptionObject}",
            module: "Runtime",
            context: e.IsTerminating ? "UnhandledException; IsTerminating=true" : "UnhandledException");
    }
}
