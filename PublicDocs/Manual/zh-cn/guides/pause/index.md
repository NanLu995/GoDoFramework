# 协调多个全局暂停请求

暂停菜单、结算页和调试工具可能同时需要暂停游戏。让每个入口各持有一个令牌。关闭一个界面只释放自己的请求，最后一个请求结束时恢复原有状态。

## 安装并持有暂停

在游戏启动时，等场景树根节点可以添加子节点后安装控制器。由需要暂停的菜单和流程共用这个实例。

```csharp
ScenePauseController pauses = ScenePauseController.Install(GetTree());

IDisposable menuPause = pauses.Acquire();
IDisposable resultPause = pauses.Acquire();

menuPause.Dispose();
resultPause.Dispose();
```

释放 `menuPause` 后仍保持暂停。释放 `resultPause` 时恢复首次获取前的状态。如果首次获取前已经暂停，场景树会保持暂停。把 `pauses.Acquire(this)` 用在有对应场景 Node 的地方，Node 退树时会自动释放。随流程持有时，可以在流程清理中调用 `Dispose()`。

暂停期间若还要操作菜单，确保菜单能在场景树暂停时接收输入。连接超时或 UI 等待若要继续，可使用 Scheduler 的 `RealTime`。

## 排查暂停未恢复

- 检查是否还有其他界面或流程持有令牌，或首次获取前场景树已经暂停。
- 持有令牌期间，把对 `SceneTree.Paused` 的直接赋值改成获取和释放令牌，避免覆盖其他系统的请求。
- 在 Godot 主线程安装控制器、获取令牌并释放活动令牌。

详见 <xref:GoDo.ScenePauseController>。
