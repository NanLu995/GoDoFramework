using System.IO;
using System.Text;

namespace GoDo;

internal readonly record struct SettingsPayload(
    float MasterVolume,
    float BgmVolume,
    float SfxVolume,
    string Locale,
    SettingsWindowMode WindowMode,
    int Width,
    int Height,
    bool VSyncEnabled);

internal static class SettingsPayloadCodec
{
    internal const int CurrentVersion = 1;

    internal static byte[] Encode(SettingsPayload value)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(value.MasterVolume);
        writer.Write(value.BgmVolume);
        writer.Write(value.SfxVolume);
        writer.Write(value.Locale);
        writer.Write((int)value.WindowMode);
        writer.Write(value.Width);
        writer.Write(value.Height);
        writer.Write(value.VSyncEnabled);
        writer.Flush();
        return stream.ToArray();
    }

    internal static SettingsPayload Decode(System.ReadOnlySpan<byte> payload, int dataVersion)
    {
        if (dataVersion != CurrentVersion)
            throw new InvalidDataException($"不支持的设置数据版本：{dataVersion}。");

        using var stream = new MemoryStream(payload.ToArray(), writable: false);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var value = new SettingsPayload(
            reader.ReadSingle(),
            reader.ReadSingle(),
            reader.ReadSingle(),
            reader.ReadString(),
            (SettingsWindowMode)reader.ReadInt32(),
            reader.ReadInt32(),
            reader.ReadInt32(),
            reader.ReadBoolean());
        if (stream.Position != stream.Length)
            throw new InvalidDataException("设置数据包含未识别的尾部内容。");

        return value;
    }
}
