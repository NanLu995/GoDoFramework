using System;

#nullable enable

namespace GoDo;

/// <summary>表示存档文件、容器校验或业务编解码失败。</summary>
public sealed class SaveException : Exception
{
    /// <summary>失败的槽位。</summary>
    public SaveSlot Slot { get; }

    /// <summary>失败的操作。</summary>
    public SaveOperation Operation { get; }

    /// <summary>创建存档异常。</summary>
    /// <param name="slot">发生失败的槽位；构造器原样保存，不验证其有效性。</param>
    /// <param name="operation">发生失败的服务操作。</param>
    /// <param name="message">面向开发者的错误描述。</param>
    /// <param name="innerException">触发本异常的底层 I/O、校验或 Codec 异常。</param>
    public SaveException(
        SaveSlot slot,
        SaveOperation operation,
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Slot = slot;
        Operation = operation;
    }
}

/// <summary>SaveException 对应的服务操作。</summary>
public enum SaveOperation
{
    /// <summary>写入存档。</summary>
    Save,
    /// <summary>读取存档。</summary>
    Load,
    /// <summary>删除存档。</summary>
    Delete,

    /// <summary>预演存档迁移。</summary>
    PrepareMigration,

    /// <summary>提交已确认的存档迁移。</summary>
    CommitMigration,

    /// <summary>查询专用迁移备份。</summary>
    ReadMigrationBackup,

    /// <summary>恢复专用迁移备份。</summary>
    RestoreMigrationBackup,

    /// <summary>检查槽位文件是否存在。</summary>
    Exists,
}
