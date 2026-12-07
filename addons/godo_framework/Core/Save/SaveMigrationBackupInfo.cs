using System;

namespace GoDo;

/// <summary>专用迁移备份所保留的正式档元数据。</summary>
public readonly struct SaveMigrationBackupInfo
{
    /// <summary>备份文件记录的原业务版本。</summary>
    public int DataVersion { get; }

    /// <summary>备份文件记录的原 UTC 保存时间。</summary>
    public DateTimeOffset SavedAtUtc { get; }

    internal SaveMigrationBackupInfo(int dataVersion, DateTimeOffset savedAtUtc)
    {
        DataVersion = dataVersion;
        SavedAtUtc = savedAtUtc;
    }
}
