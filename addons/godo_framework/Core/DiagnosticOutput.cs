using System;
using System.Threading;

#nullable enable

namespace GoDo;

internal enum DiagnosticOutputKind
{
    Information,
    Warning,
    Error,
    FallbackError,
}

internal static class DiagnosticOutput
{
    private static Action<DiagnosticOutputKind, string>? _sink;

    internal static void SetSink(Action<DiagnosticOutputKind, string>? sink) =>
        Volatile.Write(ref _sink, sink);

    internal static void Write(DiagnosticOutputKind kind, string message)
    {
        try
        {
            Action<DiagnosticOutputKind, string>? sink = Volatile.Read(ref _sink);
            if (sink is not null)
            {
                sink(kind, message);
                return;
            }
        }
        catch
        {
            // 诊断适配器故障时仍保留原始输出。
        }

        try
        {
            (kind == DiagnosticOutputKind.Information ? Console.Out : Console.Error).WriteLine(message);
        }
        catch
        {
            // 诊断输出失败不得掩盖原始错误。
        }
    }
}
