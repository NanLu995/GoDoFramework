using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>协调同一场景树上独立持有的全局暂停请求。</summary>
/// <remarks>在业务启动时调用 <see cref="Install"/>。持有暂停期间由此组件独占对 <see cref="SceneTree.Paused"/> 的写入。</remarks>
public sealed partial class ScenePauseController : Node
{
    private static readonly NodePath ControllerPath = new(nameof(ScenePauseController));
    private readonly HashSet<PauseLease> _leases = new();
    private SceneTree? _tree;
    private bool _wasPaused;

    private ScenePauseController() { }

    /// <summary>在场景树根节点下安装控制器，或返回已经安装的控制器。</summary>
    /// <param name="tree">当前可用的场景树。</param>
    /// <returns>随场景树存活、可跨主场景切换的控制器。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> 为 null。</exception>
    /// <exception cref="ArgumentException"><paramref name="tree"/> 已失效或没有可用的场景树根。</exception>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程、根节点正在修改子节点，或已有冲突节点或正在退出的控制器。</exception>
    public static ScenePauseController Install(SceneTree tree)
    {
        VerifyMainThread();
        ArgumentNullException.ThrowIfNull(tree);
        if (!IsInstanceValid(tree) || tree.Root is not { } root || !root.IsInsideTree())
            throw new ArgumentException("SceneTree 没有可用的根节点。", nameof(tree));

        if (root.GetNodeOrNull<Node>(ControllerPath) is { } existing)
        {
            if (existing is ScenePauseController controller && controller._tree == tree && !controller.IsQueuedForDeletion())
                return controller;

            throw new InvalidOperationException("SceneTree 根节点已存在冲突节点或正在退出的暂停控制器。");
        }

        var created = new ScenePauseController { Name = nameof(ScenePauseController), _tree = tree };
        root.AddChild(created);
        if (created.IsInsideTree())
            return created;

        created.Free();
        throw new InvalidOperationException("无法安装暂停控制器。请在 SceneTree 根节点可以添加子节点时重试。");
    }

    /// <summary>持有一次全局暂停，直至释放令牌、Owner 退树或控制器退出。</summary>
    /// <param name="owner">可选的同树节点。省略时由调用方负责释放令牌。</param>
    /// <returns>可重复释放的令牌。活动令牌须在 Godot 主线程释放。最后一个令牌失效时恢复首次请求前的场景树状态。</returns>
    /// <exception cref="ArgumentException"><paramref name="owner"/> 已失效、即将删除或不在同一棵场景树。</exception>
    /// <exception cref="InvalidOperationException">不在 Godot 主线程，或控制器未处于活动状态。</exception>
    public IDisposable Acquire(Node? owner = null)
    {
        VerifyMainThread();
        SceneTree tree = _tree ?? throw new InvalidOperationException("暂停控制器已退出场景树。");
        if (IsQueuedForDeletion())
            throw new InvalidOperationException("暂停控制器即将退出场景树。");
        if (owner is not null && (!IsInstanceValid(owner) || !owner.IsInsideTree() ||
            owner.GetTree() != tree || owner.IsQueuedForDeletion()))
            throw new ArgumentException("暂停 Owner 必须是位于同一场景树内的有效节点。", nameof(owner));

        bool first = _leases.Count == 0;
        var lease = new PauseLease(this, owner);
        _leases.Add(lease);
        if (first)
        {
            _wasPaused = tree.Paused;
            tree.Paused = true;
        }

        return lease;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        SceneTree? tree = _tree;
        _tree = null;
        if (tree is null || _leases.Count == 0)
            return;

        foreach (PauseLease lease in _leases)
            lease.Detach();
        _leases.Clear();
        tree.Paused = _wasPaused;
    }

    private void Release(PauseLease lease)
    {
        lease.Detach();
        _leases.Remove(lease);
        if (_leases.Count == 0 && _tree is { } tree)
            tree.Paused = _wasPaused;
    }

    private static void VerifyMainThread()
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("暂停控制器只允许在 Godot 主线程使用。");
    }

    private sealed class PauseLease : IDisposable
    {
        private ScenePauseController? _controller;
        private Node? _owner;

        internal PauseLease(ScenePauseController controller, Node? owner)
        {
            _controller = controller;
            _owner = owner;
            if (owner is not null)
                owner.TreeExiting += Dispose;
        }

        public void Dispose()
        {
            if (_controller is not { } controller)
                return;

            VerifyMainThread();
            controller.Release(this);
        }

        internal void Detach()
        {
            if (IsInstanceValid(_owner))
                _owner!.TreeExiting -= Dispose;
            _owner = null;
            _controller = null;
        }
    }
}
