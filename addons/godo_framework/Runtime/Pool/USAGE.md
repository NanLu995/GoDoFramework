# NodePool 使用指南

## 定位与优势

`NodePool<T>` 复用由 `PackedScene` 实例化的 Godot Node，减少子弹、特效等高频对象反复 Instantiate/QueueFree 的成本。空闲节点保持在场景树外；Acquire 时加入指定父节点，Release 时移出并缓存。

池只负责实例所有权和生命周期，不猜测业务字段如何重置。只有性能测量或明确高频创建场景证明需要时才使用池。

## 定义可池化节点

```csharp
public partial class Projectile : Node2D, IPoolable
{
    public void OnAcquire()
    {
        Visible = true;
        SetProcess(true);
    }

    public void OnRelease()
    {
        SetProcess(false);
        Visible = false;
    }
}
```

Godot `_Ready()` 默认不会因复用再次调用；每次激活和清理必须放在 `OnAcquire/OnRelease`。

## 创建与使用

```csharp
PackedScene projectileScene = ResourceHub.Load<PackedScene>(projectileKey);
using var pool = new NodePool<Projectile>(
    projectileScene,
    initialSize: 20,
    idleCapacity: 100);

Projectile projectile = pool.Acquire(projectileRoot);

// 使用结束后归还，不要 QueueFree。
bool released = pool.Release(projectile);
```

- `initialSize` 是创建池时预热的空闲数量，不能大于 `idleCapacity`。
- `idleCapacity` 只限制空闲缓存，不限制同时活动数量；超出的归还节点会释放。
- PackedScene 根节点必须兼容 `T`，否则实例化会失败。

## 生命周期与失败语义

- Pool 拥有它创建的所有节点；外部禁止直接 QueueFree 活动节点。
- `OnAcquire` 成功返回并通过有效性检查后，才登记活动节点。回调内对当前节点调用 `Release` 会返回 false 并报告警告。
- 如 `OnAcquire` 回调关闭了池，当前节点会清理，`Acquire` 抛出 `ObjectDisposedException`。`OnRelease` 回调关闭池时，当前节点清理后直接释放。
- 重复 Release 或释放非本池节点返回 false，并通过 ErrorHub 警告。
- `OnAcquire` 失败会回滚并释放该节点，再抛出 `InvalidOperationException`。
- `OnRelease` 失败仍会移除并释放节点，再抛出 `InvalidOperationException`，不会把脏节点放回池。
- `Clear()` 只释放空闲节点，不影响活动节点。
- `Dispose()` 会先关闭 Pool，再清理空闲节点，并对仍活动节点执行尽力 OnRelease 后强制释放；回调不能在关闭过程中重新 Acquire，重复 Dispose 安全。

## 线程与性能

- 构造、预热及所有操作只能在 Godot 主线程调用。
- 预热会立即实例化节点，避免首轮峰值，但会增加启动时间和常驻对象数量。
- Release 后节点离开场景树，依赖 `_ExitTree()` 的逻辑会执行；复用时也会再次 `_EnterTree()`。
- Pool 不支持多线程、纯 C# 对象、自动字段重置或复杂淘汰策略。
- 仅 Debug 构建会以弱引用登记仍存活的 Pool，供 GoDo Debugger 的 `运行时 / Pool` 页面按需读取类型、空闲数、活动数和空闲容量，并最多列出 64 个活动租借的节点身份、当前父节点路径、状态和单调时钟存活时间。租借明细复用 Pool 已持有的活动节点，不采集调用栈、不保留历史，节点名称和路径限制为 256 字符；Release 不包含登记、时间戳、快照或额外运行时分配。`Release()` 后节点立即从明细移除，`Dispose()` 后 Pool 立即从页面移除。

## 自动回归验证

`Verification/Automated/NodePoolRegression.tscn` 使用最小 PackedScene 和 IPoolable 测试节点，验证预热、Acquire/Release 与实例复用、空闲容量、重复和外部节点拒绝、Clear、Dispose 强制清理、Debug 活动租借上限/路径/状态/移除，以及跨线程、回调异常和关闭重入等失败路径。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/NodePoolRegression.tscn
```

当前 runner 在 Godot Mono Headless Debug 完成 16/16 项，Windows 托管导出完成 14/14 项。成功退出码为 0，失败退出码为 1。新增用例覆盖激活期间提前归还、连续租借身份隔离，以及回调内关闭后的清理。

## 常见误用

| 应该 | 避免 |
|---|---|
| 在 OnAcquire/OnRelease 重置全部可变状态 | 指望 `_Ready()` 每次复用执行 |
| 通过原 Pool Release | 对活动节点直接 QueueFree |
| 按测量设置合理预热和容量 | 为所有一次性节点建立对象池 |
| Dispose 长期池 | 丢失 Pool 引用却保留活动节点 |
