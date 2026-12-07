using System;
using System.Collections.Generic;
using System.IO;
using GoDo;

namespace GoDoFramework.Verification;

internal static class DiagnosticsRegression
{
    internal static void Run()
    {
        MainThreadGuard.Initialize();
        try
        {
            VerifyFailedSinkPreservesReport();
            VerifyEventOrderingAndUnsubscription();
            VerifyIndependentInstances();
        }
        finally
        {
            LogHub.Shutdown();
            MainThreadGuard.Reset();
        }
    }

    private static void VerifyFailedSinkPreservesReport()
    {
        using var capture = new StringWriter();
        TextWriter previous = Console.Error;
        int reports = 0;
        void CountReport(ErrorReport report)
        {
            if (report.Message == "probe warning")
                reports++;
        }

        try
        {
            Console.SetError(capture);
            DiagnosticOutput.SetSink(static (_, _) => throw new InvalidOperationException("sink failure"));
            ErrorHub.OnError += CountReport;
            ErrorHub.Warn("probe warning", nameof(DiagnosticsRegression));
        }
        finally
        {
            ErrorHub.OnError -= CountReport;
            DiagnosticOutput.SetSink(null);
            Console.SetError(previous);
        }

        if (reports != 1 || !capture.ToString().Contains("probe warning", StringComparison.Ordinal))
            throw new InvalidOperationException("输出适配失败后应降级输出，并继续通知监听者一次。");
    }

    private static void VerifyEventOrderingAndUnsubscription()
    {
        var calls = new List<int>();
        void OnEvent(ProbeEvent message) => calls.Add(2);
        void Once(ProbeEvent message) => calls.Add(1);

        EventChannel.On<ProbeEvent>(OnEvent, priority: 1);
        EventChannel.Once<ProbeEvent>(Once);
        EventChannel.Emit<ProbeEvent>();
        EventChannel.Off<ProbeEvent>(OnEvent);
        EventChannel.Emit<ProbeEvent>();

        if (calls.Count != 2 || calls[0] != 1 || calls[1] != 2)
            throw new InvalidOperationException("纯 .NET 派发未保留优先级或监听解除语义。");
    }

    private static void VerifyIndependentInstances()
    {
        var firstErrors = new ErrorHubPipeline();
        var secondErrors = new ErrorHubPipeline { MinLevel = ErrorLevel.Fatal };
        int reports = 0;
        firstErrors.OnError += _ => reports++;
        secondErrors.OnError += _ => reports += 10;
        firstErrors.Report(ErrorLevel.Warning, "isolated", nameof(DiagnosticsRegression));
        secondErrors.Report(ErrorLevel.Warning, "filtered", nameof(DiagnosticsRegression));

        var firstEvents = new EventChannel.Registry();
        var secondEvents = new EventChannel.Registry();
        int calls = 0;
        firstEvents.On<ProbeEvent>(_ => calls++);
        secondEvents.Emit(new ProbeEvent());
        firstEvents.Emit(new ProbeEvent());

        if (reports != 1 || calls != 1)
            throw new InvalidOperationException("诊断和事件实例不能共享监听或过滤状态。");
    }

    private readonly struct ProbeEvent : IEventMessage;
}
