using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class GoDoRuntime
{
    private readonly object _dispatchGate = new();
    private Dictionary<MainThreadInvocation, Action>? _queuedInvocations;
    private bool _dispatchStopped;

    /// <summary>在已就绪的 GoDoRuntime 的 Godot 主线程执行一次同步动作，并等待它结束。</summary>
    /// <param name="action">短小的同步动作，例如更新 UI 或发布事件。不应传入异步 void 委托。</param>
    /// <param name="cancellationToken">取消尚未开始的动作。动作开始后，仍等待它结束。</param>
    /// <returns>
    /// 主线程调用时直接执行，后台调用时延后执行。任务传播动作异常。
    /// 排队动作在取消、Runtime 停止或退树时取消。
    /// Runtime 尚未就绪或已停止时，任务以 <see cref="InvalidOperationException"/> 失败。
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> 为 null。</exception>
    /// <remarks>延后执行时，动作应先确认目标节点或视图仍由当前业务流程拥有，再应用后台结果。</remarks>
    public Task InvokeOnMainThreadAsync(Action action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        MainThreadInvocation? invocation = null;
        lock (_dispatchGate)
        {
            if (_dispatchStopped || !_ready.Task.IsCompletedSuccessfully)
                return Task.FromException(new InvalidOperationException("只有在 GoDoRuntime 就绪且仍在运行时才能投递动作。"));

            if (_mainThreadId != System.Environment.CurrentManagedThreadId)
            {
                invocation = new MainThreadInvocation(this, cancellationToken);
                (_queuedInvocations ??= new()).Add(invocation, action);
            }
        }

        // 业务回调在锁外执行，允许它继续投递或请求关闭。
        if (invocation is not null)
            return invocation.Queue();
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled(cancellationToken)
            : ExecuteInline(action);
    }

    private static Task ExecuteInline(Action action)
    {
        try
        {
            action();
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    private Action? TakeMainThreadAction(MainThreadInvocation invocation)
    {
        lock (_dispatchGate)
            return _queuedInvocations is not null && _queuedInvocations.Remove(invocation, out Action? action)
                ? action
                : null;
    }

    private void StopMainThreadInvocations()
    {
        lock (_dispatchGate)
        {
            _dispatchStopped = true;
            if (_queuedInvocations is null)
                return;

            foreach (MainThreadInvocation invocation in _queuedInvocations.Keys)
                invocation.CancelForShutdown();
            _queuedInvocations.Clear();
        }
    }

    private sealed class MainThreadInvocation(GoDoRuntime runtime, CancellationToken cancellationToken)
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Queue()
        {
            if (cancellationToken.CanBeCanceled)
            {
                CancellationTokenRegistration registration =
                    cancellationToken.UnsafeRegister(static state => ((MainThreadInvocation)state!).Cancel(), this);
                _ = _completion.Task.ContinueWith(
                    static (_, state) => { ((CancellationTokenRegistration)state!).Unregister(); },
                    registration, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            try
            {
                if (!_completion.Task.IsCompleted)
                    Callable.From(Execute).CallDeferred();
            }
            catch (Exception exception)
            {
                lock (runtime._dispatchGate)
                {
                    if (runtime._queuedInvocations?.Remove(this) == true)
                        _completion.TrySetException(exception);
                }
            }
            return _completion.Task;
        }

        internal void CancelForShutdown() => _completion.TrySetCanceled();

        private void Cancel()
        {
            lock (runtime._dispatchGate)
            {
                if (runtime._queuedInvocations?.Remove(this) == true)
                    _completion.TrySetCanceled(cancellationToken);
            }
        }

        private void Execute()
        {
            if (runtime.TakeMainThreadAction(this) is not { } action)
                return;
            if (cancellationToken.IsCancellationRequested)
            {
                _completion.TrySetCanceled(cancellationToken);
                return;
            }

            try
            {
                action();
                _completion.TrySetResult();
            }
            catch (Exception exception)
            {
                _completion.TrySetException(exception);
            }
        }
    }
}
