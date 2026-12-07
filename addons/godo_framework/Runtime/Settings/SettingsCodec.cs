using System;
using Godot;

namespace GoDo;

internal sealed class SettingsCodec : ISaveCodec<SettingsSnapshot>
{
    public const int CurrentVersion = SettingsPayloadCodec.CurrentVersion;

    public byte[] Encode(SettingsSnapshot value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return SettingsPayloadCodec.Encode(new SettingsPayload(
            value.MasterVolume, value.BgmVolume, value.SfxVolume, value.Locale, value.WindowMode,
            value.Resolution.X, value.Resolution.Y, value.VSyncEnabled));
    }

    public SettingsSnapshot Decode(ReadOnlySpan<byte> payload, int dataVersion)
    {
        SettingsPayload value = SettingsPayloadCodec.Decode(payload, dataVersion);
        var snapshot = new SettingsSnapshot
        {
            MasterVolume = value.MasterVolume,
            BgmVolume = value.BgmVolume,
            SfxVolume = value.SfxVolume,
            Locale = value.Locale,
            WindowMode = value.WindowMode,
            Resolution = new Vector2I(value.Width, value.Height),
            VSyncEnabled = value.VSyncEnabled,
        };

        SettingsService.ValidateSnapshot(snapshot);
        return snapshot;
    }
}
