using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Godot;
using GoDo;
using GodotFileAccess = Godot.FileAccess;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>SaveService 的无交互回归验证入口。</summary>
public sealed partial class SaveServiceRegression : Node
{
    private readonly List<SaveSlot> _createdSlots = new();
    private ISaveService _saves = null!;
    private ISaveMigrationService _migration = null!;
    private int _passed;

    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            _saves = Services.Get<ISaveService>();
            _migration = Services.Get<ISaveMigrationService>();
            Run("NotFound 正常结果", VerifyNotFound);
            Run("保存读取与元数据", VerifyRoundTrip);
            Run("正式档损坏后备份恢复", VerifyBackupRecovery);
            Run("正式档损坏且无备份", VerifyPrimaryCorruptionWithoutBackup);
            Run("正式档与备份双重损坏", VerifyPrimaryAndBackupCorruption);
            Run("健康备份不被损坏正式档覆盖", VerifyHealthyBackupProtection);
            Run("备份重命名失败保留旧正式档", () => VerifyRenameFailure(failBackup: true));
            Run("提交重命名失败恢复旧正式档", () => VerifyRenameFailure(failBackup: false));
            Run("Codec 异常边界", VerifyCodecFailure);
            Run("删除正式档与备份", VerifyDelete);
            Run("大小写别名不能读取或改写已有槽位", VerifySlotCaseAlias);
            Run("仅剩普通备份时仍拒绝槽位别名", VerifyBackupCaseAlias);
            Run("预演迁移只读并返回业务结果", VerifyMigrationPreview);
            Run("迁移预演版本、缺失、损坏与 Codec 失败", VerifyMigrationPreviewFailures);
            Run("提交拒绝已变更或删除的正式档", VerifyStaleMigration);
            Run("正式替换前再次核对源档", VerifyMigrationRecheck);
            Run("提交前槽位仅改大小写时复查身份", VerifyMigrationCaseAlias);
            Run("迁移凭据绑定服务且关闭后失效", VerifyMigrationOwnership);
            Run("提交、备份轮换与原字节恢复", VerifyMigrationCommitAndRestore);
            Run("备份文件无法创建时保留旧档", VerifyMigrationBackupFailure);
            Run("替换失败后回滚正式档", () => VerifyMigrationReplacementFailure(failRollback: false));
            Run("回滚失败后仍可用迁移备份恢复", () => VerifyMigrationReplacementFailure(failRollback: true));

            GD.Print($"[SaveServiceRegression] PASS ({_passed}/22)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[SaveServiceRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
        finally
        {
            CleanupSlots();
        }
    }

    private void Run(string name, Action verification)
    {
        verification();
        _passed++;
        GD.Print($"[SaveServiceRegression] PASS: {name}");
    }

    private void VerifyNotFound()
    {
        SaveSlot slot = CreateSlot();
        SaveLoadResult<TestData> result = _saves.Load(slot, TestCodec.Instance);

        AssertEqual(SaveLoadStatus.NotFound, result.Status, "空槽位状态错误");
        Assert(!result.HasValue, "NotFound 错误地包含值");
        AssertEqual(0, result.DataVersion, "NotFound 业务版本不为 0");
        Assert(result.SavedAtUtc is null, "NotFound 错误地包含保存时间");
        AssertThrows<InvalidOperationException>(
            () => _ = result.Value,
            "访问 NotFound.Value 没有失败");
    }

    private void VerifyRoundTrip()
    {
        SaveSlot slot = CreateSlot();
        var expected = new TestData(42, "round-trip");
        DateTimeOffset beforeSave = DateTimeOffset.UtcNow;

        _saves.Save(slot, expected, dataVersion: 3, TestCodec.Instance);
        SaveLoadResult<TestData> result = _saves.Load(slot, TestCodec.Instance);

        Assert(_saves.Exists(slot), "保存后 Exists 返回 false");
        AssertEqual(SaveLoadStatus.Loaded, result.Status, "正常读取状态错误");
        AssertEqual(expected, result.Value, "读取值与保存值不一致");
        AssertEqual(3, result.DataVersion, "业务版本没有保留");
        Assert(
            result.SavedAtUtc >= beforeSave.AddMilliseconds(-1),
            "保存 UTC 时间早于允许的毫秒精度误差");
        Assert(result.SavedAtUtc <= DateTimeOffset.UtcNow, "保存 UTC 时间晚于当前时间");
    }

    private void VerifyBackupRecovery()
    {
        SaveSlot slot = CreateSlot();
        var backupValue = new TestData(1, "backup");
        var primaryValue = new TestData(2, "primary");

        _saves.Save(slot, backupValue, dataVersion: 1, TestCodec.Instance);
        _saves.Save(slot, primaryValue, dataVersion: 2, TestCodec.Instance);
        CorruptPrimary(slot);

        SaveLoadResult<TestData> result = _saves.Load(slot, TestCodec.Instance);
        AssertEqual(
            SaveLoadStatus.RecoveredFromBackup,
            result.Status,
            "正式档损坏后没有从备份恢复");
        AssertEqual(backupValue, result.Value, "恢复值不是旧正式档形成的备份");
        AssertEqual(1, result.DataVersion, "备份业务版本错误");
    }

    private void VerifyCodecFailure()
    {
        SaveSlot encodeSlot = CreateSlot();
        SaveException encodeFailure = AssertThrows<SaveException>(
            () => _saves.Save(encodeSlot, new TestData(1, "encode"), 1, ThrowingCodec.EncodeFailure),
            "编码异常没有包装为 SaveException");
        AssertEqual(SaveOperation.Save, encodeFailure.Operation, "编码异常操作类型错误");

        SaveSlot decodeSlot = CreateSlot();
        _saves.Save(decodeSlot, new TestData(2, "decode"), 1, TestCodec.Instance);
        SaveException decodeFailure = AssertThrows<SaveException>(
            () => _saves.Load(decodeSlot, ThrowingCodec.DecodeFailure),
            "解码异常没有包装为 SaveException");
        AssertEqual(SaveOperation.Load, decodeFailure.Operation, "解码异常操作类型错误");
    }

    private void VerifyPrimaryCorruptionWithoutBackup()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "primary-only"), 1, TestCodec.Instance);
        CorruptFile(slot, string.Empty);

        SaveException failure = AssertThrows<SaveException>(
            () => _saves.Load(slot, TestCodec.Instance),
            "损坏正式档且无备份时没有抛出 SaveException");
        AssertEqual(SaveOperation.Load, failure.Operation, "正式档损坏的操作类型错误");
    }

    private void VerifyPrimaryAndBackupCorruption()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "backup"), 1, TestCodec.Instance);
        _saves.Save(slot, new TestData(2, "primary"), 2, TestCodec.Instance);
        CorruptFile(slot, string.Empty);
        CorruptFile(slot, ".bak");

        SaveException failure = AssertThrows<SaveException>(
            () => _saves.Load(slot, TestCodec.Instance),
            "正式档与备份双重损坏时没有抛出 SaveException");
        AssertEqual(SaveOperation.Load, failure.Operation, "双重损坏的操作类型错误");
        Assert(
            failure.InnerException is AggregateException aggregate &&
            aggregate.InnerExceptions.Count == 2,
            "双重损坏没有保留两条底层失败原因");
    }

    private void VerifyHealthyBackupProtection()
    {
        SaveSlot slot = CreateSlot();
        var protectedBackup = new TestData(1, "protected-backup");
        _saves.Save(slot, protectedBackup, 1, TestCodec.Instance);
        _saves.Save(slot, new TestData(2, "corrupt-primary"), 2, TestCodec.Instance);
        CorruptFile(slot, string.Empty);

        _saves.Save(slot, new TestData(3, "new-primary"), 3, TestCodec.Instance);
        CorruptFile(slot, string.Empty);

        SaveLoadResult<TestData> result = _saves.Load(slot, TestCodec.Instance);
        AssertEqual(SaveLoadStatus.RecoveredFromBackup, result.Status, "未从受保护备份恢复");
        AssertEqual(protectedBackup, result.Value, "健康备份被损坏正式档覆盖");
    }

    private void VerifyRenameFailure(bool failBackup)
    {
        SaveSlot slot = CreateSlot();
        var original = new TestData(1, "original");
        _saves.Save(slot, original, 1, TestCodec.Instance);
        string primary = $"user://saves/{slot.Value}.gdsave";
        string backup = $"{primary}.bak";
        string temporary = $"{primary}.tmp";
        string failedSource = failBackup ? primary : temporary;
        string failedDestination = failBackup ? backup : primary;
        int injectedFailures = 0;
        bool restored = false;

        Error RenameFile(string source, string destination)
        {
            if (source == failedSource && destination == failedDestination)
            {
                injectedFailures++;
                return Error.Failed;
            }

            Error result = DirAccess.RenameAbsolute(source, destination);
            if (source == backup && destination == primary)
                restored = result == Error.Ok;
            return result;
        }

        SaveException error = AssertThrows<SaveException>(
            () => ((SaveService)_saves).Save(slot, new TestData(2, "replacement"), 2, TestCodec.Instance, RenameFile),
            "重命名失败未报告 SaveException");

        AssertEqual(1, injectedFailures, "未在预期阶段注入一次文件重命名失败");
        AssertEqual(slot, error.Slot, "异常未保留存档槽位");
        AssertEqual(SaveOperation.Save, error.Operation, "异常未保留保存操作");
        string failureStage = failBackup ? "正式存档转为备份失败" : "临时存档提交失败";
        Assert(error.InnerException is IOException ioError &&
            ioError.Message.Contains(failureStage, StringComparison.Ordinal), "异常未保留底层失败阶段");
        AssertEqual(!failBackup, restored, "提交失败应恢复备份，备份重命名失败时无需恢复");
        Assert(!GodotFileAccess.FileExists(temporary), "失败后仍残留临时存档");

        SaveLoadResult<TestData> loaded = _saves.Load(slot, TestCodec.Instance);
        AssertEqual(SaveLoadStatus.Loaded, loaded.Status, "正式存档未保全");
        AssertEqual(original, loaded.Value, "正式存档错误地变为本次未提交的数据");
        AssertEqual(1, loaded.DataVersion, "正式存档的业务版本未保全");
    }

    private void VerifyDelete()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "first"), 1, TestCodec.Instance);
        _saves.Save(slot, new TestData(2, "second"), 2, TestCodec.Instance);

        Assert(_saves.Delete(slot), "存在正式档和备份时 Delete 返回 false");
        Assert(!_saves.Exists(slot), "Delete 后槽位仍存在");
        Assert(!_saves.Delete(slot), "重复 Delete 返回 true");
    }

    private void VerifySlotCaseAlias()
    {
        var alias = SaveSlot.Create($"godo-regression-{Guid.NewGuid():N}");
        var established = SaveSlot.Create(alias.Value.ToUpperInvariant());
        _createdSlots.Add(established);
        _saves.Save(established, new TestData(1, "original"), 1, TestCodec.Instance);
        _saves.Save(established, new TestData(2, "established"), 1, TestCodec.Instance);
        byte[] primary = ReadSlotFile(established);
        byte[] backup = ReadSlotFile(established, ".bak");

        if (!GodotFileAccess.FileExists(SlotPath(alias)))
        {
            _createdSlots.Add(alias);
            _saves.Save(alias, new TestData(3, "separate"), 1, TestCodec.Instance);
            AssertEqual("separate", _saves.Load(alias, TestCodec.Instance).Value.Label,
                "大小写敏感目录没有保留独立槽位");
        }
        else
        {
            AssertSlotCaseConflict(() => _saves.Save(alias, new TestData(3, "alias"), 1, TestCodec.Instance),
                alias, SaveOperation.Save, established);
            AssertSlotCaseConflict(() => _saves.Load(alias, TestCodec.Instance), alias, SaveOperation.Load, established);
            AssertSlotCaseConflict(() => _saves.Exists(alias), alias, SaveOperation.Exists, established);
            AssertSlotCaseConflict(() => _saves.Delete(alias), alias, SaveOperation.Delete, established);
            AssertSlotCaseConflict(() => PrepareMigration(alias), alias, SaveOperation.PrepareMigration, established);
        }

        AssertEqual("established", _saves.Load(established, TestCodec.Instance).Value.Label, "原有大写槽位无法读取");
        Assert(primary.AsSpan().SequenceEqual(ReadSlotFile(established)), "大小写冲突改写了原正式档");
        Assert(backup.AsSpan().SequenceEqual(ReadSlotFile(established, ".bak")), "大小写冲突改写了原普通备份");
    }

    private void VerifyBackupCaseAlias()
    {
        SaveSlot established = CreateSlot();
        var alias = SaveSlot.Create(established.Value.ToUpperInvariant());
        var older = new TestData(1, "only-backup");
        _saves.Save(established, older, 1, TestCodec.Instance);
        _saves.Save(established, new TestData(2, "removed-primary"), 1, TestCodec.Instance);
        File.Delete(ProjectSettings.GlobalizePath(SlotPath(established)));
        byte[] backup = ReadSlotFile(established, ".bak");

        if (GodotFileAccess.FileExists(SlotPath(alias, ".bak")))
        {
            AssertSlotCaseConflict(() => _saves.Save(alias, new TestData(3, "alias"), 1, TestCodec.Instance),
                alias, SaveOperation.Save, established);
            AssertSlotCaseConflict(() => _saves.Load(alias, TestCodec.Instance), alias, SaveOperation.Load, established);
            AssertSlotCaseConflict(() => _saves.Delete(alias), alias, SaveOperation.Delete, established);
        }
        else
        {
            AssertEqual(SaveLoadStatus.NotFound, _saves.Load(alias, TestCodec.Instance).Status,
                "大小写敏感目录中的其他槽位错误命中了备份");
        }

        SaveLoadResult<TestData> restored = _saves.Load(established, TestCodec.Instance);
        AssertEqual(SaveLoadStatus.RecoveredFromBackup, restored.Status, "按原拼写没有读出普通备份");
        AssertEqual(older, restored.Value, "备份业务数据发生变化");
        Assert(backup.AsSpan().SequenceEqual(ReadSlotFile(established, ".bak")), "大小写冲突改写了仅存备份");
    }

    private void VerifyMigrationCaseAlias()
    {
        SaveSlot original = CreateSlot();
        var renamed = SaveSlot.Create(original.Value.ToUpperInvariant());
        _saves.Save(original, new TestData(1, "case-renamed"), 1, TestCodec.Instance);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(original);
        byte[] source = ReadSlotFile(original);
        string originalPath = ProjectSettings.GlobalizePath(SlotPath(original));
        string temporaryPath = ProjectSettings.GlobalizePath(SlotPath(original, ".tmp"));
        string renamedPath = ProjectSettings.GlobalizePath(SlotPath(renamed));
        File.Move(originalPath, temporaryPath);
        File.Move(temporaryPath, renamedPath);
        _createdSlots.Remove(original);
        _createdSlots.Add(renamed);

        if (GodotFileAccess.FileExists(SlotPath(original)))
            AssertSlotCaseConflict(() => _migration.CommitMigration(preview),
                original, SaveOperation.CommitMigration, renamed);
        else
            AssertMigrationFailure(() => _migration.CommitMigration(preview), original,
                SaveOperation.CommitMigration, "大小写敏感目录中原档已移走");

        Assert(source.AsSpan().SequenceEqual(ReadSlotFile(renamed)), "旧预演改写了新拼写的正式档");
        Assert(!_migration.GetMigrationBackup(renamed).HasValue, "被拒绝的旧预演生成了备份");
        _migration.CommitMigration(PrepareMigration(renamed));
        byte[] migrationBackup = ReadSlotFile(renamed, ".migration.bak");
        Assert(source.AsSpan().SequenceEqual(migrationBackup), "按新拼写提交未保留原档");

        if (GodotFileAccess.FileExists(SlotPath(original, ".migration.bak")))
        {
            byte[] temporary = { 1, 2, 3 };
            WriteTestFile(SlotPath(renamed, ".migration.tmp"), temporary);
            AssertSlotCaseConflict(() => _migration.GetMigrationBackup(original),
                original, SaveOperation.ReadMigrationBackup, renamed);
            AssertSlotCaseConflict(() => _migration.RestoreMigrationBackup(original),
                original, SaveOperation.RestoreMigrationBackup, renamed);
            Assert(temporary.AsSpan().SequenceEqual(ReadSlotFile(renamed, ".migration.tmp")),
                "拒绝别名恢复时清理了原槽位的暂存文件");
        }

        Assert(migrationBackup.AsSpan().SequenceEqual(ReadSlotFile(renamed, ".migration.bak")),
            "拒绝别名恢复改写了专用备份");
        _migration.RestoreMigrationBackup(renamed);
        Assert(source.AsSpan().SequenceEqual(ReadSlotFile(renamed)), "按准确拼写恢复未还原原始字节");
    }

    private static void AssertSlotCaseConflict(Action action, SaveSlot alias, SaveOperation operation, SaveSlot established)
    {
        SaveException failure = AssertThrows<SaveException>(action, "未拒绝指向已有槽位的大小写别名");
        AssertEqual(alias, failure.Slot, "大小写冲突异常未保留请求槽位");
        AssertEqual(operation, failure.Operation, "大小写冲突异常未保留操作类型");
        Assert(failure.Message.Contains(established.Value, StringComparison.Ordinal), "大小写冲突异常未指出实际槽位拼写");
    }

    private void VerifyMigrationPreview()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(2, "older"), 1, TestCodec.Instance);
        _saves.Save(slot, new TestData(3, "source"), 1, TestCodec.Instance);
        byte[] original = ReadSlotFile(slot);
        byte[] backup = ReadSlotFile(slot, ".bak");
        DateTimeOffset? savedAtUtc = _saves.Load(slot, TestCodec.Instance).SavedAtUtc;

        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        AssertEqual(slot, preview.Slot, "预演槽位错误");
        AssertEqual(1, preview.SourceVersion, "预演源版本错误");
        AssertEqual(2, preview.TargetVersion, "预演目标版本错误");
        AssertEqual(savedAtUtc, preview.SourceSavedAtUtc, "预演未保留原保存时间");
        AssertEqual("source", preview.Value.Label, "预演未转换业务字段");
        AssertEqual(3, preview.Value.Checkpoints, "预演丢失旧业务数据");
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot)), "预演写入正式档");
        Assert(backup.AsSpan().SequenceEqual(ReadSlotFile(slot, ".bak")), "预演写入普通备份");
        Assert(!_migration.GetMigrationBackup(slot).HasValue, "预演写入迁移备份");
        Assert(!GodotFileAccess.FileExists(SlotPath(slot, ".migration.tmp")), "预演写入迁移暂存文件");
    }

    private void VerifyMigrationPreviewFailures()
    {
        SaveSlot slot = CreateSlot();
        AssertMigrationFailure(() => PrepareMigration(slot), slot, SaveOperation.PrepareMigration, "缺失正式档");
        AssertThrows<ArgumentOutOfRangeException>(
            () => _migration.PrepareMigration(slot, 0, MigrationCodec.Instance), "目标版本 0 未拒绝");

        _saves.Save(slot, new MigrationData("current", 2), 2, MigrationCodec.Instance);
        Assert(_migration.PrepareMigration(slot, 2, MigrationCodec.Instance) is null, "同版本不应产生迁移凭据");
        AssertMigrationFailure(
            () => _migration.PrepareMigration(slot, 1, MigrationCodec.Instance),
            slot, SaveOperation.PrepareMigration, "较新版本");
        _saves.Save(slot, new TestData(1, "legacy"), 1, TestCodec.Instance);
        byte[] primary = ReadSlotFile(slot);
        AssertMigrationFailure(
            () => _migration.PrepareMigration(slot, 2, ThrowingCodec.DecodeFailure),
            slot, SaveOperation.PrepareMigration, "Codec 解码异常");
        AssertMigrationFailure(
            () => _migration.PrepareMigration(slot, 2, ThrowingCodec.EncodeFailure),
            slot, SaveOperation.PrepareMigration, "Codec 编码异常");
        Assert(primary.AsSpan().SequenceEqual(ReadSlotFile(slot)), "Codec 失败时改动正式档");
        CorruptPrimary(slot);
        AssertMigrationFailure(() => PrepareMigration(slot), slot, SaveOperation.PrepareMigration, "正式档损坏");
        AssertEqual(SaveLoadStatus.RecoveredFromBackup, _saves.Load(slot, MigrationCodec.Instance).Status,
            "普通加载未按原契约尝试备份");
    }

    private void VerifyStaleMigration()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "source"), 1, TestCodec.Instance);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);

        byte[] changed = ReadSlotFile(slot);
        // 修改容器中的 UTC 时间，保持 Payload 和 Payload 哈希完全相同。
        changed[8 + sizeof(ushort) + sizeof(int)] ^= 1;
        WriteTestFile(SlotPath(slot), changed);
        AssertMigrationFailure(() => _migration.CommitMigration(preview), slot, SaveOperation.CommitMigration, "仅容器头变化");
        Assert(changed.AsSpan().SequenceEqual(ReadSlotFile(slot)), "过期预演覆盖了较新的正式档");
        Assert(!_migration.GetMigrationBackup(slot).HasValue, "过期预演生成了迁移备份");

        preview = PrepareMigration(slot);
        _saves.Delete(slot);
        AssertMigrationFailure(() => _migration.CommitMigration(preview), slot, SaveOperation.CommitMigration, "正式档已删除");
        Assert(!_saves.Exists(slot), "过期预演重新创建了已删除的槽位");
    }

    private void VerifyMigrationRecheck()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "source"), 1, TestCodec.Instance);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        int replacementAttempts = 0;

        void StageAndChangeSource(string path, byte[] bytes)
        {
            WriteTestFile(path, bytes);
            _saves.Save(slot, new TestData(2, "changed-during-stage"), 1, TestCodec.Instance);
        }

        void Replace(string source, string destination, string backup) => replacementAttempts++;

        AssertMigrationFailure(
            () => ((SaveService.MigrationService)_migration).CommitMigration(preview, StageAndChangeSource, Replace, File.Move),
            slot, SaveOperation.CommitMigration, "暂存期间源档变化");
        AssertEqual(0, replacementAttempts, "源档变化后仍尝试正式替换");
        AssertEqual("changed-during-stage", _saves.Load(slot, TestCodec.Instance).Value.Label, "正式档被迁移覆盖");
        Assert(!_migration.GetMigrationBackup(slot).HasValue, "源档变化后仍生成迁移备份");
        Assert(!GodotFileAccess.FileExists(SlotPath(slot, ".migration.tmp")), "拒绝后未清理暂存文件");
    }

    private void VerifyMigrationOwnership()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "source"), 1, TestCodec.Instance);
        var other = new SaveService().Migration;
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        AssertMigrationFailure(() => other.CommitMigration(preview), slot, SaveOperation.CommitMigration, "其他服务的凭据");

        PreparedSaveMigration<MigrationData> otherPreview = other.PrepareMigration(slot, 2, MigrationCodec.Instance)!;
        other.Shutdown();
        AssertThrows<InvalidOperationException>(() => other.CommitMigration(otherPreview), "已关闭的服务仍可提交");
        Assert(!_migration.GetMigrationBackup(slot).HasValue, "无效凭据生成了迁移备份");
    }

    private void VerifyMigrationCommitAndRestore()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "original"), 1, TestCodec.Instance);
        byte[] original = ReadSlotFile(slot);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        preview.Value.Label = "edited-preview";
        _migration.CommitMigration(preview);
        AssertEqual("original", _saves.Load(slot, MigrationCodec.Instance).Value.Label, "修改展示对象改变了提交结果");
        AssertEqual(2, _saves.Load(slot, MigrationCodec.Instance).DataVersion, "提交未写入目标版本");
        AssertEqual(1, _migration.GetMigrationBackup(slot)?.DataVersion, "迁移备份没有保留源版本");
        AssertEqual(preview.SourceSavedAtUtc, _migration.GetMigrationBackup(slot)?.SavedAtUtc, "迁移备份丢失源保存时间");
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot, ".migration.bak")), "迁移备份改写了原始字节");
        AssertMigrationFailure(() => _migration.CommitMigration(preview), slot, SaveOperation.CommitMigration, "重复使用凭据");

        _saves.Save(slot, new MigrationData("ordinary-save", 2), 2, MigrationCodec.Instance);
        byte[] nextSource = ReadSlotFile(slot);
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot, ".migration.bak")), "普通保存轮换了专用备份");
        _migration.RestoreMigrationBackup(slot);
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot)), "恢复的正式档与迁移前不同");
        Assert(nextSource.AsSpan().SequenceEqual(ReadSlotFile(slot, ".bak")), "未保留被恢复覆盖的有效正式档");

        _saves.Save(slot, new MigrationData("next-source", 3), 2, MigrationCodec.Instance);
        nextSource = ReadSlotFile(slot);
        _migration.CommitMigration(PrepareMigration(slot, targetVersion: 3));
        Assert(nextSource.AsSpan().SequenceEqual(ReadSlotFile(slot, ".migration.bak")), "第二次迁移未更新专用备份");
        CorruptPrimary(slot);
        _migration.RestoreMigrationBackup(slot);
        Assert(nextSource.AsSpan().SequenceEqual(ReadSlotFile(slot)), "损坏正式档未原样恢复");

        CorruptFile(slot, ".migration.bak");
        AssertMigrationFailure(() => _migration.GetMigrationBackup(slot), slot, SaveOperation.ReadMigrationBackup, "备份损坏");
        AssertMigrationFailure(() => _migration.RestoreMigrationBackup(slot), slot, SaveOperation.RestoreMigrationBackup, "恢复损坏备份");
        Assert(nextSource.AsSpan().SequenceEqual(ReadSlotFile(slot)), "恢复坏备份覆盖了正式档");
        WriteTestFile(SlotPath(slot, ".migration.tmp"), new byte[] { 1 });
        Assert(_saves.Delete(slot), "删除迁移槽位失败");
        Assert(!_saves.Exists(slot) && !_migration.GetMigrationBackup(slot).HasValue &&
            !GodotFileAccess.FileExists(SlotPath(slot, ".migration.tmp")), "删除后仍有槽位文件");
        AssertMigrationFailure(() => _migration.RestoreMigrationBackup(slot), slot, SaveOperation.RestoreMigrationBackup, "备份缺失");
    }

    private void VerifyMigrationBackupFailure()
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "source"), 1, TestCodec.Instance);
        byte[] original = ReadSlotFile(slot);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        string blockedBackup = ProjectSettings.GlobalizePath(SlotPath(slot, ".migration.bak"));
        Directory.CreateDirectory(blockedBackup);
        try
        {
            AssertMigrationFailure(() => _migration.CommitMigration(preview), slot, SaveOperation.CommitMigration, "备份路径不可写");
            Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot)), "备份失败改动了原档");
            Assert(!GodotFileAccess.FileExists(SlotPath(slot, ".migration.tmp")), "备份失败后残留暂存文件");
        }
        finally
        {
            Directory.Delete(blockedBackup);
        }

        _migration.CommitMigration(preview);
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot, ".migration.bak")), "修复备份路径后无法重试");
    }

    private void VerifyMigrationReplacementFailure(bool failRollback)
    {
        SaveSlot slot = CreateSlot();
        _saves.Save(slot, new TestData(1, "source"), 1, TestCodec.Instance);
        byte[] original = ReadSlotFile(slot);
        PreparedSaveMigration<MigrationData> preview = PrepareMigration(slot);
        var replacementError = new IOException("正式档已移至备份，注入替换失败");
        var rollbackError = new IOException("注入回滚失败");

        void Replace(string temporary, string primary, string backup)
        {
            File.Move(primary, backup);
            throw replacementError;
        }

        void Rollback(string source, string destination)
        {
            if (failRollback)
                throw rollbackError;

            File.Move(source, destination);
        }

        SaveException error = AssertMigrationFailure(
            () => ((SaveService.MigrationService)_migration).CommitMigration(preview, WriteTestFile, Replace, Rollback),
            slot, SaveOperation.CommitMigration, "替换过程中正式档移至备份后失败");
        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot, ".migration.bak")), "故障后未保留迁移备份");
        Assert(!GodotFileAccess.FileExists(SlotPath(slot, ".migration.tmp")), "故障后残留迁移暂存文件");
        if (failRollback)
        {
            Assert(error.InnerException is AggregateException { InnerExceptions.Count: 2 } failures &&
                ReferenceEquals(failures.InnerExceptions[0], replacementError) &&
                ReferenceEquals(failures.InnerExceptions[1], rollbackError), "未同时保留替换与回滚错误");
            Assert(!GodotFileAccess.FileExists(SlotPath(slot)), "回滚失败却出现了正式档");
            _migration.RestoreMigrationBackup(slot);
        }
        else
        {
            Assert(ReferenceEquals(error.InnerException, replacementError), "回滚成功后未保留替换错误");
        }

        Assert(original.AsSpan().SequenceEqual(ReadSlotFile(slot)), "未恢复正式档原始字节");
    }

    private PreparedSaveMigration<MigrationData> PrepareMigration(SaveSlot slot, int targetVersion = 2) =>
        _migration.PrepareMigration(slot, targetVersion, MigrationCodec.Instance) ??
        throw new InvalidOperationException("预期存在待确认的迁移结果。");

    private static SaveException AssertMigrationFailure(Action action, SaveSlot slot, SaveOperation phase, string detail)
    {
        SaveException exception = AssertThrows<SaveException>(action, $"未报告迁移失败：{detail}");
        AssertEqual(slot, exception.Slot, $"异常槽位错误：{detail}");
        AssertEqual(phase, exception.Operation, $"异常操作错误：{detail}");
        return exception;
    }

    private static string SlotPath(SaveSlot slot, string suffix = "") =>
        $"user://saves/{slot.Value}.gdsave{suffix}";

    private static byte[] ReadSlotFile(SaveSlot slot, string suffix = "") =>
        File.ReadAllBytes(ProjectSettings.GlobalizePath(SlotPath(slot, suffix)));

    private static void WriteTestFile(string path, byte[] bytes) =>
        File.WriteAllBytes(ProjectSettings.GlobalizePath(path), bytes);

    private SaveSlot CreateSlot()
    {
        SaveSlot slot = SaveSlot.Create($"godo-regression-{Guid.NewGuid():N}");
        _createdSlots.Add(slot);
        return slot;
    }

    private static void CorruptPrimary(SaveSlot slot)
        => CorruptFile(slot, string.Empty);

    private static void CorruptFile(SaveSlot slot, string suffix)
    {
        string path = SlotPath(slot, suffix);
        using GodotFileAccess? file = GodotFileAccess.Open(path, GodotFileAccess.ModeFlags.Write);
        if (file is null)
            throw new InvalidOperationException($"无法打开测试正式档进行损坏验证：{path}");

        file.StoreBuffer(new byte[] { 1, 2, 3, 4 });
        file.Flush();
    }

    private void CleanupSlots()
    {
        for (int i = 0; i < _createdSlots.Count; i++)
        {
            try
            {
                _saves?.Delete(_createdSlots[i]);
            }
            catch (Exception exception)
            {
                GD.PushWarning(
                    $"[SaveServiceRegression] 清理测试槽位失败：{_createdSlots[i]}；{exception.Message}");
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"{message}；期望 {expected}，实际 {actual}");
        }
    }

    private static TException AssertThrows<TException>(
        Action action,
        string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }

        throw new InvalidOperationException(message);
    }

    private sealed record TestData(int Score, string Label);

    private sealed class MigrationData(string label, int checkpoints)
    {
        public string Label { get; set; } = label;
        public int Checkpoints { get; } = checkpoints;
    }

    private sealed class MigrationCodec : ISaveCodec<MigrationData>
    {
        public static MigrationCodec Instance { get; } = new();

        public byte[] Encode(MigrationData value) =>
            Encoding.UTF8.GetBytes($"{value.Label}|{value.Checkpoints}");

        public MigrationData Decode(ReadOnlySpan<byte> payload, int dataVersion)
        {
            string[] parts = Encoding.UTF8.GetString(payload).Split('|', count: 2);
            return dataVersion == 1
                ? new MigrationData(parts[1], int.Parse(parts[0]))
                : new MigrationData(parts[0], int.Parse(parts[1]));
        }
    }

    private sealed class TestCodec : ISaveCodec<TestData>
    {
        public static TestCodec Instance { get; } = new();

        public byte[] Encode(TestData value) =>
            Encoding.UTF8.GetBytes($"{value.Score}|{value.Label}");

        public TestData Decode(ReadOnlySpan<byte> payload, int dataVersion)
        {
            string text = Encoding.UTF8.GetString(payload);
            string[] parts = text.Split('|', count: 2);
            return new TestData(int.Parse(parts[0]), parts[1]);
        }
    }

    private sealed class ThrowingCodec : ISaveCodec<TestData>
    {
        public static ThrowingCodec EncodeFailure { get; } = new(throwOnEncode: true);
        public static ThrowingCodec DecodeFailure { get; } = new(throwOnEncode: false);

        private readonly bool _throwOnEncode;

        private ThrowingCodec(bool throwOnEncode)
        {
            _throwOnEncode = throwOnEncode;
        }

        public byte[] Encode(TestData value)
        {
            if (_throwOnEncode)
                throw new InvalidOperationException("expected encode failure");
            return TestCodec.Instance.Encode(value);
        }

        public TestData Decode(ReadOnlySpan<byte> payload, int dataVersion)
        {
            if (!_throwOnEncode)
                throw new InvalidOperationException("expected decode failure");
            return TestCodec.Instance.Decode(payload, dataVersion);
        }
    }
}
