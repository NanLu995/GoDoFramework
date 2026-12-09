using System;
using System.IO;
using System.Security.Cryptography;
using Godot;
using GodotFileAccess = Godot.FileAccess;

#nullable enable

namespace GoDo;

public sealed partial class SaveService
{
    internal sealed class MigrationService : ISaveMigrationService
    {
        private readonly object _owner = new();
        private bool _closed;

        public PreparedSaveMigration<T>? PrepareMigration<T>(SaveSlot slot, int targetVersion, ISaveCodec<T> codec)
        {
            VerifyAvailable();
            ValidateSlot(slot);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetVersion);
            ArgumentNullException.ThrowIfNull(codec);
            string primary = GetPaths(slot, SaveOperation.PrepareMigration).Primary;

            try
            {
                byte[] source = ReadFile(primary);
                ContainerData container = ReadContainer(source, primary);
                if (container.DataVersion == targetVersion)
                    return null;
                if (container.DataVersion > targetVersion)
                    throw new InvalidDataException($"源业务版本 {container.DataVersion} 高于目标版本 {targetVersion}。");

                T migrated = codec.Decode(container.Payload, container.DataVersion);
                byte[] payload = (byte[])EncodePayload(migrated, codec).Clone();
                T preview = codec.Decode(payload, targetVersion);
                return new PreparedSaveMigration<T>(
                    slot, container.DataVersion, targetVersion, container.SavedAtUtc,
                    preview, _owner, SHA256.HashData(source), payload);
            }
            catch (Exception exception)
            {
                throw new SaveException(slot, SaveOperation.PrepareMigration, $"存档迁移预演失败: {slot.Value}", exception);
            }
        }

        public void CommitMigration<T>(PreparedSaveMigration<T> prepared) =>
            CommitMigration(prepared, WriteFile, File.Replace, static (source, destination) => File.Move(source, destination));

        internal void CommitMigration<T>(
            PreparedSaveMigration<T> prepared,
            Action<string, byte[]> stage,
            Action<string, string, string> replace,
            Action<string, string> rollback)
        {
            VerifyAvailable();
            ArgumentNullException.ThrowIfNull(prepared);

            SaveSlot slot = prepared.Slot;
            SavePaths paths = GetPaths(slot, SaveOperation.CommitMigration);
            try
            {
                if (!ReferenceEquals(prepared.Owner, _owner) || prepared.Payload is not { } payload)
                    throw new InvalidOperationException("迁移预演来自其他服务或已经提交，请重新预演。");

                VerifyMigrationSource(paths.Primary, prepared.SourceFingerprint);
                try
                {
                    stage(paths.MigrationTemporary, BuildContainer(payload, prepared.TargetVersion, DateTimeOffset.UtcNow));
                    ReadContainer(paths.MigrationTemporary);
                    VerifyMigrationSource(paths.Primary, prepared.SourceFingerprint);
                    ReplaceWithMigrationBackup(paths, prepared.SourceFingerprint, replace, rollback);
                    prepared.Consume();
                }
                finally
                {
                    BestEffortRemove(paths.MigrationTemporary);
                }
            }
            catch (Exception exception)
            {
                throw new SaveException(slot, SaveOperation.CommitMigration, $"提交存档迁移失败: {slot.Value}", exception);
            }
        }

        public SaveMigrationBackupInfo? GetMigrationBackup(SaveSlot slot)
        {
            VerifyAvailable();
            ValidateSlot(slot);
            string backup = GetPaths(slot, SaveOperation.ReadMigrationBackup).MigrationBackup;
            if (!GodotFileAccess.FileExists(backup))
                return null;

            try
            {
                ContainerData container = ReadContainer(backup);
                return new SaveMigrationBackupInfo(container.DataVersion, container.SavedAtUtc);
            }
            catch (Exception exception)
            {
                throw new SaveException(slot, SaveOperation.ReadMigrationBackup, $"查询迁移备份失败: {slot.Value}", exception);
            }
        }

        public void RestoreMigrationBackup(SaveSlot slot)
        {
            VerifyAvailable();
            ValidateSlot(slot);
            SavePaths paths = GetPaths(slot, SaveOperation.RestoreMigrationBackup);
            try
            {
                byte[] original = ReadFile(paths.MigrationBackup);
                ReadContainer(original, paths.MigrationBackup);
                WriteFile(paths.MigrationTemporary, original);
                ReadContainer(paths.MigrationTemporary);
                CommitTemporaryFile(paths with { Temporary = paths.MigrationTemporary }, DirAccess.RenameAbsolute);
            }
            catch (Exception exception)
            {
                throw new SaveException(slot, SaveOperation.RestoreMigrationBackup, $"恢复迁移备份失败: {slot.Value}", exception);
            }
            finally
            {
                BestEffortRemove(paths.MigrationTemporary);
            }
        }

        internal void Shutdown() => _closed = true;

        private void VerifyAvailable()
        {
            VerifyAccess();
            if (_closed)
                throw new InvalidOperationException("存档迁移服务已经关闭。");
        }

        private static void VerifyMigrationSource(string path, byte[] expectedFingerprint)
        {
            if (!GodotFileAccess.FileExists(path) || !MatchesFingerprint(ReadFile(path), expectedFingerprint))
                throw new InvalidOperationException("正式档已改变或删除，请重新预演迁移。");
        }

        private static void ReplaceWithMigrationBackup(
            SavePaths paths,
            byte[] sourceFingerprint,
            Action<string, string, string> replace,
            Action<string, string> rollback)
        {
            string primary = ProjectSettings.GlobalizePath(paths.Primary);
            string temporary = ProjectSettings.GlobalizePath(paths.MigrationTemporary);
            string backup = ProjectSettings.GlobalizePath(paths.MigrationBackup);

            try
            {
                replace(temporary, primary, backup);
            }
            catch (Exception replaceFailure)
            {
                if (!GodotFileAccess.FileExists(paths.Primary))
                {
                    try
                    {
                        byte[] original = ReadFile(paths.MigrationBackup);
                        if (!MatchesFingerprint(original, sourceFingerprint))
                            throw new InvalidDataException("迁移备份与预演源文件不一致。");

                        WriteFile(paths.MigrationTemporary, original);
                        rollback(temporary, primary);
                    }
                    catch (Exception rollbackFailure)
                    {
                        throw new AggregateException("替换正式档与回滚均失败。", replaceFailure, rollbackFailure);
                    }
                }

                throw;
            }
        }

        private static bool MatchesFingerprint(byte[] bytes, byte[] expectedFingerprint) =>
            CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), expectedFingerprint);
    }
}
