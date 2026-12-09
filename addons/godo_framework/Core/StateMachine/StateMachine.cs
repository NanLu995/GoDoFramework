using System;
using System.Collections.Generic;

#nullable enable

namespace GoDo;

/// <summary>
/// 以确定的同步生命周期顺序管理一个当前状态。
/// <para>实例不是线程安全的；调用方必须从同一串行执行边界调用 <see cref="Change"/>、<see cref="Tick"/> 和 <see cref="Dispose"/>。</para>
/// </summary>
/// <typeparam name="TContext">状态共享的业务上下文类型。</typeparam>
/// <typeparam name="TState">由该状态机接受的状态基类型。</typeparam>
public class StateMachine<TContext, TState> : IDisposable
    where TState : class, IState<TContext>
{
    private readonly TContext _context;
    private Queue<TState>? _pendingStates;
    private Exception? _failure;
    private bool _currentStateNeedsExit;
    private bool _isProcessing;
    private bool _isEvaluatingGuard;

    /// <summary>未显式指定时，单次 <see cref="Change"/> 允许完成的最大实际状态切换数。</summary>
    public const int DefaultMaxTransitionsPerChange = 64;

    /// <summary>使用由所有状态共享的上下文创建未初始化状态机。</summary>
    /// <param name="context">传递给状态生命周期和可选更新回调的上下文。</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> 为 <see langword="null"/>。</exception>
    public StateMachine(TContext context) : this(context, DefaultMaxTransitionsPerChange)
    {
    }

    /// <summary>使用共享上下文和单次 Change 切换上限创建未初始化状态机。</summary>
    /// <param name="context">传递给状态生命周期和可选更新回调的上下文。</param>
    /// <param name="maxTransitionsPerChange">最外层一次 Change 允许完成的最大实际状态切换数。</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxTransitionsPerChange"/> 小于 1。</exception>
    public StateMachine(TContext context, int maxTransitionsPerChange)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTransitionsPerChange, 1);
        _context = context;
        MaxTransitionsPerChange = maxTransitionsPerChange;
    }

    /// <summary>获取当前状态；首次成功调用 <see cref="Change"/> 前返回 <see langword="null"/>。</summary>
    public TState? CurrentState { get; private set; }

    /// <summary>获取状态机是否因生命周期异常或切换上限保护进入终止故障状态。</summary>
    public bool IsFaulted => _failure is not null;

    /// <summary>获取导致终止故障的原始异常；状态机未故障时返回 <see langword="null"/>。</summary>
    public Exception? Failure => _failure;

    /// <summary>获取状态机是否已关闭。</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>获取最外层一次 <see cref="Change"/> 允许完成的最大实际状态切换数。</summary>
    public int MaxTransitionsPerChange { get; }

    /// <summary>
    /// 切换到目标状态，并同步处理生命周期回调中登记的 FIFO 后续请求。
    /// <para>固定顺序为旧状态 Exit、更新 <see cref="CurrentState"/>、新状态 Enter。</para>
    /// </summary>
    /// <param name="nextState">目标状态实例。</param>
    /// <returns>请求已完成、已排队、因目标已经是当前实例而被忽略，或被 <see cref="CanTransition"/> 拒绝。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="nextState"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="InvalidOperationException">状态机已关闭、此前已因生命周期异常终止，或在准入判断中重入。</exception>
    /// <exception cref="StateMachineTransitionLimitException">FIFO 切换链在本次调用中尝试超过 <see cref="MaxTransitionsPerChange"/>。</exception>
    /// <remarks>
    /// Enter、Exit 或切换上限异常会原样传播，并使状态机永久进入终止故障状态。
    /// 准入判断的异常会原样传播并清除尚未执行的请求。先前已完成的切换保留，状态机仍可使用。
    /// </remarks>
    public StateChangeResult Change(TState nextState)
    {
        ArgumentNullException.ThrowIfNull(nextState);
        EnsureOperational();

        if (ReferenceEquals(CurrentState, nextState))
            return StateChangeResult.IgnoredSameState;

        if (_isProcessing)
        {
            (_pendingStates ??= new Queue<TState>()).Enqueue(nextState);
            return StateChangeResult.Queued;
        }

        return ProcessChanges(nextState);
    }

    /// <summary>在当前状态退出之前，判断是否允许切换到另一实例。</summary>
    /// <param name="context">状态机的共享业务上下文。</param>
    /// <param name="currentState">本次切换实际执行时已经激活的状态。</param>
    /// <param name="nextState">即将进入的目标实例。</param>
    /// <returns>允许时为 <see langword="true"/>，拒绝时为 <see langword="false"/>。默认允许。</returns>
    /// <remarks>
    /// 首次进入和同一实例请求不执行此判断。排队请求在轮到执行时才检查。
    /// 重写应只读取状态与上下文。调用 <see cref="Change"/>、<see cref="Tick"/> 或 <see cref="Dispose"/> 会抛出 <see cref="InvalidOperationException"/>。
    /// </remarks>
    protected virtual bool CanTransition(TContext context, TState currentState, TState nextState) => true;

    /// <summary>更新实现 <see cref="IUpdatableState{TContext}"/> 的当前状态；未初始化或当前状态不可更新时不执行任何操作。</summary>
    /// <param name="deltaSeconds">原样传递给状态的更新时间间隔（秒）。</param>
    /// <exception cref="InvalidOperationException">状态机已关闭、此前已因生命周期异常终止，或在准入判断中重入。</exception>
    /// <remarks>Update 异常原样传播，但不会改变状态机生命周期状态。</remarks>
    public void Tick(double deltaSeconds)
    {
        EnsureOperational();
        if (CurrentState is IUpdatableState<TContext> updatableState)
            updatableState.Update(_context, deltaSeconds);
    }

    /// <summary>
    /// 退出当前已成功进入的状态并永久关闭状态机。
    /// <para>重复调用没有副作用。故障状态不会重试失败或未完成的生命周期回调。</para>
    /// </summary>
    /// <exception cref="InvalidOperationException">从 Enter、Exit 或准入判断中重入关闭状态机。</exception>
    /// <remarks>正常关闭时 Exit 异常原样传播，但状态机仍保持已关闭且不会重试 Exit。</remarks>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        if (_isProcessing)
            throw new InvalidOperationException("不能在状态切换期间关闭状态机。");

        IsDisposed = true;
        _pendingStates?.Clear();

        TState? current = CurrentState;
        if (current is null || !_currentStateNeedsExit)
        {
            CurrentState = null;
            return;
        }

        _currentStateNeedsExit = false;
        try
        {
            current.Exit(_context);
        }
        catch (Exception exception)
        {
            _failure ??= exception;
            throw;
        }
        finally
        {
            CurrentState = null;
        }
    }

    private StateChangeResult ProcessChanges(TState firstState)
    {
        _isProcessing = true;
        TState nextState = firstState;
        int completedTransitions = 0;
        try
        {
            while (true)
            {
                TState? currentState = CurrentState;
                if (!ReferenceEquals(currentState, nextState) &&
                    (currentState is null || EvaluateGuard(currentState, nextState)))
                {
                    if (completedTransitions >= MaxTransitionsPerChange)
                    {
                        var exception = new StateMachineTransitionLimitException(
                            MaxTransitionsPerChange);
                        _failure = exception;
                        throw exception;
                    }

                    ChangeSingle(nextState);
                    completedTransitions++;
                }

                if (_pendingStates is null || _pendingStates.Count == 0)
                    return completedTransitions == 0 ? StateChangeResult.Rejected : StateChangeResult.Changed;

                nextState = _pendingStates.Dequeue();
            }
        }
        catch
        {
            _pendingStates?.Clear();
            throw;
        }
        finally
        {
            _isProcessing = false;
        }
    }

    private bool EvaluateGuard(TState currentState, TState nextState)
    {
        _isEvaluatingGuard = true;
        try
        {
            return CanTransition(_context, currentState, nextState);
        }
        finally
        {
            _isEvaluatingGuard = false;
        }
    }

    private void ChangeSingle(TState nextState)
    {
        TState? previousState = CurrentState;
        if (previousState is not null)
        {
            _currentStateNeedsExit = false;
            try
            {
                previousState.Exit(_context);
            }
            catch (Exception exception)
            {
                _failure = exception;
                throw;
            }
        }

        CurrentState = nextState;
        _currentStateNeedsExit = false;
        try
        {
            nextState.Enter(_context);
            _currentStateNeedsExit = true;
        }
        catch (Exception exception)
        {
            _failure = exception;
            throw;
        }
    }

    private void EnsureOperational()
    {
        if (_isEvaluatingGuard)
            throw new InvalidOperationException("不能在状态切换的准入判断中修改状态机。");
        if (IsDisposed)
            throw new ObjectDisposedException(GetType().FullName);
        if (_failure is not null)
        {
            throw new InvalidOperationException(
                "状态机已因生命周期异常终止，不能继续切换或更新。",
                _failure);
        }
    }
}
