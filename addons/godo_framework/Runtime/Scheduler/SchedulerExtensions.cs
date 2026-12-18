using System;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace GoDo;

/// <summary>将主线程事件通知与 <see cref="ISchedulerService"/> 的时钟及生命周期组合。</summary>
public static class SchedulerExtensions
{
    /// <summary>在 Godot 主线程订阅并等待下一条指定类型的事件，或在所选时钟和阶段到期时结束等待。</summary>
    /// <typeparam name="TEvent">要等待的值类型事件。</typeparam>
    /// <param name="scheduler">当前已启动的调度服务。</param>
    /// <param name="timeoutSeconds">最长等待秒数，必须有限且不小于 0。零秒在下次对应调度阶段到期。</param>
    /// <param name="options">超时时钟、派发阶段和可选场景 Owner。</param>
    /// <param name="cancellationToken">可从任意线程请求取消，Scheduler 在主线程更新时处理。</param>
    /// <returns>事件先到达时，任务返回该事件。等待结束时解除订阅，并取消尚未完成的计时。</returns>
    /// <remarks>先保存此方法返回的任务，再触发可能同步发布事件的操作，最后等待该任务。时钟和阶段只控制超时，事件按 EventChannel 的派发顺序到达。</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="scheduler"/> 为 null。</exception>
    /// <exception cref="ArgumentOutOfRangeException">超时或调度选项无效，或到期时间超出有限 double 范围。</exception>
    /// <exception cref="ArgumentException">Owner 已失效。</exception>
    /// <exception cref="InvalidOperationException">主线程或服务生命周期无效，Owner 尚未入树，或句柄耗尽。</exception>
    /// <exception cref="ObjectDisposedException">Scheduler 已永久关闭。</exception>
    /// <exception cref="TimeoutException">超时先于事件发生。</exception>
    /// <exception cref="OperationCanceledException">调用方取消、Owner 退树或 Scheduler 关闭。</exception>
    public static async Task<TEvent> WaitForEventAsync<TEvent>(
        this ISchedulerService scheduler,
        double timeoutSeconds,
        ScheduleOptions options = default,
        CancellationToken cancellationToken = default)
        where TEvent : struct, IEventMessage
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(scheduler);

        using var timerCancellation = cancellationToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : new CancellationTokenSource();
        Task timer = scheduler.DelayAsync(timeoutSeconds, options, timerCancellation.Token);
        var received = new TaskCompletionSource<TEvent>();
        void OnEvent(TEvent value) => received.TrySetResult(value);

        try
        {
            if (!timer.IsCompleted)
                EventChannel.On<TEvent>(OnEvent);

            if (await Task.WhenAny(received.Task, timer) == received.Task)
                return await received.Task;

            await timer;
            throw new TimeoutException($"等待事件 {typeof(TEvent).Name} 超时。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        finally
        {
            EventChannel.Off<TEvent>(OnEvent);
            if (!timer.IsCompleted)
                timerCancellation.Cancel();
        }
    }
}
