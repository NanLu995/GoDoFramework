using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>NodePool 的无交互回归验证入口。</summary>
public sealed partial class NodePoolRegression : Node
{
    private int _passed;

    /// <summary>用于实例化池节点的验证场景。</summary>
    [Export]
    public PackedScene TestNodeScene { get; set; } = null!;

    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            if (TestNodeScene is null)
                throw new InvalidOperationException("NodePoolRegression 未配置 TestNodeScene。");

            Run("预热数量", VerifyPrewarm);
            Run("Acquire Release 与复用", VerifyAcquireReleaseReuse);
            Run("空闲容量上限", VerifyIdleCapacity);
            Run("拒绝重复与外部节点", VerifyInvalidRelease);
            Run("Clear 不影响活动节点", VerifyClear);
            Run("Dispose 强制清理活动节点", VerifyDispose);
            Run("构造拒绝非主线程", VerifyConstructorThreadGuard);
            Run("拒绝等待删除的父节点", VerifyQueuedParent);
            Run("Acquire 回调异常清理", VerifyAcquireCallbackFailure);
            Run("OnAcquire 期间拒绝提前归还", VerifyReturnDuringAcquire);
            Run("回调关闭后池不能重新接收当前节点", VerifyCloseDuringCallbacks);
            Run("Release 回调异常清理", VerifyReleaseCallbackFailure);
            Run("外部 QueueFree 清理", VerifyExternalQueueFree);
            Run("Dispose 拒绝回调重入", VerifyDisposeReentrancy);
#if DEBUG
            Run("Debug 登记与注销", VerifyDebugRegistration);
            Run("Debug 活动租借诊断", VerifyDebugActiveRentals);
#endif

            GD.Print($"[NodePoolRegression] PASS ({_passed}/{_passed})");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[NodePoolRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }

    private void Run(string name, Action verification)
    {
        verification();
        _passed++;
        GD.Print($"[NodePoolRegression] PASS: {name}");
    }

    private void VerifyPrewarm()
    {
        using var pool = new NodePool<PoolRegressionNode>(
            TestNodeScene,
            initialSize: 2,
            idleCapacity: 3);

        AssertEqual(2, pool.IdleCount, "预热空闲数量错误");
        AssertEqual(0, pool.ActiveCount, "预热后存在活动节点");
    }

    private void VerifyAcquireReleaseReuse()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode first = pool.Acquire(this);

        AssertEqual(this, first.GetParent(), "Acquire 后父节点错误");
        Assert(first.IsAcquired, "OnAcquire 没有设置激活状态");
        AssertEqual(1, first.AcquireCount, "OnAcquire 调用次数错误");
        AssertEqual(1, pool.ActiveCount, "Acquire 后活动数量错误");

        Assert(pool.Release(first), "首次 Release 返回 false");
        Assert(first.GetParent() is null, "Release 后节点仍在场景树中");
        Assert(!first.IsAcquired, "OnRelease 没有清理激活状态");
        AssertEqual(1, first.ReleaseCount, "OnRelease 调用次数错误");

        PoolRegressionNode reused = pool.Acquire(this);
        Assert(ReferenceEquals(first, reused), "空闲节点没有被复用");
        AssertEqual(2, reused.AcquireCount, "复用时 OnAcquire 没有再次执行");
        pool.Release(reused);
    }

    private void VerifyIdleCapacity()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode first = pool.Acquire(this);
        PoolRegressionNode second = pool.Acquire(this);

        pool.Release(first);
        pool.Release(second);

        AssertEqual(1, pool.IdleCount, "空闲数量超过容量上限");
        AssertEqual(0, pool.ActiveCount, "归还后仍有活动节点");
    }

    private void VerifyInvalidRelease()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode node = pool.Acquire(this);
        Assert(pool.Release(node), "首次 Release 返回 false");
        Assert(!pool.Release(node), "重复 Release 返回 true");

        var foreign = new PoolRegressionNode();
        AddChild(foreign);
        try
        {
            Assert(!pool.Release(foreign), "外部节点 Release 返回 true");
        }
        finally
        {
            RemoveChild(foreign);
            foreign.QueueFree();
        }
    }

    private void VerifyClear()
    {
        using var pool = new NodePool<PoolRegressionNode>(
            TestNodeScene,
            initialSize: 2,
            idleCapacity: 2);
        PoolRegressionNode active = pool.Acquire(this);

        pool.Clear();
        AssertEqual(0, pool.IdleCount, "Clear 后仍有空闲节点");
        AssertEqual(1, pool.ActiveCount, "Clear 影响了活动节点");
        pool.Release(active);
    }

    private void VerifyDispose()
    {
        var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode active = pool.Acquire(this);

        pool.Dispose();
        pool.Dispose();

        AssertEqual(1, active.ReleaseCount, "Dispose 没有对活动节点执行 OnRelease");
        Assert(active.GetParent() is null, "Dispose 后活动节点仍有父节点");
        AssertThrows<ObjectDisposedException>(
            () => pool.Acquire(this),
            "Dispose 后 Acquire 没有抛出 ObjectDisposedException");
    }

    private void VerifyConstructorThreadGuard()
    {
        NodePool<PoolRegressionNode>? createdPool = null;
        Exception? exception = Task.Run(() =>
        {
            try
            {
                createdPool = new NodePool<PoolRegressionNode>(TestNodeScene);
                return null;
            }
            catch (Exception caught)
            {
                return caught;
            }
        }).GetAwaiter().GetResult();

        createdPool?.Dispose();
        Assert(
            exception is InvalidOperationException,
            "非主线程构造 NodePool 没有抛出 InvalidOperationException");
    }

    private void VerifyQueuedParent()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene);
        var parent = new Node();
        AddChild(parent);
        parent.QueueFree();

        AssertThrows<ArgumentException>(
            () => pool.Acquire(parent),
            "Acquire 接受了等待删除的父节点");
        AssertEqual(0, pool.ActiveCount, "拒绝父节点后仍有活动节点");
    }

    private void VerifyAcquireCallbackFailure()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode node = pool.Acquire(this);
        pool.Release(node);
        node.ThrowOnAcquire = true;

        AssertThrows<InvalidOperationException>(
            () => pool.Acquire(this),
            "OnAcquire 异常没有转换为 InvalidOperationException");
        AssertEqual(0, pool.ActiveCount, "OnAcquire 异常后仍有活动节点");
        AssertEqual(0, pool.IdleCount, "OnAcquire 异常节点进入了空闲区");
        Assert(node.IsQueuedForDeletion(), "OnAcquire 异常节点没有释放");
    }

    private void VerifyReturnDuringAcquire()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode node = pool.Acquire(this);
        pool.Release(node);

        bool returnedDuringAcquire = false;
        node.AcquireAction = () => returnedDuringAcquire = pool.Release(node);
        PoolRegressionNode first = pool.Acquire(this);
        Assert(!returnedDuringAcquire, "OnAcquire 返回前节点已被归还");
        Assert(ReferenceEquals(node, first) && ReferenceEquals(first.GetParent(), this), "借出的节点已离开场景树");
        AssertEqual(1, pool.ActiveCount, "首次借出的节点未登记为活动");
        AssertEqual(0, pool.IdleCount, "仍在借出的节点进入空闲区");

        PoolRegressionNode second = pool.Acquire(this);
        Assert(!ReferenceEquals(first, second), "同一节点被借给两个调用方");
        Assert(pool.Release(first) && pool.Release(second), "两个已完成的租借应能正常归还");
    }

    private void VerifyCloseDuringCallbacks()
    {
        using var acquiring = new NodePool<PoolRegressionNode>(TestNodeScene);
        PoolRegressionNode node = acquiring.Acquire(this);
        acquiring.Release(node);
        node.AcquireAction = acquiring.Dispose;
        AssertThrows<ObjectDisposedException>(() => acquiring.Acquire(this), "回调关闭后 Acquire 仍借出节点");
        AssertEqual(0, acquiring.ActiveCount, "回调关闭后残留活动租借");
        AssertEqual(2, node.ReleaseCount, "关闭没有清理已运行的 OnAcquire，或重复清理了节点");
        Assert(node.GetParent() is null && node.IsQueuedForDeletion(), "回调关闭后没有释放节点");

        using var releasing = new NodePool<PoolRegressionNode>(TestNodeScene);
        PoolRegressionNode second = releasing.Acquire(this);
        second.ReleaseAction = releasing.Dispose;
        Assert(releasing.Release(second), "OnRelease 中关闭对象池后仍应完成当前节点清理");
        AssertEqual(0, releasing.IdleCount, "已关闭的对象池重新缓存了归还节点");
        Assert(second.IsQueuedForDeletion(), "关闭后归还节点没有释放");
    }

    private void VerifyReleaseCallbackFailure()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 1);
        PoolRegressionNode node = pool.Acquire(this);
        node.ThrowOnRelease = true;

        AssertThrows<InvalidOperationException>(
            () => pool.Release(node),
            "OnRelease 异常没有转换为 InvalidOperationException");
        AssertEqual(0, pool.ActiveCount, "OnRelease 异常后仍有活动节点");
        AssertEqual(0, pool.IdleCount, "OnRelease 异常节点进入了空闲区");
        Assert(node.GetParent() is null, "OnRelease 异常节点仍有父节点");
        Assert(node.IsQueuedForDeletion(), "OnRelease 异常节点没有释放");
    }

    private void VerifyExternalQueueFree()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene);
        PoolRegressionNode node = pool.Acquire(this);
        node.QueueFree();

        Assert(!pool.Release(node), "外部 QueueFree 节点 Release 返回 true");
        AssertEqual(0, pool.ActiveCount, "外部 QueueFree 后仍有活动节点");
        AssertEqual(0, pool.IdleCount, "外部 QueueFree 节点进入了空闲区");
    }

    private void VerifyDisposeReentrancy()
    {
        var pool = new NodePool<PoolRegressionNode>(TestNodeScene);
        PoolRegressionNode active = pool.Acquire(this);
        bool acquireRejected = false;
        active.ReleaseAction = () =>
        {
            try
            {
                pool.Acquire(this);
            }
            catch (ObjectDisposedException)
            {
                acquireRejected = true;
            }
        };

        pool.Dispose();

        Assert(acquireRejected, "Dispose 的 OnRelease 回调仍能重新 Acquire");
        AssertEqual(0, pool.ActiveCount, "Dispose 回调重入后残留活动节点");
        AssertEqual(0, pool.IdleCount, "Dispose 回调重入后残留空闲节点");
    }

#if DEBUG
    private void VerifyDebugRegistration()
    {
        var pool = new NodePool<PoolRegressionNode>(TestNodeScene, initialSize: 1, idleCapacity: 3);
        PoolRegressionNode active = pool.Acquire(this);
        NodePoolDebugEntry? entry = FindDebugEntry();
        Assert(entry.HasValue, "NodePool 没有登记 Debug 快照");
        NodePoolDebugEntry debugEntry = entry.GetValueOrDefault();
        AssertEqual(0, debugEntry.IdleCount, "Debug 快照空闲数量错误");
        AssertEqual(1, debugEntry.ActiveCount, "Debug 快照活动数量错误");
        AssertEqual(3, debugEntry.IdleCapacity, "Debug 快照空闲容量错误");

        pool.Release(active);
        pool.Dispose();
        Assert(!FindDebugEntry().HasValue, "Dispose 后 NodePool 没有注销 Debug 快照");
    }

    private static NodePoolDebugEntry? FindDebugEntry()
    {
        NodePoolDebugEntry[] entries = NodePoolDebugRegistry.GetSnapshot();
        for (int index = 0; index < entries.Length; index++)
        {
            if (entries[index].NodeTypeName == nameof(PoolRegressionNode))
                return entries[index];
        }

        return null;
    }

    private void VerifyDebugActiveRentals()
    {
        using var pool = new NodePool<PoolRegressionNode>(TestNodeScene, idleCapacity: 64);
        var activeNodes = new List<PoolRegressionNode>(65);
        for (int index = 0; index < 65; index++)
            activeNodes.Add(pool.Acquire(this));

        NodePoolDebugActiveEntry[] activeEntries = NodePoolDebugRegistry.GetActiveSnapshot();
        AssertEqual(64, activeEntries.Length, "Debug 活动租借快照没有遵守 64 条上限");

        PoolRegressionNode first = activeNodes[0];
        NodePoolDebugActiveEntry? firstEntry = FindDebugActiveEntry(first.GetInstanceId());
        Assert(firstEntry.HasValue, "Debug 活动租借快照缺少已激活节点");
        NodePoolDebugActiveEntry activeEntry = firstEntry.GetValueOrDefault();
        AssertEqual(nameof(PoolRegressionNode), activeEntry.NodeTypeName, "Debug 租借节点类型错误");
        AssertEqual(first.Name.ToString(), activeEntry.NodeName, "Debug 租借节点名称错误");
        AssertEqual(GetInstanceId(), activeEntry.ParentInstanceId, "Debug 租借父节点实例 ID 错误");
        Assert(activeEntry.ParentPath.Contains(Name.ToString(), StringComparison.Ordinal),
            "Debug 租借父节点路径错误");
        AssertEqual(NodePoolDebugActiveStatus.Active, activeEntry.Status,
            "Debug 租借活动状态错误");
        Assert(activeEntry.Age >= TimeSpan.Zero, "Debug 租借时长小于零");

        RemoveChild(first);
        NodePoolDebugActiveEntry detachedEntry = FindDebugActiveEntry(first.GetInstanceId())
            ?? throw new InvalidOperationException("脱离场景树后 Debug 租借快照丢失节点");
        AssertEqual(NodePoolDebugActiveStatus.Detached, detachedEntry.Status,
            "Debug 租借没有识别脱离场景树的节点");
        AssertEqual(0UL, detachedEntry.ParentInstanceId,
            "脱离场景树的 Debug 租借仍保留当前父节点实例 ID");

        Assert(pool.Release(first), "Debug 租借验证无法释放脱离场景树的节点");
        Assert(!FindDebugActiveEntry(first.GetInstanceId()).HasValue,
            "Release 后 Debug 活动租借快照仍残留节点");

        PoolRegressionNode queued = activeNodes[1];
        queued.QueueFree();
        NodePoolDebugActiveEntry queuedEntry = FindDebugActiveEntry(queued.GetInstanceId())
            ?? throw new InvalidOperationException("等待删除后 Debug 租借快照丢失节点");
        AssertEqual(NodePoolDebugActiveStatus.QueuedForDeletion, queuedEntry.Status,
            "Debug 租借没有识别等待删除的节点");

        for (int index = 1; index < activeNodes.Count; index++)
            pool.Release(activeNodes[index]);
        AssertEqual(0, NodePoolDebugRegistry.GetActiveSnapshot().Length,
            "全部 Release 后仍有 Debug 活动租借快照");
    }

    private static NodePoolDebugActiveEntry? FindDebugActiveEntry(ulong instanceId)
    {
        NodePoolDebugActiveEntry[] entries = NodePoolDebugRegistry.GetActiveSnapshot();
        for (int index = 0; index < entries.Length; index++)
        {
            if (entries[index].NodeInstanceId == instanceId)
                return entries[index];
        }

        return null;
    }
#endif

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"{message}；期望 {expected}，实际 {actual}");
        }
    }

    private static void AssertThrows<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }
}
