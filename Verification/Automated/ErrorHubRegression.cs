using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>ErrorHub 的无交互回归验证入口。</summary>
public sealed partial class ErrorHubRegression : Node
{
    private int _passed;

    /// <inheritdoc />
    public override void _Ready()
    {
        ErrorLevel originalMinLevel = ErrorHub.MinLevel;
        try
        {
            Run("最低等级过滤", VerifyMinimumLevel);
            Run("结构化异常报告", VerifyStructuredExceptionReport);
            Run("嵌套与聚合异常诊断", VerifyExceptionDiagnostics);
            Run("Reporter 引用去重与移除", VerifyReporterLifecycle);
            Run("OnError 监听者异常隔离", VerifyListenerIsolation);
            Run("Reporter 异常隔离", VerifyReporterIsolation);
            Run("递归上报降级", VerifyRecursiveReportingFallback);
            Run("Fatal 只上报不退出", VerifyFatalDoesNotQuit);
            Run("关闭期间拒绝新的后台报告并释放 Reporter", VerifyShutdownAdmission);
#if DEBUG
            Run("后台队列满汇总", VerifyBackgroundQueueOverflow);
            GD.Print($"[ErrorHubRegression] PASS ({_passed}/10)");
#else
            GD.Print($"[ErrorHubRegression] PASS ({_passed}/9)");
#endif
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[ErrorHubRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
        finally
        {
            ErrorHub.MinLevel = originalMinLevel;
        }
    }

    private void Run(string name, Action verification)
    {
        verification();
        _passed++;
        GD.Print($"[ErrorHubRegression] PASS: {name}");
    }

    private static void VerifyMinimumLevel()
    {
        int calls = 0;
        void OnError(ErrorReport _) => calls++;

        ErrorHub.OnError += OnError;
        try
        {
            ErrorHub.MinLevel = ErrorLevel.Error;
            ErrorHub.Warn("filtered", "ErrorHubRegression");
            AssertEqual(0, calls, "低于 MinLevel 的报告仍被分发");

            ErrorHub.Report(ErrorLevel.Error, "accepted", "ErrorHubRegression");
            AssertEqual(1, calls, "达到 MinLevel 的报告没有分发");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
            ErrorHub.MinLevel = ErrorLevel.Warning;
        }
    }

    private static void VerifyStructuredExceptionReport()
    {
        ErrorReport? captured = null;
        var expected = new InvalidOperationException("expected exception");
        void OnError(ErrorReport report) => captured = report;

        ErrorHub.OnError += OnError;
        try
        {
            ErrorHub.MinLevel = ErrorLevel.Warning;
            DateTime before = DateTime.UtcNow;
            ErrorHub.Report(expected, "Regression", context: "Structured");

            if (captured is not ErrorReport report)
                throw new InvalidOperationException("异常报告没有触发 OnError");
            AssertEqual(ErrorLevel.Error, report.Level, "异常报告等级错误");
            AssertEqual("Regression", report.Module, "异常报告模块错误");
            AssertEqual("Structured", report.Context, "异常报告上下文错误");
            AssertEqual(expected.Message, report.Message, "异常报告消息错误");
            Assert(ReferenceEquals(expected, report.Exception), "异常报告没有保留原始异常");
            Assert(report.Timestamp >= before && report.Timestamp <= DateTime.UtcNow, "异常报告 UTC 时间错误");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }
    }

    private static void VerifyReporterLifecycle()
    {
        var reporter = new CountingReporter();
        try
        {
            ErrorHub.AddReporter(reporter);
            ErrorHub.AddReporter(reporter);
            ErrorHub.Warn("deduplicated", "ErrorHubRegression");
            AssertEqual(1, reporter.Count, "同一 Reporter 实例被重复调用");

            ErrorHub.RemoveReporter(reporter);
            ErrorHub.Warn("removed", "ErrorHubRegression");
            AssertEqual(1, reporter.Count, "移除后的 Reporter 仍被调用");
        }
        finally
        {
            ErrorHub.RemoveReporter(reporter);
        }
    }

    private static void VerifyExceptionDiagnostics()
    {
        var nested = new InvalidOperationException(
            "流程进入失败",
            new ApplicationException(
                "数据表加载失败",
                new System.IO.FileNotFoundException("manifest missing")));
        var report = new ErrorReport
        {
            Level = ErrorLevel.Error,
            Module = "ErrorHubRegression",
            Message = nested.Message,
            Context = "Boot",
            Exception = nested,
            Timestamp = DateTime.UtcNow,
            StackTrace = nested.StackTrace,
        };

        string releaseOutput = ErrorHub.FormatForConsole(in report, includeExceptionDetails: false);
        Assert(releaseOutput.Contains("ApplicationException: 数据表加载失败", StringComparison.Ordinal),
            "Release 控制台没有显示直接原因");
        Assert(releaseOutput.Contains("FileNotFoundException: manifest missing", StringComparison.Ordinal),
            "Release 控制台没有显示根因");
        Assert(!releaseOutput.Contains("ExceptionChain:", StringComparison.Ordinal),
            "Release 控制台泄露了完整异常链");

        string debugOutput = ErrorHub.FormatForConsole(in report, includeExceptionDetails: true);
        Assert(debugOutput.Contains("ExceptionChain:", StringComparison.Ordinal) &&
            debugOutput.Contains("InvalidOperationException", StringComparison.Ordinal) &&
            debugOutput.Contains("FileNotFoundException", StringComparison.Ordinal),
            "Debug 控制台没有显示完整异常链");

        var aggregate = new AggregateException(
            "parallel failures",
            new InvalidOperationException("first cause"),
            new ArgumentException("second cause"));
        string aggregateSummary = ExceptionDiagnostics.FormatCauseSummary(aggregate);
        Assert(aggregateSummary.Contains("InvalidOperationException: first cause", StringComparison.Ordinal) &&
            aggregateSummary.Contains("ArgumentException: second cause", StringComparison.Ordinal),
            "聚合异常摘要遗漏了并行原因");
    }

    private static void VerifyListenerIsolation()
    {
        int laterCalls = 0;
        void Throwing(ErrorReport _) => throw new InvalidOperationException("expected listener failure");
        void Later(ErrorReport _) => laterCalls++;

        ErrorHub.OnError += Throwing;
        ErrorHub.OnError += Later;
        try
        {
            ErrorHub.Warn("listener isolation", "ErrorHubRegression");
            AssertEqual(1, laterCalls, "OnError 监听者异常阻断了后续监听者");
        }
        finally
        {
            ErrorHub.OnError -= Throwing;
            ErrorHub.OnError -= Later;
        }
    }

    private static void VerifyReporterIsolation()
    {
        var throwing = new ThrowingReporter();
        var later = new CountingReporter();
        ErrorHub.AddReporter(throwing);
        ErrorHub.AddReporter(later);
        try
        {
            ErrorHub.Warn("reporter isolation", "ErrorHubRegression");
            AssertEqual(1, later.Count, "Reporter 异常阻断了后续 Reporter");
        }
        finally
        {
            ErrorHub.RemoveReporter(throwing);
            ErrorHub.RemoveReporter(later);
        }
    }

    private static void VerifyFatalDoesNotQuit()
    {
        var levels = new List<ErrorLevel>();
        void OnError(ErrorReport report) => levels.Add(report.Level);

        ErrorHub.OnError += OnError;
        try
        {
            ErrorHub.Fatal("expected fatal", "ErrorHubRegression");
            AssertEqual(1, levels.Count, "Fatal 没有同步分发");
            AssertEqual(ErrorLevel.Fatal, levels[0], "Fatal 报告等级错误");
        }
        finally
        {
            ErrorHub.OnError -= OnError;
        }
    }

    private static void VerifyRecursiveReportingFallback()
    {
        int calls = 0;
        void Recursive(ErrorReport _)
        {
            calls++;
            ErrorHub.Warn("nested report", "ErrorHubRegression");
        }

        ErrorHub.OnError += Recursive;
        try
        {
            ErrorHub.Warn("outer report", "ErrorHubRegression");
            AssertEqual(1, calls, "递归上报再次进入了监听链");
        }
        finally
        {
            ErrorHub.OnError -= Recursive;
        }
    }

    private static void VerifyShutdownAdmission()
    {
        const string module = "ErrorHubShutdownRegression";
        var pipeline = new ErrorHubPipeline();
        pipeline.Initialize();
        var reporter = new CountingReporter();
        pipeline.AddReporter(reporter);
        int observed = 0;
        bool producerFinished = false;
        pipeline.OnError += report =>
        {
            observed++;
            if (report.Message != "accepted-first")
                return;

            var producer = new Thread(() =>
            {
                for (int i = 0; i < ErrorHubPipeline.MaxPendingReports; i++)
                    pipeline.Report(ErrorLevel.Warning, "late-warning", module);
                pipeline.Report(ErrorLevel.Fatal, "late-fatal", module);
            }) { IsBackground = true };
            producer.Start();
            producerFinished = producer.Join(TimeSpan.FromSeconds(5));
        };

        var initial = new Thread(() =>
        {
            pipeline.Report(ErrorLevel.Warning, "accepted-first", module);
            pipeline.Report(ErrorLevel.Warning, "accepted-second", module);
        }) { IsBackground = true };
        initial.Start();
        Assert(initial.Join(TimeSpan.FromSeconds(5)), "后台生产者未及时提交预置报告");
        AssertEqual(2, pipeline.PendingReportCount, "预置报告未进入队列");

        using var output = new StringWriter();
        TextWriter original = Console.Error;
        try
        {
            Console.SetError(output);
            pipeline.Shutdown();
            pipeline.Shutdown();
            pipeline.Report(ErrorLevel.Fatal, "stopped-fatal", module);
        }
        finally
        {
            Console.SetError(original);
        }

        Assert(producerFinished, "关闭期间后台生产者被阻塞");
        AssertEqual(2, observed, "关闭期间新报告进入了监听链");
        AssertEqual(2, reporter.Count, "关闭时未恰好分发两条已接收报告");
        AssertEqual(1, reporter.DisposeCount, "重复关闭导致 Reporter 多次释放");
        AssertEqual(0, pipeline.PendingReportCount, "关闭后仍有排队报告");
        Assert(output.ToString().Contains("late-fatal", StringComparison.Ordinal), "关闭期间丢失 Fatal 降级输出");
        Assert(output.ToString().Contains("stopped-fatal", StringComparison.Ordinal), "关闭后丢失 Fatal 降级输出");

        var nextReporter = new CountingReporter();
        bool rejectedReporter = false;
        try { pipeline.AddReporter(nextReporter); }
        catch (InvalidOperationException) { rejectedReporter = true; }
        Assert(rejectedReporter, "关闭后仍能添加 Reporter");

        pipeline.Initialize();
        pipeline.AddReporter(nextReporter);
        pipeline.Report(ErrorLevel.Warning, "restarted", module);
        pipeline.Shutdown();
        AssertEqual(2, observed, "重新启动后仍保留上一次的监听者");
        AssertEqual(1, nextReporter.Count, "重新启动后未分发新报告或混入了旧报告");
        AssertEqual(1, nextReporter.DisposeCount, "重新启动后 Reporter 没有正常释放");
    }

#if DEBUG
    private static void VerifyBackgroundQueueOverflow()
    {
        ErrorReport? overflowSummary = null;
        void OnError(ErrorReport report)
        {
            if (string.Equals(report.Module, "ErrorHub", StringComparison.Ordinal) &&
                report.Message.Contains("后台错误队列已满", StringComparison.Ordinal))
            {
                overflowSummary = report;
            }
        }

        ErrorHub.OnError += OnError;
        ErrorHub.SuppressGodotOutputForTesting = true;
        try
        {
            int submittedCount = ErrorHub.MaxPendingReports + 3;
            var thread = new Thread(() =>
            {
                for (int i = 0; i < submittedCount; i++)
                    ErrorHub.Warn($"background={i}", "ErrorHubQueueRegression");
            });
            thread.Start();
            Assert(thread.Join(TimeSpan.FromSeconds(2)), "后台队列写入线程未及时结束");

            ErrorHub.FlushPending();
            if (overflowSummary is not ErrorReport summary)
                throw new InvalidOperationException("队列满后没有生成主线程汇总报告");
            Assert(
                summary.Message.Contains("丢弃 3 条", StringComparison.Ordinal),
                "队列满汇总的丢弃数量不准确");

            while (ErrorHub.PendingReportCount > 0)
                ErrorHub.FlushPending();
        }
        finally
        {
            ErrorHub.SuppressGodotOutputForTesting = false;
            ErrorHub.OnError -= OnError;
        }
    }
#endif

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"{message}；期望 {expected}，实际 {actual}");
        }
    }

    private sealed class CountingReporter : IErrorReporter, IDisposable
    {
        public int Count { get; private set; }
        public int DisposeCount { get; private set; }
        public void Report(in ErrorReport report) => Count++;
        public void Dispose() => DisposeCount++;
    }

    private sealed class ThrowingReporter : IErrorReporter
    {
        public void Report(in ErrorReport report) =>
            throw new InvalidOperationException("expected reporter failure");
    }
}
