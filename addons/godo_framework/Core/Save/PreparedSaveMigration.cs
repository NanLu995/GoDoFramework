using System;

#nullable enable

namespace GoDo;

/// <summary>绑定原档和服务生命周期的迁移预演，可在同一次运行中提交一次。</summary>
/// <typeparam name="T">供业务展示的存档模型类型。</typeparam>
public sealed class PreparedSaveMigration<T>
{
    /// <summary>预演对应的槽位。</summary>
    public SaveSlot Slot { get; }

    /// <summary>原正式档的业务版本。</summary>
    public int SourceVersion { get; }

    /// <summary>提交后正式档的业务版本。</summary>
    public int TargetVersion { get; }

    /// <summary>原正式档记录的 UTC 保存时间。</summary>
    public DateTimeOffset SourceSavedAtUtc { get; }

    /// <summary>从待提交字节解码的展示数据。修改此对象不会改变提交内容。</summary>
    public T Value { get; }

    internal object Owner { get; }
    internal byte[] SourceFingerprint { get; }
    internal byte[]? Payload { get; private set; }

    internal PreparedSaveMigration(
        SaveSlot slot,
        int sourceVersion,
        int targetVersion,
        DateTimeOffset sourceSavedAtUtc,
        T value,
        object owner,
        byte[] sourceFingerprint,
        byte[] payload)
    {
        Slot = slot;
        SourceVersion = sourceVersion;
        TargetVersion = targetVersion;
        SourceSavedAtUtc = sourceSavedAtUtc;
        Value = value;
        Owner = owner;
        SourceFingerprint = sourceFingerprint;
        Payload = payload;
    }

    internal void Consume() => Payload = null;
}
