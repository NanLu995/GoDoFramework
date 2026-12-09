using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

#nullable enable

namespace GoDo;

internal sealed class ErrorHubPipeline
{
    internal const int MaxPendingReports = 1024;
    internal const int MaxReportsPerFlush = 256;

    // ── 内部状态 ──────────────────────────────────────────────────────────────

    private readonly List<IErrorReporter> _reporters = new(2);
    private readonly object _gate = new();
    private readonly ConcurrentQueue<ErrorReport> _pendingReports = new();
    private volatile PipelineState _state;
    private int _pendingReportCount;
    private int _droppedReportCount;
#if DEBUG
    private bool _suppressGodotOutputForTesting;

    internal bool SuppressGodotOutputForTesting
    {
        get => _suppressGodotOutputForTesting;
        set => _suppressGodotOutputForTesting = value;
    }
#endif

    internal int PendingReportCount => Volatile.Read(ref _pendingReportCount);

    private enum PipelineState { BeforeRuntime, Running, Closed }

    // 错误处理链自身再次报错时必须走降级输出，不能递归进入 Reporter/OnError。
    [ThreadStatic]
    private static int _dispatchDepth;

    /// <summary>
    /// 每当有错误被上报时触发。
    /// 订阅者应避免在回调中再次调用 Report，防止递归。
    /// </summary>
    internal event Action<ErrorReport>? OnError;

    // ── 最低上报等级（可在运行时动态调整）────────────────────────────────────

    /// <summary>
    /// 低于此等级的错误将被静默丢弃。
    /// 默认值为 <see cref="ErrorLevel.Warning"/>。
    /// </summary>
    internal ErrorLevel MinLevel { get; set; } = ErrorLevel.Warning;

    // ── 上报器管理 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 注册一个自定义上报器。同一实例（按引用比较）不会被重复添加，
    /// 与上报器自身是否重写 <see cref="object.Equals(object)"/> 无关。
    /// </summary>
    /// <param name="reporter">实现 <see cref="IErrorReporter"/> 的上报器；为 <see langword="null"/> 时忽略。</param>
    internal void AddReporter(IErrorReporter reporter)
    {
        if (reporter == null) return;

        lock (_gate)
        {
            if (_state == PipelineState.Closed)
                throw new InvalidOperationException("ErrorHub 已关闭，请等待 GoDoRuntime 重新启动后注册 Reporter。");

            // 显式引用比较，避免自定义 Equals 导致"按配置相同"误判为重复
            for (int i = 0; i < _reporters.Count; i++)
            {
                if (ReferenceEquals(_reporters[i], reporter))
                    return;
            }
            _reporters.Add(reporter);
        }
    }

    /// <summary>
    /// 移除一个已注册的上报器（按引用比较）。
    /// </summary>
    /// <param name="reporter">注册时使用的同一个上报器实例；未注册或为 <see langword="null"/> 时忽略。</param>
    internal void RemoveReporter(IErrorReporter reporter)
    {
        if (reporter == null) return;

        lock (_gate)
        {
            for (int i = 0; i < _reporters.Count; i++)
            {
                if (ReferenceEquals(_reporters[i], reporter))
                {
                    _reporters.RemoveAt(i);
                    return;
                }
            }
        }
    }

    // ── 核心上报 API ──────────────────────────────────────────────────────────

    /// <summary>
    /// 上报一个带异常的错误（等级 <see cref="ErrorLevel.Error"/>）。
    /// </summary>
    /// <param name="exception">原始异常对象；为 <see langword="null"/> 时忽略本次上报。</param>
    /// <param name="module">来源模块名称，如 "EventChannel"；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选上下文描述，如方法名、节点路径。</param>
    internal void Report(
        Exception exception,
        string module,
        string? context = null)
    {
        if (exception == null) return;
        if (ErrorLevel.Error < MinLevel) return; // 提前过滤，避免无谓的 BuildReport 开销

        Submit(BuildReport(
            ErrorLevel.Error,
            module,
            exception.Message,
            context,
            exception));
    }

    /// <summary>
    /// 上报一条指定等级的消息（无关联异常）。
    /// </summary>
    /// <param name="level">错误等级。</param>
    /// <param name="message">人类可读的描述；为 <see langword="null"/> 时记录为空字符串。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选上下文。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> 不是已定义的 <see cref="ErrorLevel"/> 值。</exception>
    internal void Report(
        ErrorLevel level,
        string message,
        string module,
        string? context = null)
    {
        if (!Enum.IsDefined(level))
            throw new ArgumentOutOfRangeException(nameof(level), level, "未知错误等级。");
        if (level < MinLevel) return; // 提前过滤，避免无谓的 BuildReport 开销

        Submit(BuildReport(level, module, message, context, exception: null));
    }

    /// <summary>
    /// 上报一条带异常的 <see cref="ErrorLevel.Fatal"/> 消息。
    /// Fatal 仅表示最高严重等级，不会主动终止游戏；是否退出由调用方决定。
    /// </summary>
    /// <param name="exception">要保留的原始异常；为 <see langword="null"/> 时忽略本次上报。</param>
    /// <param name="module">来源模块名称；为 <see langword="null"/> 时记录为 "Unknown"。</param>
    /// <param name="context">可选的操作、资源或节点上下文。</param>
    internal void Fatal(Exception exception, string module, string? context = null)
    {
        if (exception == null) return;
        Submit(BuildReport(
            ErrorLevel.Fatal,
            module,
            exception.Message,
            context,
            exception));
    }

    // ── 内部实现 ──────────────────────────────────────────────────────────────

    internal void Initialize()
    {
        MainThreadGuard.VerifyAccess();
        lock (_gate)
            _state = PipelineState.Running;
    }

    /// <summary>在 Godot 主线程分发后台线程排队的报告。</summary>
    internal void FlushPending()
    {
        if (MainThreadGuard.IsInitialized)
            MainThreadGuard.VerifyAccess();

        int processedCount = 0;
        while (processedCount < MaxReportsPerFlush &&
               _pendingReports.TryDequeue(out ErrorReport report))
        {
            Interlocked.Decrement(ref _pendingReportCount);
            Dispatch(in report);
            processedCount++;
        }

        int droppedCount = Interlocked.Exchange(ref _droppedReportCount, 0);
        if (droppedCount > 0)
        {
            ErrorReport droppedReport = BuildReport(
                ErrorLevel.Warning,
                "ErrorHub",
                $"后台错误队列已满，丢弃 {droppedCount} 条报告。",
                context: $"MaxPendingReports={MaxPendingReports}",
                exception: null);
            Dispatch(in droppedReport);
        }
    }

    /// <summary>清理静态监听者和 Reporter，由 GoDoRuntime 退出时调用。</summary>
    internal void Shutdown()
    {
        if (MainThreadGuard.IsInitialized)
            MainThreadGuard.VerifyAccess();

        lock (_gate)
        {
            if (_state == PipelineState.Closed)
                return;

            _state = PipelineState.Closed;
        }

        // 关闭与入队共用同一把锁，排空时不会再有新的报告进入。
        do
        {
            FlushPending();
        }
        while (!_pendingReports.IsEmpty);
        OnError = null;

        IErrorReporter[] reporters;
        lock (_gate)
        {
            reporters = _reporters.ToArray();
            _reporters.Clear();
        }

        for (int i = 0; i < reporters.Length; i++)
        {
            if (reporters[i] is not IDisposable disposable)
                continue;

            try
            {
                disposable.Dispose();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"[GoDo.ErrorHub] Reporter [{reporters[i].GetType().Name}] Dispose 失败: {exception}");
            }
        }
    }

    private void Submit(in ErrorReport report)
    {
        PipelineState state = _state;
        if (state == PipelineState.Closed)
        {
            if (report.Level == ErrorLevel.Fatal)
                Console.Error.WriteLine($"[GoDo.ErrorHub] {FormatFallbackReport(in report)}");
            return;
        }

        if (MainThreadGuard.IsMainThread || (state == PipelineState.BeforeRuntime && !MainThreadGuard.IsInitialized))
        {
            Dispatch(in report);
            return;
        }

        bool queueFull = false;
        lock (_gate)
        {
            if (_state != PipelineState.Closed)
            {
                queueFull = PendingReportCount >= MaxPendingReports;
                if (queueFull)
                    Interlocked.Increment(ref _droppedReportCount);
                else
                {
                    Interlocked.Increment(ref _pendingReportCount);
                    _pendingReports.Enqueue(report);
                }
            }
        }

        // 进程终止阶段可能没有下一帧，Fatal 始终保留同步降级输出。
        if (report.Level == ErrorLevel.Fatal)
        {
            string prefix = queueFull ? "队列已满，Fatal 报告未入队: " : string.Empty;
            Console.Error.WriteLine($"[GoDo.ErrorHub] {prefix}{FormatFallbackReport(in report)}");
        }
    }

    private static ErrorReport BuildReport(
        ErrorLevel level,
        string module,
        string message,
        string? context,
        Exception? exception)
    {
        return new ErrorReport
        {
            Level     = level,
            Module    = module ?? "Unknown",
            Message   = message ?? string.Empty,
            Context   = context,
            Exception = exception,
            Timestamp = DateTime.UtcNow,
#if DEBUG
            // 有异常时直接用异常自带的栈；没有异常时，只在 Fatal 级别才
            // 额外捕获当前调用栈（Environment.StackTrace 开销不小，
            // 不应该让高频的 Warning 调用都承担这个成本）。
            StackTrace = exception?.StackTrace
                         ?? (level == ErrorLevel.Fatal ? System.Environment.StackTrace : null),
#else
            StackTrace = exception?.StackTrace,
#endif
        };
    }

    private void Dispatch(in ErrorReport report)
    {
        // 等级过滤
        if (report.Level < MinLevel) return;

        if (_dispatchDepth > 0)
        {
            FallbackLog("检测到递归错误上报，已跳过监听者与 Reporter", in report);
            return;
        }

        _dispatchDepth++;
        try
        {
            // 1. 内置诊断输出
            WriteDiagnostic(in report);

            // 2. 逐个触发监听者。多播委托直接 Invoke 时，一个监听者抛出异常
            // 会阻止后续监听者，因此这里必须逐个隔离。
            var onError = OnError;
            if (onError != null)
            {
                Delegate[] listeners = onError.GetInvocationList();
                for (int i = 0; i < listeners.Length; i++)
                {
                    try
                    {
                        ((Action<ErrorReport>)listeners[i]).Invoke(report);
                    }
                    catch (Exception ex)
                    {
                        FallbackLog($"OnError 监听者 [{listeners[i].Method.Name}] 内部异常: {ex.Message}", in report);
                    }
                }
            }

            // 3. 在锁内取快照，在锁外逐个调用 Reporter。
            IErrorReporter[] reportersSnapshot;
            lock (_gate)
            {
                if (_reporters.Count == 0)
                    return;

                reportersSnapshot = _reporters.ToArray();
            }

            for (int i = 0; i < reportersSnapshot.Length; i++)
            {
                try
                {
                    reportersSnapshot[i].Report(in report);
                }
                catch (Exception ex)
                {
                    FallbackLog($"Reporter [{reportersSnapshot[i].GetType().Name}] 内部异常: {ex.Message}", in report);
                }
            }
        }
        catch (Exception ex)
        {
            // ErrorHub 自身必须保证不把异常抛回业务流程。
            FallbackLog($"错误分发器内部异常: {ex.Message}", in report);
        }
        finally
        {
            _dispatchDepth--;
        }
    }

    private static void FallbackLog(string reason, in ErrorReport originalReport)
    {
        // 降级路径绝不再调用 ErrorHub，避免形成递归。
        string formattedReport = FormatFallbackReport(in originalReport);
        if (MainThreadGuard.IsInitialized && !MainThreadGuard.IsMainThread)
        {
            Console.Error.WriteLine($"[GoDo.ErrorHub] {reason}; 原始报告: {formattedReport}");
            return;
        }

        DiagnosticOutput.Write(DiagnosticOutputKind.FallbackError,
            $"[GoDo.ErrorHub] {reason}; 原始报告: {formattedReport}");
    }

    private void WriteDiagnostic(in ErrorReport report)
    {
#if DEBUG
        if (_suppressGodotOutputForTesting)
            return;
#endif

#if DEBUG
        const bool IncludeExceptionDetails = true;
#else
        const bool IncludeExceptionDetails = false;
#endif
        string formatted = FormatForConsole(in report, IncludeExceptionDetails);

        switch (report.Level)
        {
            case ErrorLevel.Warning:
                DiagnosticOutput.Write(DiagnosticOutputKind.Warning, formatted);
                break;

            case ErrorLevel.Error:
            case ErrorLevel.Fatal:
                DiagnosticOutput.Write(DiagnosticOutputKind.Error, formatted);
                break;
        }
    }

    internal static string FormatForConsole(
        in ErrorReport report,
        bool includeExceptionDetails)
    {
        // 注意：不用共享/池化的 StringBuilder——错误处理本身有可能在处理过程中
        // 再触发另一条错误上报（例如本类型转换失败），共享 buffer 会被嵌套调用污染。
        // 这里改为直接拼接，对短字符串而言比手动管理可复用 StringBuilder 更安全，
        // 且没有额外的状态需要维护。

        string head = string.IsNullOrEmpty(report.Context)
            ? $"[{report.Module}] [{LevelLabel(report.Level)}] {report.Message}"
            : $"[{report.Module}] [{LevelLabel(report.Level)}] ({report.Context}) {report.Message}";

        if (report.Exception != null)
        {
            string formatted = head +
                $"\n  Cause: {ExceptionDiagnostics.FormatCauseSummary(report.Exception)}";
            if (includeExceptionDetails)
                formatted += $"\n  ExceptionChain:\n{ExceptionDiagnostics.FormatDetails(report.Exception)}";
            return formatted;
        }

        if (includeExceptionDetails && !string.IsNullOrEmpty(report.StackTrace))
            return head + $"\n  StackTrace:\n{report.StackTrace}";

        return head;
    }

    private static string FormatFallbackReport(in ErrorReport report)
    {
        if (report.Exception == null)
            return report.ToString();

        return $"{report} | Cause={ExceptionDiagnostics.FormatCauseSummary(report.Exception)}";
    }

    // 等级标签预先大写好，避免每次调用 ToString().ToUpperInvariant() 的双重分配
    // （枚举 ToString 本身分配一次字符串，ToUpperInvariant 再分配一次）。
    private static string LevelLabel(ErrorLevel level) => level switch
    {
        ErrorLevel.Warning => "WARNING",
        ErrorLevel.Error   => "ERROR",
        ErrorLevel.Fatal   => "FATAL",
        _                  => "UNKNOWN",
    };
}
