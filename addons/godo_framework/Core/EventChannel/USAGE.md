# EventChannel 使用指南

## 定位与优势

EventChannel 是 Godot 主线程内的类型安全一对多通知机制，适合发送“某件事已经发生”的消息。事件使用 `struct + IEventMessage`，支持优先级、一次性监听、派发期间安全增删、同类型重入、监听者异常隔离，以及 Node/纯 C# 对象两种生命周期管理。

它不应替代所有方法调用：需要立即返回结果时直接调用接口；父子节点的局部通知优先考虑 Godot Signal；只有需要一对多广播或解耦观察者时使用 EventChannel。

## 快速上手

`IEventMessage` 只是 EventChannel 的公共底层契约。具体游戏可以在业务命名空间中定义自己的分组接口，再让玩法事件实现它：

```csharp
public interface IGameEvent : IEventMessage { }

public readonly struct PlayerDiedEvent : IGameEvent
{
    public int PlayerId { get; init; }
    public Vector2 Position { get; init; }
}
```

GoDo 框架内部事件实现 internal `IFrameworkEvent`。框架未来拆成独立程序集后，外部业务无法实现该接口；当前 GoDo 与业务脚本仍在同一程序集，因此这是一条可检查的架构约定，而不是安全边界。框架内部事件优先放在所属模块旁；只有少量跨 Core 的稳定事件才集中维护，不建立一个不断膨胀的全局事件文件。

Node 中优先使用 `Bind`，节点退出树时自动解绑：

```csharp
public partial class GameHud : Control
{
    public override void _Ready()
    {
        EventChannel.Bind<PlayerDiedEvent>(this, OnPlayerDied, priority: -10);
    }

    private void OnPlayerDied(PlayerDiedEvent evt)
    {
        GD.Print($"Player {evt.PlayerId} died at {evt.Position}");
    }
}

EventChannel.Emit(new PlayerDiedEvent
{
    PlayerId = 1,
    Position = Vector2.Zero,
});
```

`Bind` 的 Node 必须已经进入场景树；未入树节点不会注册监听。

## 纯 C# 对象与临时监听

纯 C# 对象用 `EventScope` 批量管理，并在自身生命周期结束时 `Dispose`：

```csharp
public sealed class SessionObserver : IDisposable
{
    private readonly EventScope _events = new();

    public SessionObserver()
    {
        _events
            .On<PlayerDiedEvent>(OnPlayerDied)
            .Once<GameStartedEvent>(OnFirstGameStarted);
    }

    public void Dispose() => _events.Dispose();

    private void OnPlayerDied(PlayerDiedEvent evt) { }
    private void OnFirstGameStarted(GameStartedEvent evt) { }
}
```

直接使用 `On` 时必须保存具名方法并对称 `Off`；不要用无法解绑的匿名 lambda。
`Once` 会在调用回调前标记移除，因此同类型事件重入或回调抛出异常都不会再次执行；它不会自动跟随任意 Node，事件可能永远不发生时，应交给 `EventScope` 管理，或在所有者退出时手动 `Off`。

## API 与派发语义

| API | 用途 |
|---|---|
| `On<T>(handler, priority)` | 持续监听，需手动解绑 |
| `Once<T>(handler)` | 成功派发一次后自动移除；未触发前仍需管理生命周期 |
| `Off<T>(handler)` | 移除指定监听 |
| `Bind<T>(node, handler, priority)` | 跟随 Node 退出树自动解绑 |
| `Emit<T>(evt)` | 同步派发携带数据的事件 |
| `Emit<T>()` | 同步派发不携带数据的事件 |
| `EventScope` | 管理纯 C# 对象的多项订阅 |

无数据事件可使用 `Emit<T>()`；携带数据的事件仍应显式构造事件值后传给 `Emit<T>(evt)`。

- `priority` 越小越先执行；相同优先级保持注册顺序。
- 派发是同步的；`Emit` 返回时本轮监听已经执行完成。
- 派发期间新增的监听会延迟到最外层派发结束后生效；`Off` 会立即跳过本轮尚未执行的目标回调，底层列表变更仍延迟提交。
- 单个监听者抛出异常会交给 ErrorHub，不阻断后续监听者。
- 相同委托不能重复注册；不要依赖重复注册制造多次回调。

## 线程与性能

- 等待 GoDoRuntime 记录主线程后，在该线程派发、注册、解绑和查询诊断。Debug 和 Release 都会以 `InvalidOperationException` 拒绝后台调用，拒绝时不会触碰 Godot 节点、订阅表或回调。后台任务应先返回主线程，再发布事件。
- 手动解绑和 `EventScope.Dispose()` 应在 Runtime 停止前完成。后台释放作用域被拒绝后，仍可在主线程正常释放。`Bind` 绑定的节点在 Runtime 停止后退树时仍会自动解绑。
- `struct` 事件避免事件对象的堆分配，但监听委托和首次容器扩容仍可能分配。
- 不要用 EventChannel 传递超大结构体；必要时传递轻量标识或稳定引用。
- Debug 可用 `GetListenerCount<T>()` 和 `DumpRegistry()`；Release 不应依赖这些诊断结果。

## Debugger 事件诊断

Debug 构建的 Debugger `框架 / Events` 页面可在选中事件后显示最多 64 个当前监听来源，包括回调类型与方法、`On` / `Once` / `Bind` / `EventScope` 注册方式、Owner、优先级和已注册时长。`Bind` 会显示 Node 名称、实例 ID，并在 Tooltip 中提供路径；普通实例委托显示目标类型，静态回调明确标为静态。

来源信息只保存有界文本、实例 ID 与单调时间戳，不保存调用栈，也不会额外持有回调目标或 Node。`Off`、`Once` 成功派发、Node 退出树和 `EventScope.Dispose()` 都会立即从来源快照移除对应监听。该能力只用于定位忘记解绑、Owner 不符合预期或优先级错误，不构成事件触发历史，Release 不包含这些元数据和快照入口。

Events 页还能在 Debug 主线程上手动开始一次发布采集。每次完成的派发按实际执行结果累计发布、无回调、成功回调和失败回调。一次发布可对应多个回调，同类型重入按独立发布计算。`Once` 跳过的回调不计入成功或失败。停止时保留结果，尚未完成的派发不再写入已停止的采集。每次采集最多记录 64 种类型，超出容量的发布累计到省略数。

采集默认关闭，启动时一次性分配有界计数表。采集不持有消息、回调或异常对象，派发不增加采集相关的锁或每次分配。Release 不编译采集实现。实际性能取决于回调和现有日志开销。

## 自动回归验证

CoreProbe 可独立验证纯 .NET 的优先级和解除监听。`Bind(Node, …)` 的退树自动解绑继续由 Godot 场景回归验证。

`Verification/Automated/EventChannelRegression.tscn` 覆盖优先级与稳定顺序、重复监听去重、Once 重入、派发期间增删、嵌套派发的延迟提交、监听者异常隔离、EventScope 释放后拒绝注册、树外 Bind 拒绝注册、重复 Bind、Node 生命周期解绑，以及 Debug 监听来源分类、Owner 信息、移除时机和 64 条上限。线程回归同时验证后台操作失败后订阅表和作用域仍可正常使用，以及 Runtime 停止后 Node 退树仍能解绑。

发布采集回归覆盖无监听、`Once` 重入、抛异常后的继续派发、派发期间停止、停止后冻结和容量上限。

先完成 C# 编译，再设置 `GODOT_PATH` 指向项目声明版本的 Godot Mono Console：

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/EventChannelRegression.tscn
```

全部通过时进程退出码为 0；任一断言失败时退出码为 1。

## 常见误用

| 应该 | 避免 |
|---|---|
| Node 使用 `Bind` | Node 使用 `On` 后忘记 `Off` |
| 纯 C# 对象持有并释放 `EventScope` | 创建临时 Scope 后立即丢失引用 |
| 事件表达已经发生的事实 | 用事件隐藏必须返回结果的请求 |
| 使用具名回调 | 使用无法对称解绑的匿名 lambda |
| 业务层自定义 `IGameEvent : IEventMessage` | 把业务分组接口误当成框架公共契约 |
| 业务事件留在业务命名空间 | 把 Player、Enemy 等玩法概念放入 `GoDo.*` |
