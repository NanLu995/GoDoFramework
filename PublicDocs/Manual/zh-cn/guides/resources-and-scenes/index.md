# 管理资源清单、异步加载与场景切换

ResourceHub 是框架统一的 Godot Resource 加载入口；SceneService 在它之上加载并替换主内容场景。业务代码使用 `ResourceKey` 或资源清单中的语义 ID，不直接散落 `ResourceLoader` 和路径字符串。

## 1. 选择路径、UID 或语义 ID

直接路径适合局部且稳定的资源：

```csharp
ResourceKey key = ResourceKey.FromPath("res://Scenes/Gameplay.tscn");
```

UID 在文件移动后更稳定：

```csharp
ResourceKey key = ResourceKey.ResolveUid("res://Scenes/Gameplay.tscn");
```

`ResolveUid` 能解析时返回 `uid://`，否则保留原始 `res://`。不要手写 UID；由 Godot 生成和维护。

大型项目推荐让业务代码使用语义 ID：

```text
scene/gameplay -> uid://...
ui/icon_close  -> uid://...
audio/bgm_menu -> uid://...
```

语义 ID 与文件位置解耦，也便于按游戏包或功能模块拆分清单。

## 2. 创建和维护 ResourceManifest

启用 GoDo Framework 编辑器插件后，从顶部菜单打开统一窗口，再进入“资源 → 资源清单”。页面会直接列出项目内现有清单；没有清单时可直接创建。选中清单进入管理窗口后，可以添加项目资源、编辑 ID、将路径转换为 UID、删除映射或执行只读校验；刷新、创建和切换清单都在主页完成。管理表格使用 `Id / Locator / UID Status`，写入后会重新读取磁盘内容，避免把尚未持久化的条目显示为成功。

添加资源时，工具默认用去掉 `res://` 和扩展名的路径作为 ID。提交前将重要条目改为稳定业务语义，例如 `ui/icon_close`。删除映射不会删除实际资源文件。

添加资源和生成缺失 UID 都需要确认后才会写入；校验操作不会修复或修改文件。

## 3. 在启动阶段加载注册表

```csharp
ResourceManifest manifest =
    ResourceLoader.Load<ResourceManifest>("res://Data/ResourceManifest.tres");

ResourceRegistry.Load(manifest);
```

多个清单按顺序合并：

```csharp
ResourceRegistry.LoadMerge(new[]
{
    coreManifest,
    gameplayManifest,
    platformOverrideManifest,
});
```

后面的重复 ID 覆盖前面的值并产生 Warning，适合明确的覆盖层。空 ID 和 null 条目会被跳过。加载顺序应集中在 Boot，而不是由各场景争抢全局注册表。

业务代码解析后加载：

```csharp
ResourceKey iconKey = ResourceRegistry.GetKey("ui/icon_close");
Texture2D icon = ResourceHub.Load<Texture2D>(iconKey);
```

必需资源使用 `GetKey`；真正允许缺失的可选资源使用 `TryGetKey`。

## 4. 同步与异步加载

小型、启动前必需资源可同步加载：

```csharp
PackedScene scene = ResourceHub.Load<PackedScene>(key);
```

大型资源或需要加载 UI 时使用异步操作：

```csharp
ResourceLoadOperation<PackedScene> operation =
    ResourceHub.LoadAsync<PackedScene>(key);

operation.ProgressChanged += OnProgressChanged;
try
{
    PackedScene scene = await operation.Completion;
}
finally
{
    operation.ProgressChanged -= OnProgressChanged;
}
```

进度范围为 0–1，并在 Godot 主线程触发。使用具名方法并在 `finally` 解绑；不要 `.Wait()`、`.Result` 或自行轮询 Godot threaded API。

同一个 Key 和类型的并发异步请求共享同一个操作。异步期间对同一路径同步加载，或按另一种类型加载，会明确失败。操作会先从活动表移除，再恢复 `await` 后面的代码；因此完成后立即加载同一资源会得到新操作，并继续使用 Godot 自身缓存。

如果玩家可以离开当前界面，使用 `await operation.WaitAsync(cancellationToken)` 结束该界面自己的等待。取消时会抛出 `OperationCanceledException`，同一资源的其他等待者仍可继续。若界面注册了进度回调，在 `finally` 中解除订阅。

## 5. 切换主内容场景

```csharp
ISceneService scenes = Services.Get<ISceneService>();
ResourceKey gameplay = ResourceRegistry.GetKey("scene/gameplay");

try
{
    Node newScene = await scenes.ChangeAsync(gameplay);
}
catch (SceneChangeException exception)
{
    ErrorHub.Report(exception, "Game.Procedure", context: gameplay.Value);
    ShowSceneLoadFailure();
}
```

SceneService 先加载、检查并实例化 PackedScene，再挂入 SceneTree。目标在 `_Ready()` 等挂载回调返回后仍有效、未排队释放且位于根节点下，才可以成为 `CurrentScene`。挂载时失效会在 `Committing` 阶段失败，旧场景继续运行。

`SceneChangeException.Phase` 区分 Loading、Instantiating 和 Committing。加载失败通常可重试或换资源；实例化与提交失败更可能表示场景内容或节点生命周期错误。诊断与恢复逻辑应读取该枚举，不要解析异常消息。

成功提交后旧场景会 `QueueFree()` 并在帧末释放。`await` 返回后只使用返回的新场景，不再访问旧场景节点。

## 6. 显示加载进度

SceneService 当前提供轮询属性：

```csharp
public override void _Process(double delta)
{
    if (_scenes?.IsChanging == true)
        _progressBar.Value = _scenes.Progress * 100.0;
}
```

加载 UI 应由长期 UI 层或 GoDoRuntime 之外仍存活的界面承载，不能放在即将被替换的旧主场景中。切换完成后隐藏或关闭加载页面。

同一时间只允许一项场景切换；第二次 `ChangeAsync` 抛出 `InvalidOperationException`。由 Procedure 集中协调，禁用重复点击，不要用 fire-and-forget 丢失异常。

成功后 `Progress` 保持 1；加载、实例化、挂载失败或生命周期取消后复位为 0。

## 7. 失败、取消与关闭

- 资源缺失、类型错误或加载失败：`ResourceLoadException`。
- 场景加载、实例化或挂载失败：`SceneChangeException`，其中保存目标 Key。
- 调用方取消 `CancellationToken` 时，包括目标在 `_Ready()` 中触发取消的情况，框架会在写入 `CurrentScene` 前检查取消。此时直接抛出带原令牌的 `OperationCanceledException`，并保留旧场景。
- SceneService 离树或框架关闭：未提交切换立即以直接包含 `OperationCanceledException` 的 SceneChangeException 结束；ResourceHub 的共享底层加载可能继续完成。
- ResourceHub 关闭：未完成操作的等待方收到 `OperationCanceledException`；Godot 底层加载可能继续结束。

模块不会先上报再抛出。由 Procedure 或启动边界补充业务上下文并记录一次。

## 8. 缓存和生命周期

ResourceHub 继续使用 Godot `CacheMode.Reuse`，不维护第二套 LRU、引用计数或手动 Unload。调用方只在需要期间持有 Resource 引用。

不要在 `_Process()` 中重复加载资源，也不要为“清缓存”随意释放仍被场景、材质或脚本引用的 Resource。远程下载、PCK/DLC、热更新、目录批量加载和高级缓存不属于当前能力。

## 常见错误

- Registry 尚未加载：Boot 没有先加载 Manifest。
- 移动文件后路径失效：使用 UID 或通过管理工具更新 Locator。
- 同一资源出现不同结果：按不同泛型类型并发请求，修正调用方类型。
- 加载进度 UI 随旧场景消失：把它放到长期 UI 层。
- 连续点击触发第二次切换：由 Procedure 串行化并锁定入口。
- 切换成功后访问旧节点崩溃：旧场景已进入 QueueFree 生命周期。
- 捕获后出现两条日志：底层和上层重复上报，只保留业务边界的一次。
- 希望 ResourceHub 卸载或热更新：这些能力尚未提供。

精确接口可查询 <xref:GoDo.ResourceKey>、<xref:GoDo.ResourceRegistry>、<xref:GoDo.ResourceHub>、<xref:GoDo.ResourceLoadOperation%601>、<xref:GoDo.ISceneService> 和 <xref:GoDo.SceneChangeException>。
