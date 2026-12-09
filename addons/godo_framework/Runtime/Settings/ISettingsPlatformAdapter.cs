#nullable enable

using System;
using Godot;

namespace GoDo;

internal interface ISettingsPlatformAdapter
{
    SettingsPlatform Platform { get; }
    SettingsCapability Capabilities { get; }
    SettingsApplyResult SetWindowMode(SettingsWindowMode mode);
    SettingsApplyResult SetResolution(int width, int height);
    SettingsApplyResult SetVSync(bool enabled);

    DisplayWindowState CaptureDisplay() => throw new NotSupportedException();
    void ApplyDisplayPreview(SettingsWindowMode mode, Vector2I resolution) => throw new NotSupportedException();
    void RestoreDisplay(DisplayWindowState state) => throw new NotSupportedException();
}

internal readonly record struct DisplayWindowState(
    DisplayServer.WindowMode Mode, bool Borderless, Vector2I Position, Vector2I Size, int Screen);
