using System;

#nullable enable

namespace GoDo;

/// <summary>供视图读取和观察实例所拥有的当前值。</summary>
/// <typeparam name="T">状态值的类型。建议使用不可变快照。</typeparam>
public interface IReadOnlyObservableValue<T>
{
    /// <summary>在 Godot 主线程读取当前值。</summary>
    /// <exception cref="InvalidOperationException">Runtime 尚未记录主线程，或调用发生在其他线程。</exception>
    T Value { get; }

    /// <summary>立即交付当前值，并订阅之后提交的不同值。</summary>
    /// <param name="observer">在主线程同步执行的观察回调。回调期间禁止写回同一个可观察值。</param>
    /// <returns>独立的订阅句柄。在订阅所在的线程释放，重复释放无额外作用。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="observer"/> 为 null。</exception>
    /// <exception cref="InvalidOperationException">Runtime 尚未记录主线程，或调用发生在其他线程。</exception>
    /// <remarks>初次回调失败会解除订阅并传播原异常。后续通知中的异常由 ErrorHub 报告，其他观察者仍能接收更新。</remarks>
    IDisposable Subscribe(Action<T> observer);
}
