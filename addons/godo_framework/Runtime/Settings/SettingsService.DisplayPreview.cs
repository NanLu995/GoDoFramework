using System;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class SettingsService
{
    private readonly SchedulerService? _scheduler;
    private ActiveDisplayPreview? _displayPreview;
    private bool _changingDisplay;

    /// <inheritdoc/>
    public DisplaySettingsPreview? BeginDisplayPreview(Node owner, SettingsWindowMode mode, Vector2I resolution,
        double timeoutSeconds = 15)
    {
        VerifyAvailable();
        ArgumentNullException.ThrowIfNull(owner);
        ValidateWindowMode(mode);
        ValidateResolution(resolution);
        if (!double.IsFinite(timeoutSeconds) || timeoutSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), "显示试用时间必须为有限正数。");
        if (_scheduler is null || Platform != SettingsPlatform.WindowsDesktop ||
            !Supports(SettingsCapability.WindowMode | SettingsCapability.Resolution))
        {
            return null;
        }

        VerifyDisplayPreviewInactive();
        VerifyPreviewOwner(owner);
        DisplayWindowState original = _platformAdapter.CaptureDisplay();
        _changingDisplay = true;
        try
        {
            _platformAdapter.ApplyDisplayPreview(mode, resolution);
            VerifyAvailable();
            VerifyPreviewOwner(owner);
            var handle = new DisplaySettingsPreview(this, timeoutSeconds);
            ScheduleHandle timeout = _scheduler.Schedule(timeoutSeconds, OnDisplayPreviewTimeout, ScheduleOptions.RealTime);
            _displayPreview = new ActiveDisplayPreview(handle, owner, original, mode, resolution, timeout);
            owner.TreeExiting += RevertDisplayPreview;
            if (owner is CanvasItem page)
                page.VisibilityChanged += OnPreviewOwnerVisibilityChanged;
            return handle;
        }
        catch (Exception applyFailure)
        {
            try
            {
                if (!EndDisplayPreview(confirm: false))
                    _platformAdapter.RestoreDisplay(original);
            }
            catch (Exception restoreFailure)
            {
                throw new AggregateException("试用和恢复原窗口状态均失败。", applyFailure, restoreFailure);
            }

            throw;
        }
        finally
        {
            _changingDisplay = false;
        }
    }

    internal bool EndDisplayPreview(bool confirm)
    {
        if (_displayPreview is not { } preview)
            return false;

        bool commit = confirm && preview.Handle.RemainingSeconds > 0;
        _displayPreview = null;
        preview.Handle.Detach();
        if (GodotObject.IsInstanceValid(preview.Owner))
        {
            preview.Owner.TreeExiting -= RevertDisplayPreview;
            if (preview.Owner is CanvasItem page)
                page.VisibilityChanged -= OnPreviewOwnerVisibilityChanged;
        }

        // Runtime 先关闭 Scheduler，节点可能已退树。
        if (GodotObject.IsInstanceValid(_scheduler) && _scheduler!.IsInsideTree())
            _scheduler.Cancel(preview.Timeout);

        if (commit)
        {
            _current = _current with { WindowMode = preview.Mode, Resolution = preview.Resolution };
            return true;
        }

        _changingDisplay = true;
        try
        {
            _platformAdapter.RestoreDisplay(preview.Original);
        }
        finally
        {
            _changingDisplay = false;
        }

        return !confirm;
    }

    private void RevertDisplayPreview()
    {
        try
        {
            EndDisplayPreview(confirm: false);
        }
        catch (Exception exception)
        {
            ErrorHub.Report(exception, "Settings", "自动恢复原窗口状态失败");
        }
    }

    private void OnDisplayPreviewTimeout()
    {
        if (_displayPreview is not { } preview)
            return;

        // Scheduler 的真实时钟按帧采样，试用可以在两次采样之间启动。
        double remaining = preview.Handle.RemainingSeconds;
        if (remaining <= 0)
        {
            RevertDisplayPreview();
            return;
        }

        try
        {
            _displayPreview = preview with
            {
                Timeout = _scheduler!.Schedule(remaining, OnDisplayPreviewTimeout, ScheduleOptions.RealTime),
            };
        }
        catch
        {
            RevertDisplayPreview();
            throw;
        }
    }

    private void OnPreviewOwnerVisibilityChanged()
    {
        if (_displayPreview?.Owner is CanvasItem page && !page.IsVisibleInTree())
            RevertDisplayPreview();
    }

    private void VerifyDisplayPreviewInactive()
    {
        if (_displayPreview is not null || _changingDisplay)
            throw new InvalidOperationException("显示设置正在试用或更改。");
    }

    private static void VerifyPreviewOwner(Node owner)
    {
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree() || owner.IsQueuedForDeletion() ||
            owner is CanvasItem page && !page.IsVisibleInTree())
        {
            throw new ArgumentException("显示试用所属节点必须已入树且未等待释放，CanvasItem 必须可见。", nameof(owner));
        }
    }

    private sealed record ActiveDisplayPreview(DisplaySettingsPreview Handle, Node Owner, DisplayWindowState Original,
        SettingsWindowMode Mode, Vector2I Resolution, ScheduleHandle Timeout);
}
