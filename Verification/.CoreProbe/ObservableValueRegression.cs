using System;
using System.Collections.Generic;
using System.Threading;
using GoDo;

namespace GoDoFramework.Verification;

internal static class ObservableValueRegression
{
    internal static void Run()
    {
        MainThreadGuard.Initialize();
        try
        {
            VerifyCurrentValueAndDisposal();
            VerifyFailedInitialCallbackAndReentrancy();
            VerifyNotificationIsolationAndRemoval();
            VerifyThreadAndRuntimeLifetime();
            VerifySteadyStateAllocations();
        }
        finally
        {
            MainThreadGuard.Reset();
        }
    }

    private static void VerifyCurrentValueAndDisposal()
    {
        var state = new ObservableValue<int>(1);
        IReadOnlyObservableValue<int> view = state;
        var seen = new List<int>();
        IDisposable first = view.Subscribe(seen.Add);
        using IDisposable second = view.Subscribe(seen.Add);
        state.Value = 1;
        state.Value = 2;
        first.Dispose();
        first.Dispose();
        state.Value = 3;
        var nextLevel = new ObservableValue<int>(0);
        Assert(view.Value == 3 && nextLevel.Value == 0 &&
            seen.Count == 5 && seen[0] == 1 && seen[1] == 1 &&
            seen[2] == 2 && seen[3] == 2 && seen[4] == 3,
            "初始回放、相等去重、同委托独立订阅或实例隔离错误。");
    }

    private static void VerifyFailedInitialCallbackAndReentrancy()
    {
        var state = new ObservableValue<int>(1);
        int failedCalls = 0;
        ExpectInvalidOperation(() => state.Subscribe(_ =>
        {
            failedCalls++;
            state.Value = 2;
        }));
        Assert(state.Value == 1, "初始回调写回了正在观察的状态。");
        state.Value = 2;
        Assert(failedCalls == 1 && state.Value == 2, "初始回调失败后仍然订阅，或写入守卫未恢复。");
    }

    private static void VerifyNotificationIsolationAndRemoval()
    {
        var state = new ObservableValue<int>(0);
        int reports = 0;
        int laterValue = -1;
        int removedCalls = 0;
        IDisposable? removed = null;
        void CountError(ErrorReport report)
        {
            if (report.Module == nameof(ObservableValue<int>))
                reports++;
        }

        using IDisposable first = state.Subscribe(value =>
        {
            if (value == 0)
                return;
            removed!.Dispose();
            state.Value = 10;
        });
        removed = state.Subscribe(_ => removedCalls++);
        using (removed)
        using (state.Subscribe(value => laterValue = value))
        {
            ErrorHub.OnError += CountError;
            try
            {
                state.Value = 1;
            }
            finally
            {
                ErrorHub.OnError -= CountError;
            }
            Assert(reports == 1 && state.Value == 1 && laterValue == 1 && removedCalls == 1,
                "通知写回未被拒绝、已解除的观察仍执行，或失败阻断了后续观察。");
        }
    }

    private static void VerifyThreadAndRuntimeLifetime()
    {
        var state = new ObservableValue<int>(1);
        using IDisposable subscription = state.Subscribe(static _ => { });
        int rejected = 0;
        var worker = new Thread(() =>
        {
            Action[] calls =
            [
                () => _ = state.Value,
                () => state.Value = 2,
                () => state.Subscribe(static _ => { }),
                subscription.Dispose,
            ];
            foreach (Action call in calls)
            {
                try
                {
                    call();
                }
                catch (InvalidOperationException)
                {
                    rejected++;
                }
            }
        });
        worker.Start();
        worker.Join();
        Assert(rejected == 4 && state.Value == 1, "后台线程触碰了状态或订阅。");

        MainThreadGuard.Reset();
        try
        {
            subscription.Dispose();
            ExpectInvalidOperation(() => _ = state.Value);
        }
        finally
        {
            MainThreadGuard.Initialize();
        }
    }

    private static void VerifySteadyStateAllocations()
    {
        var state = new ObservableValue<int>(0);
        using IDisposable observer = state.Subscribe(static _ => { });
        for (int value = 1; value <= 1000; value++)
            state.Value = value;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int value = 1; value <= 1000; value++)
            state.Value = value;
        Assert(GC.GetAllocatedBytesForCurrentThread() == before, "稳定订阅下的值类型通知产生托管分配。");
    }

    private static void ExpectInvalidOperation(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
            return;
        }

        throw new InvalidOperationException("预期操作被拒绝。");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
