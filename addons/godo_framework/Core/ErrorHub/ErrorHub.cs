using System;

#nullable enable

namespace GoDo;

/// <summary>
/// GoDo 框架级统一错误中心。
/// <para>
/// 框架内所有模块通过此类上报错误，不直接调用 <c>GD.PrintErr</c>。
/// 外部可通过 <see cref="AddReporter"/> 挂载自定义上报逻辑（Sentry、自建服务器等）。
/// </para>
/// <para>
/// GoDoRuntime 初始化后，主线程报告同步分发，后台线程报告先进入有界队列并在后续主线程帧分发。
/// 初始化前不会执行线程切换，调用方不得从后台线程上报。
/// </para>
/// <para>关闭时排空已入队报告。关闭后直到下次启动，新的 Fatal 会写到标准错误流，其他报告会丢弃。</para>
/// <example>
/// <code>
/// // 框架模块内部使用
/// ErrorHub.Report(ex, "EventChannel", context: "Dispatch");
/// ErrorHub.Warn("重复注册 handler", "EventChannel");
///
/// // 业务层挂载自定义上报器
/// GoDo.ErrorHub.AddReporter(new MyServerReporter("https://errors.mygame.com"));
///
/// // 监听所有错误事件
/// GoDo.ErrorHub.OnError += report => GD.Print(report);
/// </code>
/// </example>
/// </summary>
public static class ErrorHub
{
    private static readonly ErrorHubPipeline Default = new();

    internal const int MaxPendingReports = ErrorHubPipeline.MaxPendingReports;
    internal const int MaxReportsPerFlush = ErrorHubPipeline.MaxReportsPerFlush;
    internal static int PendingReportCount => Default.PendingReportCount;

#if DEBUG
    internal static bool SuppressGodotOutputForTesting
    {
        get => Default.SuppressGodotOutputForTesting;
        set => Default.SuppressGodotOutputForTesting = value;
    }
#endif

    /// <summary>
    /// 每当有错误被上报时触发。
    /// 订阅者应避免在回调中再次调用 Report，防止递归。
    /// </summary>
    public static event Action<ErrorReport>? OnError
    {
        add => Default.OnError += value;
        remove => Default.OnError -= value;
    }

    /// <summary>
    /// 低于此等级的错误将被静默丢弃。
    /// 默认值为 <see cref="ErrorLevel.Warning"/>。
    /// </summary>
    public static ErrorLevel MinLevel
    {
        get => Default.MinLevel;
        set => Default.MinLevel = value;
    }

    /// <summary>
    /// 注册一个自定义上报器。同一实例（按引用比较）不会被重复添加，
    /// 与上报器自身是否重写 <see cref="object.Equals(object)"/> 无关。
    /// </summary>
    /// <param name="reporter">实现 <see cref="IErrorReporter"/> 的上报器；为 <see langword="null"/> 时忽略。</param>
    /// <exception cref="InvalidOperationException">ErrorHub 已进入关闭流程，且下一个 Runtime 尚未启动。</exception>
    public static void AddReporter(IErrorReporter reporter) => Default.AddReporter(reporter);

    /// <summary>
    /// 移除一个已注册的上报器（按引用比较）。
    /// </summary>
    /// <param name="reporter">注册时使用的同一个上报器实例；未注册或为 <see langword="null"/> 时忽略。</param>
    public static void RemoveReporter(IErrorReporter reporter) => Default.RemoveReporter(reporter);

    /// <summary>
    /// 上报一个带异常的错误（等级 <see cref="ErrorLevel.Error"/>）。
    /// </summary>
    /// <param name="exception">原始异常对象；为 <see langword="null"/> 时忽略本次上报。</param>
    /// <param name="module">来源模块名称，如 "EventChannel"；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选上下文描述，如方法名、节点路径。</param>
    public static void Report(Exception exception, string module, string? context = null) =>
        Default.Report(exception, module, context);

    /// <summary>
    /// 上报一条指定等级的消息（无关联异常）。
    /// </summary>
    /// <param name="level">错误等级。</param>
    /// <param name="message">人类可读的描述；为 <see langword="null"/> 时记录为空字符串。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选上下文。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> 不是已定义的 <see cref="ErrorLevel"/> 值。</exception>
    public static void Report(ErrorLevel level, string message, string module, string? context = null) =>
        Default.Report(level, message, module, context);

    /// <summary>
    /// 上报一条 <see cref="ErrorLevel.Warning"/> 级别消息的便捷方法。
    /// </summary>
    /// <param name="message">人类可读的描述；为 <see langword="null"/> 时记录为空字符串。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选的操作、资源或节点上下文。</param>
    public static void Warn(string message, string module, string? context = null) =>
        Default.Report(ErrorLevel.Warning, message, module, context);

    /// <summary>
    /// 上报一条 <see cref="ErrorLevel.Fatal"/> 级别消息。此方法只记录严重性，不会主动终止游戏。
    /// </summary>
    /// <param name="message">人类可读的描述；为 <see langword="null"/> 时记录为空字符串。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选的操作、资源或节点上下文。</param>
    public static void Fatal(string message, string module, string? context = null) =>
        Default.Report(ErrorLevel.Fatal, message, module, context);

    /// <summary>
    /// 上报一条带异常的 <see cref="ErrorLevel.Fatal"/> 消息。
    /// Fatal 仅表示最高严重等级，不会主动终止游戏；是否退出由调用方决定。
    /// </summary>
    /// <param name="exception">要保留的原始异常；为 <see langword="null"/> 时忽略本次上报。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选的操作、资源或节点上下文。</param>
    public static void Fatal(Exception exception, string module, string? context = null) =>
        Default.Fatal(exception, module, context);

    internal static void Initialize() => Default.Initialize();

    internal static void FlushPending() => Default.FlushPending();

    internal static void Shutdown() => Default.Shutdown();

    internal static string FormatForConsole(in ErrorReport report, bool includeExceptionDetails) =>
        ErrorHubPipeline.FormatForConsole(in report, includeExceptionDetails);
}
