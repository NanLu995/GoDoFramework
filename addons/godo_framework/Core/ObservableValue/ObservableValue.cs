using System;
using System.Collections.Generic;

#nullable enable

namespace GoDo;

/// <summary>在 Godot 主线程为一个状态值提供所有权和同步观察。</summary>
/// <typeparam name="T">状态值的类型。建议使用不可变快照。</typeparam>
public sealed class ObservableValue<T> : IReadOnlyObservableValue<T>
{
    private T _value;
    private Action<T>? _observers;
    private bool _notifying;

    /// <summary>创建独立的可观察值。创建对象无需访问 Godot Runtime。</summary>
    /// <param name="initialValue">首次读取或订阅时提供的值。</param>
    public ObservableValue(T initialValue)
    {
        _value = initialValue;
    }

    /// <summary>读取当前值，或提交不同的值并按订阅顺序同步通知。</summary>
    /// <remarks>使用 <see cref="EqualityComparer{T}.Default"/> 判定相等。提交后观察者失败由 ErrorHub 报告，已提交的值仍然生效。</remarks>
    /// <exception cref="InvalidOperationException">
    /// Runtime 尚未记录主线程、调用发生在其他线程，或在本实例的观察回调中写入。
    /// </exception>
    public T Value
    {
        get
        {
            MainThreadGuard.VerifyAccess();
            return _value;
        }
        set
        {
            MainThreadGuard.VerifyAccess();
            if (_notifying)
                throw new InvalidOperationException("不能在同一 ObservableValue 的观察回调中写入。");
            if (EqualityComparer<T>.Default.Equals(_value, value))
                return;

            _value = value;
            _notifying = true;
            try
            {
                foreach (Action<T> observer in Delegate.EnumerateInvocationList(_observers))
                {
                    try
                    {
                        observer(value);
                    }
                    catch (Exception exception)
                    {
                        ErrorHub.Report(exception, nameof(ObservableValue<T>));
                    }
                }
            }
            finally
            {
                _notifying = false;
            }
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe(Action<T> observer)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(observer);
        var subscription = new Subscription(this, observer);
        _observers += subscription.Notify;
        bool wasNotifying = _notifying;
        _notifying = true;
        try
        {
            observer(_value);
            return subscription;
        }
        catch
        {
            subscription.Dispose();
            throw;
        }
        finally
        {
            _notifying = wasNotifying;
        }
    }

    private sealed class Subscription(ObservableValue<T> owner, Action<T> observer) : IDisposable
    {
        // 视图可能在 Runtime 清除主线程记录后才退树，仍由订阅时的线程清理。
        private readonly int _ownerThread = Environment.CurrentManagedThreadId;
        private ObservableValue<T>? _owner = owner;
        private Action<T>? _observer = observer;

        internal void Notify(T value) => _observer?.Invoke(value);

        public void Dispose()
        {
            if (_owner is not { } source)
                return;
            if (Environment.CurrentManagedThreadId != _ownerThread)
                throw new InvalidOperationException("必须在 ObservableValue 的订阅线程释放句柄。");

            _observer = null;
            _owner = null;
            source._observers -= Notify;
        }
    }
}
