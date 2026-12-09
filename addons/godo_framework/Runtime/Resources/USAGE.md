# ResourceHub 使用指南

## 定位与优势

ResourceHub 是 Scene、Audio、UI、Config 等模块共享的 Godot Resource 加载入口。它统一 `ResourceKey`、类型检查、线程化加载、进度、并发请求合并与主线程完成语义。公开加载方法使用 Godot 的 `CacheMode.Reuse`。ConfigHub 重读候选通过内部同步入口使用 `CacheMode.IgnoreDeep`，沿用资源验证和同键异步冲突检查。ResourceHub 不建立第二套缓存。

使用前必须由 `GoDoRuntime.tscn` Autoload 完成初始化；所有公共 API 只能从 Godot 主线程调用。

## ResourceKey

```csharp
ResourceKey key = ResourceKey.Create("res://Scenes/Level01.tscn");
ResourceKey stableKey = ResourceKey.FromUid("uid://c8k2n4m8xj3fa");
```

ResourceKey 支持两类定位串：

- `res://`：具体文件的规范化 Godot 资源路径。会拒绝相对路径、目录、`//`、`.`、`..`、结尾斜杠、`user://` 和远程 URL。
- `uid://`：Godot 4.x Resource UID。UID 是不透明标识符，只校验前缀和非空 payload，不按路径规则规范化，也不在创建时检查资源是否存在。

`ResourceKey.IsUid` 可用于诊断日志或分支处理。`ResourceKey.FromPath(...)` 和 `ResourceKey.FromUid(...)` 是 `Create(...)` 的表意化别名。

如果手头只有 `res://` 路径，可以尝试解析为 UID：

```csharp
ResourceKey key = ResourceKey.ResolveUid("res://Scenes/Level01.tscn");
```

`ResolveUid` 使用 Godot 的资源 UID 表；找不到 UID 时会回退为原始 `res://` 路径键。

## ResourceManifest 与 ResourceRegistry

ResourceManifest 是可在 Godot 编辑器中维护的 Resource，用来记录业务语义 ID 到资源定位串的映射：

```text
ui/main_menu -> uid://...
item/sword_iron -> res://Items/SwordIron.tres
```

ResourceRegistry 是运行时映射表。业务代码通过语义 ID 获取 ResourceKey，再交给 ResourceHub 加载：

```csharp
ResourceManifest manifest =
    ResourceLoader.Load<ResourceManifest>("res://Data/ResourceManifest.tres");

ResourceRegistry.Load(manifest);

Texture2D icon = ResourceHub.Load<Texture2D>(
    ResourceRegistry.GetKey("ui/icon_close"));
```

语义：

- `Load(manifest)` 会清空旧表并加载单个清单。
- `LoadMerge(manifests)` 会清空旧表并按顺序合并多个清单。
- 重复 ID 以后者覆盖前者，并输出 Godot warning。
- 空 ID 和 null 记录会跳过并输出 warning。
- `GetKey(id)` 在未加载或找不到 ID 时抛出异常。
- `TryGetKey(id, out key)` 在未加载或找不到 ID 时返回 false。

ResourceRegistry 只负责语义 ID 到 ResourceKey 的获取，不负责自动扫描目录、生成 Manifest、远程下载或热更新。

## 同步加载

```csharp
try
{
    PackedScene scene = ResourceHub.Load<PackedScene>(key);
}
catch (ResourceLoadException exception)
{
    ErrorHub.Report(exception, "LevelLoader", context: key.Value);
}
```

资源不存在、加载失败或实际类型不兼容时抛出 `ResourceLoadException`，不返回 null。ResourceHub 不会先 Report 再 throw；最了解业务上下文的上层只上报一次。

## 异步加载与进度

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

private void OnProgressChanged(float progress)
{
    GD.Print($"{progress:P0}");
}
```

`Status` 为 `Loading`、`Completed` 或 `Failed`，`Progress` 范围为 0–1。进度和 Completion 都由 GoDoRuntime 每帧轮询并在 Godot 主线程触发；进度监听者异常会交给 ErrorHub，不阻断加载。

调用方需要取消自己的等待时，从主线程使用 `await operation.WaitAsync(cancellationToken)`。取消时以携带该令牌的 `OperationCanceledException` 结束本次等待，即使调用时资源已完成。其他等待者和 Godot 底层加载继续执行。若当前调用方订阅了进度，在 `finally` 中解绑。完全等待共享结果时可继续使用 `Completion`。

## 并发与 Shutdown

- 同一 ResourceKey、同一类型的并发请求返回同一个操作实例。
- 同一路径按不同类型并发请求会明确失败。
- 异步加载期间不能对同一路径执行同步加载。
- 完成或失败的操作会先从 ResourceHub 活动表移除，再发布 `Completion`；因此 `await` 恢复后立即请求同一资源会创建新操作，并继续复用 Godot 缓存。
- Shutdown 先清空活动表，再使等待方收到 `OperationCanceledException`；操作状态为 `Failed`，Godot 已启动的底层加载可能继续完成。

## 缓存、生命周期与性能

- ResourceHub 不维护引用计数、强引用 LRU 或递归释放。
- 调用方只在实际需要期间持有 Resource 引用。
- 每个异步操作复用进度数组，Update 复用缓冲列表；不要自行重复轮询 Godot API。
- `ActiveOperationCount` 只表示 ResourceHub 当前活动请求，不代表 Godot 全局缓存数量。
- 主线程和初始化检查通过后才更新 Debug 诊断统计；错误线程调用会被拒绝且不污染历史。
- Debug 快照按唯一异步加载操作记录从首次请求开始的单调存活时间；同 Key、同类型的后续合并不会重置起点。该时间不表示 Resource 的引用寿命，也不能用于判断加载完成后谁仍持有资源。开始时间和快照字段仅存在于 Debug 构建。

## 自动回归验证

CoreProbe 可在普通 .NET 下验证资源键的规范化与拒绝、映射覆盖和告警顺序，以及失败加载后的可查询状态。Godot 场景回归继续覆盖 UID 查询和 Resource Manifest 的适配行为。

`Verification/Automated/ResourceKeyRegression.tscn` 验证合法路径规范化、空白与非法前缀拒绝、非规范路径、父目录跳转、区分大小写的相等性、默认值、哈希集合、`uid://` 创建与空 UID 拒绝，以及 UID 反查失败时的路径回退。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/ResourceKeyRegression.tscn
```

成功退出码为 0，失败退出码为 1。

`Verification/Automated/ResourceRegistryRegression.tscn` 验证未加载状态、清单加载、获取成功、获取失败、`TryGetKey`、重复 ID 覆盖、合并加载和清空语义。

`Verification/Automated/ResourceHubRegression.tscn` 复用现有强类型 `.tres`，验证同步加载、无效与缺失资源、同步类型不匹配、异步请求合并且不重置诊断存活时间、同路径类型冲突、异步期间同步冲突、进度监听者异常隔离、独立取消、全部等待取消后的失败重试、完成发布前清理活动表、错误线程不污染诊断，以及 Shutdown 取消、底层请求收尾和重新初始化。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/ResourceHubRegression.tscn
```

ResourceHub runner 已通过编译和 Godot Mono Headless Debug 11/11 项验证。成功退出码为 0，失败退出码为 1。

## 不负责的能力

远程下载、PCK/DLC、热更新、目录批量加载、手动 Unload、下载重试和高级缓存策略属于独立未来扩展，不应混入 ResourceHub 核心。

## 常见误用

| 应该 | 避免 |
|---|---|
| 上层捕获并补充业务上下文 | ResourceHub 和上层重复上报 |
| 具名方法订阅并在 finally 解绑进度 | 匿名 lambda 永久留在操作上 |
| `await operation.Completion` | 阻塞 `.Wait()` 或 `.Result` |
| 使用 ResourceKey | 在模块中散落 ResourceLoader 和字符串路径 |
