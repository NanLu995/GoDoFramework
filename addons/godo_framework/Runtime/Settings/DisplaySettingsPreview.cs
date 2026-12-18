using System;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>一次 Windows 主窗口设置试用。通过 <see cref="ISettingsService.BeginDisplayPreview"/> 获取，只能在 Godot 主线程操作。</summary>
/// <remarks>超时、所属节点退出场景树或所属 CanvasItem 隐藏时，服务会尝试恢复试用之前的实际窗口状态。试用结束后，此句柄不能再确认或取消。</remarks>
public sealed class DisplaySettingsPreview
{
    private SettingsService? _service;
    private readonly ulong _startedAt = Time.GetTicksUsec();
    private readonly double _timeoutSeconds;

    internal DisplaySettingsPreview(SettingsService service, double timeoutSeconds)
    {
        _service = service;
        _timeoutSeconds = timeoutSeconds;
    }

    /// <summary>距离超时的真实秒数，试用到期或结束后为 0。</summary>
    /// <remarks>返回 0 表示确认期限已过或句柄已结束。恢复窗口的操作由服务在主线程执行。</remarks>
    /// <exception cref="InvalidOperationException">当前不在 Godot 主线程。</exception>
    public double RemainingSeconds
    {
        get
        {
            MainThreadGuard.VerifyAccess();
            return _service is null ? 0 : Math.Max(0,
                _timeoutSeconds - (Time.GetTicksUsec() - _startedAt) / 1_000_000d);
        }
    }

    /// <summary>将试用的模式与窗口尺寸写入当前设置快照。需要另行调用 <see cref="ISettingsService.Save"/> 持久化。</summary>
    /// <returns>确认成功时为 true，试用已经结束或到期时为 false。到期但尚未回退时立即回退。</returns>
    /// <exception cref="InvalidOperationException">当前不在 Godot 主线程，或到期时窗口恢复失败。</exception>
    public bool Confirm()
    {
        MainThreadGuard.VerifyAccess();
        return _service?.EndDisplayPreview(confirm: true) == true;
    }

    /// <summary>结束试用并恢复试用前的实际窗口状态。设置快照和已保存数据不受影响。</summary>
    /// <returns>本次调用取消了活动试用时为 true，试用已结束时为 false。</returns>
    /// <exception cref="InvalidOperationException">当前不在 Godot 主线程，或未能恢复原窗口状态。</exception>
    public bool Cancel()
    {
        MainThreadGuard.VerifyAccess();
        return _service?.EndDisplayPreview(confirm: false) == true;
    }

    internal void Detach() => _service = null;
}
