#if DEBUG
using System;
using Godot;

#nullable enable

namespace GoDo;

internal interface IDebugPanel
{
    string Path { get; }
    string GroupTitle { get; }
    string Title { get; }
    Control? Content { get; }
    void Refresh();
}

internal sealed class DebuggerPanel(
    string path,
    string groupTitle,
    string title,
    Action render,
    Control? content) : IDebugPanel
{
    public string Path { get; } = path;
    public string GroupTitle { get; } = groupTitle;
    public string Title { get; } = title;
    public Control? Content { get; } = content;
    public void Refresh() => render();
}

internal static partial class DebuggerPanelCatalog
{
    internal static void RegisterOptionalPanels(DebuggerOverlay overlay, Action<IDebugPanel> register) =>
        RegisterIntegrations(overlay, register);

    static partial void RegisterIntegrations(DebuggerOverlay overlay, Action<IDebugPanel> register);
}
#endif
