using System;

#nullable enable

namespace GoDo;

/// <summary>指定调度任务的时钟、派发阶段和可选场景 Owner。</summary>
public readonly partial struct ScheduleOptions
{
    /// <summary>使用游戏时间与普通 Process 阶段的默认选项。</summary>
    public static ScheduleOptions Default => default;

    /// <summary>使用不受 TimeScale 影响、但受暂停影响的普通 Process 选项。</summary>
    public static ScheduleOptions UnscaledGameTime =>
        new(ScheduleClock.UnscaledGameTime, SchedulePhase.Process, (object?)null);

    /// <summary>使用不受 TimeScale 和暂停影响的普通 Process 选项。</summary>
    public static ScheduleOptions RealTime =>
        new(ScheduleClock.RealTime, SchedulePhase.Process, (object?)null);

    /// <summary>任务使用的时间语义。</summary>
    public ScheduleClock Clock { get; }

    /// <summary>任务的主线程派发阶段。</summary>
    public SchedulePhase Phase { get; }

    private readonly object? _owner;

    private ScheduleOptions(ScheduleClock clock, SchedulePhase phase, object? owner)
    {
        if (!Enum.IsDefined(clock))
            throw new ArgumentOutOfRangeException(nameof(clock), clock, "未知的调度时钟。");
        if (!Enum.IsDefined(phase))
            throw new ArgumentOutOfRangeException(nameof(phase), phase, "未知的调度阶段。");

        Clock = clock;
        Phase = phase;
        _owner = owner;
    }
}
