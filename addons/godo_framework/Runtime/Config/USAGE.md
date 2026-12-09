# Config 使用指南

## 定位与边界

Config 为 Godot `Resource` 配置资产补充统一内容校验与只读键索引。资源定位、类型检查和 Godot 缓存仍由 ResourceHub 负责；Config 不建立第二套缓存，也不接入 GoDoRuntime 或 Services。

配置支持手动重读单个资产。CSV/JSON 导入、目录扫描、自动监听、自动代码生成、远程配置和编辑器导入器属于其他工具或扩展。

## 定义配置资源

```csharp
[GlobalClass]
public sealed partial class EnemyCatalog : Resource, IConfigResource
{
    [Export]
    public Godot.Collections.Array<EnemyDefinition> Entries { get; set; } = new();

    public void Validate()
    {
        if (Entries.Count == 0)
            throw new InvalidOperationException("敌人配置不能为空。");
    }
}
```

配置类型与字段属于具体游戏，不应放入 `GoDo.*` 命名空间。`Validate()` 应检查资源内部完整性并抛出带具体原因的异常，不应在其中加载其他资源、修改运行时状态或调用 ErrorHub 重复上报。

## 加载与校验

```csharp
ResourceKey key = ResourceKey.Create("res://Config/EnemyCatalog.tres");
EnemyCatalog catalog = ConfigHub.Load<EnemyCatalog>(key);
```

`ConfigHub.Load<T>()` 先调用 `ResourceHub.Load<T>()`，再调用配置的 `Validate()`：

- 路径不存在、加载失败或类型不匹配时抛出 `ResourceLoadException`。
- 内容校验失败时抛出 `ConfigValidationException`，并保留资源键、配置类型与原始异常。
- 方法不返回 null，也不在抛出前自行上报错误。

首版只提供同步加载，必须在 ResourceHub 已由 GoDoRuntime 初始化后从 Godot 主线程调用。大型配置确实出现异步加载需求后，再基于 ResourceHub 的异步操作补充，不使用 `Task.Run` 绕开 Godot 生命周期。

## 开发期重读候选

保存资产后，在开发工具的“重读”操作中调用 `ConfigHub.LoadCandidate<T>(key)`。它通过 ResourceHub 同步重读该资源、子资源及外部依赖，并运行配置的 `Validate()`。例如，游戏层可先根据候选建立所需的索引，再替换当前引用。

```csharp
EnemyCatalog candidate = ConfigHub.LoadCandidate<EnemyCatalog>(key);
var candidateTable = new ConfigTable<string, EnemyDefinition>(
    candidate.Entries, entry => entry.Id, StringComparer.Ordinal);

catalog = candidate;
table = candidateTable;
```

- `ResourceLoadException` 和 `ConfigValidationException` 沿用正常加载的失败语义。调用方处理异常时仍能使用已经持有的配置和索引。
- 重读使用 Godot 的 `CacheMode.IgnoreDeep`。候选由调用方持有，正常 `Load` 仍按 Godot 缓存行为取值。
- 同一个资源键正在进行异步加载时，重读会拒绝。候选独立于缓存，开发期可按需重读，避免在帧循环中读取整个依赖链。

## 唯一键配置表

```csharp
var table = new ConfigTable<string, EnemyDefinition>(
    catalog.Entries,
    entry => entry.Id,
    StringComparer.Ordinal);

EnemyDefinition boss = table.Get("boss");
if (table.TryGet("slime", out EnemyDefinition? slime))
{
    // 使用配置
}
```

- 构造时一次性建立索引；空项、空键或重复键抛出 `ArgumentException`。
- `Get()` 对缺失键抛出 `KeyNotFoundException`；`TryGet()` 对缺失键返回 false。
- 表结构创建后不可增删，但不会深拷贝配置对象；调用方仍应把配置项视为只读数据。

## 生命周期与性能

- ConfigHub 不持有配置引用；调用方决定 Resource 和 ConfigTable 的持有周期。
- ConfigTable 构建为 O(n) 时间和 O(n) 额外索引内存，查询平均为 O(1)。
- 不要在 `_Process` 或 `_PhysicsProcess` 中重复加载配置或重建 ConfigTable，应在初始化阶段加载并缓存业务所需引用。

## 实现与验证

`Verification/Automated/ConfigRegression.tscn` 验证有效配置加载、无效配置异常上下文、缺失资源异常透传、ConfigTable 查询与比较器、缺失键、重复键和空项拒绝，以及重读独立的配置与外部依赖、拒绝坏值、修复后重试和正常缓存保留。成熟阶段见[模块状态](../../../../Docs/00_项目/模块状态.md)。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/ConfigRegression.tscn
```

当前 runner 的目标用例数为 7。可写测试配置使用独立的 `user://` 临时文件。成功退出码为 0，失败退出码为 1。
