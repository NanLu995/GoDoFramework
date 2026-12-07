using System;
using System.Threading.Tasks;
using GoDo;

namespace GoDoFramework.Verification;

internal static class SchedulerRegression
{
    internal static void Run()
    {
        VerifyClocksDuringPause();
        VerifyDispatchBudget();
        VerifyShutdownCancelsDelay();
    }

    private static void VerifyClocksDuringPause()
    {
        var core = new SchedulerCore();
        int game = 0;
        int real = 0;
        core.Schedule(1, () => game++);
        core.Schedule(1, () => real++, ScheduleOptions.RealTime);
        core.Advance(SchedulePhase.Process, 1, 1, isTreePaused: true);
        Assert(game == 0 && real == 1, "暂停时只应派发真实时间任务。");
        core.Advance(SchedulePhase.Process, 1, 1, isTreePaused: false);
        Assert(game == 1 && real == 1, "恢复后应继续推进游戏时间。");
    }

    private static void VerifyDispatchBudget()
    {
        var core = new SchedulerCore(maxCallbacksPerAdvance: 2);
        int dispatched = 0;
        Action callback = () => dispatched++;
        for (int index = 0; index < 3; index++)
            core.Schedule(0, callback);

        Assert(core.Advance(SchedulePhase.Process, 0, 0, false) == 2 && core.LastAdvanceHitDispatchLimit,
            "超过单轮派发上限后应保留待处理任务。");
        Assert(core.Advance(SchedulePhase.Process, 0, 0, false) == 1 && dispatched == 3,
            "下一轮应派发剩余任务。");
    }

    private static void VerifyShutdownCancelsDelay()
    {
        var core = new SchedulerCore();
        Task delay = core.DelayAsync(1);
        core.Shutdown();
        Assert(delay.IsCanceled && core.ActiveCount == 0, "关闭 Scheduler 应取消未完成等待。");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
