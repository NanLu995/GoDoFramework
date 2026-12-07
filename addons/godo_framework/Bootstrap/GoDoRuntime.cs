using System;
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
    private bool _subscribed;
    private bool _isShuttingDown;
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

    /// <inheritdoc />
    public override void _EnterTree()
    {
        if (IsInstanceValid(_instance) && _instance != this)
        {
            ErrorHub.Warn(
                "检测到重复的框架运行时入口，已释放后创建的实例",
                "Runtime",
                context: GetPath().ToString());
            QueueFree();
            return;
        }

        _instance = this;
        MainThreadGuard.Initialize();
        DiagnosticOutput.SetSink(WriteGodotDiagnostic);
        ResourceHub.Initialize();
        _fileLogWriter = new RollingFileLogWriter(
            ProjectSettings.GlobalizePath("user://logs"));
        ErrorHub.AddReporter(_fileLogWriter);
        LogHub.Initialize(_fileLogWriter);
        _localizationService = new LocalizationService();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        if (_instance != this || _subscribed)
            return;

        try
        {
            InitializeServices();
        }
        catch (Exception exception)
        {
            try
            {
                ErrorHub.Fatal(
                    exception,
                    module: "Runtime",
                    context: "GoDoRuntime 初始化失败，已清理半初始化状态");
            }
            finally
            {
                SetProcess(false);
                try
                {
                    ShutdownFramework();
                }
                finally
                {
                    QueueFree();
                }
            }
        }
    }

    private void InitializeServices()
    {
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
        CallDeferred(MethodName.ReparentUiRoot);

        foreach (RuntimeModule module in Modules)
            module.Register(this);

#if DEBUG
        PackedScene debuggerScene = ResourceHub.Load<PackedScene>(DebuggerSceneKey);
        _debuggerOverlay = debuggerScene.Instantiate<DebuggerOverlay>();
        AddChild(_debuggerOverlay);
#endif

        LogHub.Debug("GoDo 运行时初始化完成", "Runtime");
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
        ShutdownFramework();
    }

    private void ShutdownFramework()
    {
        if (_instance != this || _isShuttingDown)
            return;

        _isShuttingDown = true;
        try
        {
            if (_subscribed)
            {
                AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
                _subscribed = false;
            }

            foreach (RuntimeModule module in ShutdownModules)
                RunShutdownStep(() => module.Stop(this), module.Order.ToString());

            RunShutdownStep(Services.Clear, nameof(Services));
            if (IsInstanceValid(_uiRoot))
                RunShutdownStep(_uiRoot.QueueFree, nameof(UiRoot));
            RunShutdownStep(ResourceHub.Shutdown, nameof(ResourceHub));
            RunShutdownStep(LogHub.Shutdown, nameof(LogHub));
            RunShutdownStep(ErrorHub.Shutdown, nameof(ErrorHub));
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
        }
    }

    private static void RunShutdownStep(Action action, string step)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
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
        if (_instance != this || !IsInsideTree() || !IsInstanceValid(_uiRoot))
            return;

        Window root = GetTree().Root;
        if (_uiRoot.GetParent() != root)
            _uiRoot.Reparent(root);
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
