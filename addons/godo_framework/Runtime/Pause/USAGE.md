# ScenePauseController 使用指南

## 定位

协调同一 Godot 场景树的全局暂停。菜单、结算和调试工具可以独立持有暂停，直到最后一方释放才恢复首次请求前的状态。音频、动画或玩法局部暂停应使用对应子系统的控制入口。

## 上手

```csharp
// 在业务启动中调用。保留实例并交给需要暂停的调用方。
ScenePauseController pauses = ScenePauseController.Install(GetTree());

// 由仍在树中的菜单持有，关闭时释放。若先退树，也会自动归还。
IDisposable menuPause = pauses.Acquire(this);
// 菜单关闭时
menuPause.Dispose();
```

暂停期间仍要接收输入的 UI 需配置为在暂停时处理。Scheduler 中使用 `RealTime` 的工作仍继续，`GameTime` 和 `UnscaledGameTime` 暂停推进。

## Public API 与生命周期

| 成员 | 行为 |
| --- | --- |
| `ScenePauseController.Install(SceneTree tree)` | 显式在根节点下安装，重复调用返回同一活动实例。组件可跨主场景切换。业务启动时若根节点正在添加子节点，等到下一帧再安装。 |
| `Acquire(Node? owner = null)` | 返回 `IDisposable` 令牌。Owner 可选，必须有效、同树且未排队删除。先退树时自动释放。省略时由调用方在结束时释放。 |
| `Dispose()`（令牌） | 可不按获取顺序释放。重复或释放已失效的令牌没有副作用。 |

- 安装、获取及释放活动令牌都在 Godot 主线程执行。组件退出场景树时解除所有监听、使旧令牌失效，并在有活动请求时还原首次请求前的状态。
- 空场景树抛 `ArgumentNullException`。已失效的场景树、不可用的根或无效 Owner 抛 `ArgumentException`。线程错误、同名冲突、控制器已经退出或排队退出时抛 `InvalidOperationException`。
- 持有令牌期间，所有全局暂停请求应使用同一控制器。直接写 `SceneTree.Paused` 会绕过所有权约定。组件由业务显式安装，未注册至 Services，也无需额外 Autoload。

## 性能与验证

每次获取分配一个令牌，有 Owner 时挂接一个退树监听，释放时解除。没有 Process 或 PhysicsProcess，首次获取及最后释放才设置场景树状态。整体退出逐个清理仍持有的令牌。引擎自身的全局暂停传播成本尚未单独测量。

`SchedulerRuntimeRegression` 覆盖安装幂等、Owner 校验、退树和控制器退出、主线程约束、旧令牌隔离以及实时、游戏和非缩放时钟。`Demo3DFlowRegression` 覆盖菜单、调试面板的重叠暂停、原有暂停恢复、重复释放，以及进入结算和重新开始。鼠标、键盘和手柄的实际交互应在 Godot 中复核。
