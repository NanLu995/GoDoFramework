# SaveService 使用指南

## 定位与边界

SaveService 负责安全槽位、容器版本、完整性校验、临时文件、备份和恢复。具体游戏存档结构、字段含义及版本迁移由业务层 `ISaveCodec<T>` 负责。

GoDoRuntime 同时注册 `ISaveMigrationService`，供需要让玩家审阅、确认并保留迁移前原档的业务流程使用。

框架不承诺任意 C# 对象自动序列化，避免隐藏 Godot 类型、AOT、字段改名和历史版本兼容问题。

## 首版契约

```csharp
public sealed class GameSaveCodec : ISaveCodec<GameSave>
{
    public byte[] Encode(GameSave value)
    {
        // 业务选择并维护唯一编码格式。
    }

    public GameSave Decode(ReadOnlySpan<byte> payload, int dataVersion)
    {
        // 根据 dataVersion 解码并迁移。
    }
}

SaveSlot slot = SaveSlot.Create("slot_1");
ISaveService saves = Services.Get<ISaveService>();
saves.Save(slot, gameSave, dataVersion: 3, codec);

SaveLoadResult<GameSave> result = saves.Load(slot, codec);
if (result.HasValue)
    ApplySave(result.Value);
```

## 已确定语义

- 槽位只允许 ASCII 字母、数字、下划线和连字符，最长 64 字符。
- 槽位保留原始大小写。若另一个拼写会命中同一个正式档、备份或临时文件，读写、存在性查询、删除和迁移均以对应操作的 `SaveException` 拒绝，请使用现有槽位的原拼写。文件系统若支持大小写不同的物理文件，它们仍可独立使用。
- NotFound 是正常结果，不抛异常。
- 主文件损坏但备份可用时返回 `RecoveredFromBackup`。
- 保存、读取校验或 Codec 失败抛出带槽位和操作信息的 `SaveException`。
- `Exists` 通过槽位文件名检查后，判断正式档或普通备份是否存在。可读性以 `Load` 结果为准。
- `Delete` 会尝试删除正式档、普通备份、迁移备份和临时文件。任一现有文件删除失败时抛出 `SaveException`，已经成功删除的文件不会回滚，调用方应重新检查并决定是否重试。
- 首版使用同步主线程 API，适合常规小型存档；不使用 Task.Run 包装同步文件操作。
- 首版不包含云存档、加密、压缩、自动存档调度、槽位 UI 或游戏设置。

## 文件容器与恢复

- 目录：`user://saves/`。
- 正式文件：`{slot}.gdsave`；备份：`.bak`；临时文件：`.tmp`。
- 容器记录魔数、容器版本、业务版本、UTC 保存时间、Payload 长度和 SHA-256。
- Payload 首版上限 64 MiB，文件长度和哈希必须完整匹配。
- 保存时先写并重新读取校验 `.tmp`，再把旧正式文件转为 `.bak`，最后提交新文件。
- 只有通过容器校验的旧正式文件才能提升为备份；损坏正式档不会覆盖健康 `.bak`。
- 提交中断后至少保留正式文件或备份；Load 会自动尝试备份，但不会静默改写正式文件。

## 显式预演、提交与恢复

调用 `PrepareMigration<T>(slot, targetVersion, codec)` 预演有效正式档。返回空值表示已是目标版本。原档缺失、损坏或高于目标版本，以及 Codec 解码或编码失败，均报告 `SaveException`。预演从源版本解码，再编码并校验目标版本字节，整个过程不写入文件。Codec 由业务提供，预演时不得修改存档或运行中的业务状态。

玩家确认后，将原预演交给 `CommitMigration`。提交使用预演中封存的字节，修改 `Value` 只影响业务手上的展示数据。预演只能由签发它的迁移服务提交，成功后消费一次，Runtime 关闭后失效。提交前和正式替换前按完整源文件 SHA-256 核对内容，发现变化或删除时抛出 `SaveException`，此时应重新预演。该检查以本地单写入进程为使用前提，无法协调另一个进程在检测与替换之间写入。

每个槽位有一份 `.gdsave.migration.bak`。它存放最近一次迁移替换前的原始文件字节，普通保存仍使用 `.bak`。用 `GetMigrationBackup(slot)` 查询专用备份的版本和时间，用 `RestoreMigrationBackup(slot)` 在玩家确认后原样恢复。恢复保留专用备份，并将健康的现有正式档保留为普通备份。恢复到旧版本后，业务仍须通过自己的 Codec 读取它。

文件暂存使用同目录的 `.gdsave.migration.tmp`，通过校验后才替换正式档。替换失败且正式路径缺失时，服务从指纹与源档一致的专用备份尝试回滚。回滚若失败，异常会同时保留替换和回滚原因，可通过显式恢复重新尝试。`SaveException.Operation` 区分预演、提交、查验备份和恢复。

## 生命周期与线程

- SaveService 是由 GoDoRuntime 创建并注册的纯 C# 长期服务，不需要 Node。
- 所有 API 只能在 Godot 主线程调用。
- 首版同步写入；Codec 应保持轻量，常规存档不应携带大型资源二进制。
- 预演会暂时持有源容器、解码和编码缓冲，待确认对象还会持有目标 Payload。按槽位操作，确认或取消后及时释放业务引用。

## 验证基线

- 已验证槽位约束、NotFound、真实数据、业务版本、UTC 时间和 Codec 异常边界。
- 已验证正式档损坏回退、健康备份保护、正式档与备份双重损坏以及完整删除。
- 100 次小型 JSON Payload 保存/读取 Debug 验证为 594 ms、当前线程累计分配 439176 bytes。
- 性能数据包含 JSON Codec、SHA-256、文件读写、备份重命名和测试断言，不代表所有平台固定耗时。

### 自动回归验证

CoreProbe 验证 `SaveSlot` 的等值比较、默认值和非法字符拒绝。存储容器的读写与故障恢复由 Godot 场景验证。

`Verification/Automated/SaveServiceRegression.tscn` 使用随机 `godo-regression-*` 槽位验证 NotFound、保存读取与元数据、正式档损坏后的备份恢复、无备份损坏、正式档与备份双重损坏、健康备份保护、Codec 异常边界，以及正式档与备份的完整删除。另分别注入备份和提交重命名失败，验证正式档保留或恢复、异常诊断和临时文件清理。runner 在最外层 `finally` 清理本次创建的全部槽位，不使用正式游戏槽位。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/SaveServiceRegression.tscn
```

当前 runner 已在隔离项目的 Godot Mono Headless 中完成 22/22 项验证。槽位大小写回归覆盖原有大写档、仅有普通备份、预演后仅改大小写、迁移备份与暂存文件，以及拒绝后的字节完整性。

迁移回归另覆盖只读预演、版本边界、原档变化、凭据生命周期、独立备份轮换、精确恢复，以及备份、替换和回滚故障。包生命周期验证会从真实 `v0.7.0` 写出旧档，再在当前核心包中迁移业务字段并恢复原始容器字节。

Windows 托管 ExportRelease 已实际运行迁移与原字节恢复。Native AOT 的 `win-x64` 发布和 Godot 打包均生成产物，导出运行仍复现 C# 节点实例化的 `native_name == StringName()` 错误，未进入迁移验证入口。

## 后续可选扩展

- Debug 可由业务 Codec 额外输出可读 `.debug.json` 镜像；镜像只用于诊断，SaveService 的 Load 永远不读取它。
- Debug 与 Release 必须使用完全相同的正式容器与 Codec 路径，禁止按构建模式切换权威存档格式。
- 压缩未来通过容器 Flag 显式记录；建议仅在 Payload 超过 4 KiB 且压缩后确实更小时保存压缩结果。
- 压缩不是加密，也不提供防作弊或隐私保护；加密若有真实需求，应作为独立策略设计。
