using System;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>
/// 在明确的代码作用域内持有一个由 <see cref="IUiService"/> 打开的 UI 实例。
/// </summary>
/// <typeparam name="TView">受管理 UI 的根节点类型。</typeparam>
/// <remarks>
/// 必须在 Godot 主线程释放 Scope。对于 GoDo 的配置界面，Scope 仅持有创建它的那次打开，即使同一节点已被复用。
/// 可安全重复释放。Scope 不提供终结器兜底，因为垃圾回收线程不能安全操作 Godot 对象。
/// </remarks>
public sealed class UiScope<TView> : IDisposable where TView : Control
{
    private IUiService? _service;
    private readonly ulong? _openingId;

    internal UiScope(IUiService service, TView view, ulong? openingId = null)
    {
        _service = service;
        View = view;
        _openingId = openingId;
    }

    /// <summary>
    /// 获取当前 Scope 持有的 UI 实例。
    /// </summary>
    /// <remarks>
    /// 释放后仍可读取该引用以进行身份比较，但 Godot 对象可能已经等待删除或失效；
    /// 再次使用前必须检查实例有效性。
    /// </remarks>
    public TView View { get; }

    /// <summary>获取当前 Scope 是否已经释放 UI 所有权。</summary>
    public bool IsDisposed => _service is null;

    /// <summary>
    /// 释放所有权，并请求最初打开实例的 UI 服务关闭该受管理界面。
    /// </summary>
    /// <remarks>
    /// 重复调用不会再次关闭。对于 GoDo 的配置界面，原打开已经关闭或节点已用于新一次打开时，释放只结束旧 Scope。
    /// UI 服务抛出的异常会原样向调用方传播，但 Scope 仍标记为已释放，避免对可能已部分完成的关闭重复执行清理。
    /// </remarks>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程调用。</exception>
    public void Dispose()
    {
        MainThreadGuard.VerifyAccess();
        IUiService? service = _service;
        if (service is null)
            return;

        _service = null;
        if (_openingId is { } openingId && service is UiService ui)
            ui.CloseConfiguredOpening(View, openingId);
        else
            service.TryClose(View);
    }
}
