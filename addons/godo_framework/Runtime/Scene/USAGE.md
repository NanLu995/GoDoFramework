# SceneService 使用指南

## 定位与优势

SceneService 管理主内容场景的异步加载与替换。它复用 ResourceHub 的类型检查、并发合并与主线程完成语义，并通过 `ISceneService` 注册到 Services，业务层不需要查找 Autoload 节点。

首版只管理一个 `SceneTree.CurrentScene`：不负责 UI 弹窗、返回栈、暂停菜单、过渡动画或统一错误场景。

## 快速上手

```csharp
ResourceKey levelKey = ResourceKey.Create("res://Scenes/Level01.tscn");
ISceneService scenes = Services.Get<ISceneService>();

try
{
    Node level = await scenes.ChangeAsync(levelKey);
}
catch (SceneChangeException exception)
{
    ErrorHub.Report(exception, "GameFlow", context: levelKey.Value);
}
```

加载、类型检查、实例化或挂载失败时抛出 `SceneChangeException`，`Key` 保存目标 ResourceKey，`Phase` 标识 `Loading`、`Instantiating` 或 `Committing`。兼容旧构造函数产生 `Unknown`。失败发生在切换提交前时，旧场景保持不变。

## 状态与进度

```csharp
ISceneService scenes = Services.Get<ISceneService>();

if (scenes.IsChanging)
    loadingBar.Value = scenes.Progress * 100.0;
```

`Progress` 范围为 0–1。首版提供轮询属性，不提供独立进度信号；UI 可在自身 Process 中读取，但不要在每帧重复调用 `ChangeAsync`。成功后进度保持 1，加载、实例化、挂载失败或生命周期取消后复位为 0。

## 切换语义

- 同一时间只允许一个切换请求；第二个请求抛出 `InvalidOperationException`。
- PackedScene 完整加载并成功实例化后加入 SceneTree。目标在挂载后仍须有效、直接位于根节点下且未排队释放，才能设为 CurrentScene。
- 提交成功后旧场景 QueueFree，在帧末释放；不要在 await 返回后继续访问旧场景。
- SceneService 离树或重新入树会立即结束尚未提交的切换等待，并以直接包含 `OperationCanceledException` 的 `SceneChangeException` 失败。
- 赋值给 CurrentScene 前会在挂载回调返回后再次检查调用方取消。取消时释放候选节点，保留旧场景和原始令牌。同一资源的其他等待者可以继续等待。
- 挂载后目标无效时以 `SceneChangePhase.Committing` 失败并清理候选节点。提交前失败或取消时不会广播成功事件。
- SceneService 的等待取消不会取消 ResourceHub 可能被其他调用方共享的底层加载；该加载仍可在后台完成并由 ResourceHub 清理。
- SceneService 必须作为 CurrentScene 之外的长期节点存在；当前由 GoDoRuntime Autoload 持有。

## 生命周期与线程

- 只能在 Godot 主线程调用。
- 必须启用 `GoDoRuntime.tscn` Autoload，使 ResourceHub、Services 和 SceneService 按顺序初始化。
- 不要在业务场景中再创建第二个 SceneService，也不要重复初始化框架。
- SceneService 的失败异常由业务流程边界捕获并补充上下文，模块内部不重复 ErrorHub.Report。
- Debug 快照在切换期间使用单调时钟报告从当前请求开始的耗时，切换结束后当前耗时立即归零；最近耗时继续保留最近一次成功、失败或取消请求的总耗时。起始时间和快照字段只存在于 Debug 构建，不进入 Release。

## 自动回归验证

`Verification/Automated/SceneServiceRegression.tscn` 验证资源失败保留旧场景、并发拒绝、成功提交、离树立即取消、重新入树恢复、挂载期调用方取消、目标在 `_Ready()` 中排队释放、失败后再次切换、结构化失败阶段，以及当前切换耗时增长和结束清理。挂载后拒绝提交的用例还验证帧末目标释放、旧场景仍有效、未广播成功。测试目标场景位于 `Verification/Automated/`。

## 常见误用

| 应该 | 避免 |
|---|---|
| 使用 ResourceKey 表达目标场景 | 在业务代码中散落 ChangeSceneToFile 字符串 |
| await 完成并处理 SceneChangeException | fire-and-forget 后丢失异常 |
| Loading UI 轮询 IsChanging/Progress | 切换期间再次发起 ChangeAsync |
| 把 UI 栈交给 UI 模块 | 用主场景切换实现弹窗和暂停菜单 |
| await 后只使用返回的新场景 | 继续访问已 QueueFree 的旧场景 |
