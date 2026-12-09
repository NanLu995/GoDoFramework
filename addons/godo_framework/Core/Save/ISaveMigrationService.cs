#nullable enable

namespace GoDo;

/// <summary>在 Godot 主线程预演旧存档迁移、提交已经审阅的结果，以及读取和恢复迁移备份。</summary>
/// <remarks>所有操作按槽位原始拼写处理。仅大小写不同且命中同一个现有槽位文件的请求会被拒绝。</remarks>
public interface ISaveMigrationService
{
    /// <summary>校验正式档，解码旧版本并封存目标版本字节，全程只读。</summary>
    /// <typeparam name="T">业务存档模型类型。</typeparam>
    /// <param name="slot">包含有效正式档的槽位。</param>
    /// <param name="targetVersion">正业务版本号，与 Codec 的编码格式对应。</param>
    /// <param name="codec">能解码源及目标版本并编码目标版本的同步 Codec。预演期间不得修改存档或游戏状态。</param>
    /// <returns>待确认的迁移结果。正式档已是目标版本时返回 <see langword="null"/>。</returns>
    /// <exception cref="SaveException">槽位大小写冲突、正式档缺失、损坏、版本高于目标，或 Codec 无法转换。</exception>
    /// <exception cref="System.ArgumentException">槽位无效。</exception>
    /// <exception cref="System.ArgumentOutOfRangeException">目标版本不是正整数。</exception>
    /// <exception cref="System.ArgumentNullException">未提供 Codec。</exception>
    /// <exception cref="System.InvalidOperationException">运行时尚未就绪、已经关闭或调用发生在其他线程。</exception>
    PreparedSaveMigration<T>? PrepareMigration<T>(SaveSlot slot, int targetVersion, ISaveCodec<T> codec);

    /// <summary>保存已确认的字节快照，并保留替换前正式档的原始文件。</summary>
    /// <typeparam name="T">预演所用的业务存档模型类型。</typeparam>
    /// <param name="prepared">由当前服务产生、尚未成功提交的预演。</param>
    /// <exception cref="SaveException">槽位大小写冲突、凭据属于其他服务、已使用、原档已改变，或文件操作失败。</exception>
    /// <exception cref="System.ArgumentNullException">未提供预演。</exception>
    /// <exception cref="System.InvalidOperationException">运行时尚未就绪、已经关闭或调用发生在其他线程。</exception>
    void CommitMigration<T>(PreparedSaveMigration<T> prepared);

    /// <summary>校验并读取槽位最近的专用迁移备份信息。</summary>
    /// <param name="slot">待查询的槽位。</param>
    /// <returns>备份原有的版本和保存时间。备份缺失时返回 <see langword="null"/>。</returns>
    /// <exception cref="SaveException">槽位大小写冲突，或备份文件存在但无法读取或校验。</exception>
    /// <exception cref="System.ArgumentException">槽位无效。</exception>
    /// <exception cref="System.InvalidOperationException">运行时尚未就绪、已经关闭或调用发生在其他线程。</exception>
    SaveMigrationBackupInfo? GetMigrationBackup(SaveSlot slot);

    /// <summary>将专用迁移备份原样复制为正式档，保留专用备份和被替换的有效正式档。</summary>
    /// <param name="slot">要恢复的槽位。</param>
    /// <exception cref="SaveException">槽位大小写冲突、备份缺失、损坏或恢复时文件操作失败。</exception>
    /// <exception cref="System.ArgumentException">槽位无效。</exception>
    /// <exception cref="System.InvalidOperationException">运行时尚未就绪、已经关闭或调用发生在其他线程。</exception>
    void RestoreMigrationBackup(SaveSlot slot);
}
