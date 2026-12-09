#nullable enable

using System;
using Godot;

namespace GoDo;

internal sealed class WindowsSettingsPlatformAdapter : ISettingsPlatformAdapter
{
    public SettingsPlatform Platform => SettingsPlatform.WindowsDesktop;
    public SettingsCapability Capabilities =>
        SettingsCapability.WindowMode | SettingsCapability.Resolution | SettingsCapability.VSync;

    public DisplayWindowState CaptureDisplay() => new(
        DisplayServer.WindowGetMode(),
        DisplayServer.WindowGetFlag(DisplayServer.WindowFlags.Borderless),
        DisplayServer.WindowGetPosition(),
        DisplayServer.WindowGetSize(),
        DisplayServer.WindowGetCurrentScreen());

    public void ApplyDisplayPreview(SettingsWindowMode mode, Vector2I resolution)
    {
        SetWindowMode(mode);
        bool fullscreen = mode == SettingsWindowMode.Fullscreen;
        if (!fullscreen)
            SetResolution(resolution.X, resolution.Y);

        DisplayWindowState applied = CaptureDisplay();
        if (fullscreen ? applied.Mode != DisplayServer.WindowMode.Fullscreen
            : applied.Mode != DisplayServer.WindowMode.Windowed ||
                applied.Borderless != (mode == SettingsWindowMode.Borderless) ||
                applied.Size != resolution)
        {
            throw new InvalidOperationException("Windows 未应用所选窗口模式或尺寸。");
        }
    }

    public void RestoreDisplay(DisplayWindowState state)
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, state.Borderless);
        if (state.Mode == DisplayServer.WindowMode.Windowed)
        {
            DisplayServer.WindowSetSize(state.Size);
            DisplayServer.WindowSetPosition(state.Position);
        }
        else
        {
            if (DisplayServer.WindowGetCurrentScreen() != state.Screen)
                DisplayServer.WindowSetCurrentScreen(state.Screen);
            DisplayServer.WindowSetMode(state.Mode);
        }

        DisplayWindowState restored = CaptureDisplay();
        if (restored.Mode != state.Mode || restored.Borderless != state.Borderless ||
            (state.Mode == DisplayServer.WindowMode.Windowed
                ? restored.Size != state.Size || restored.Position != state.Position
                : restored.Screen != state.Screen))
        {
            throw new InvalidOperationException("Windows 未恢复试用前的窗口状态。");
        }
    }

    public SettingsApplyResult SetWindowMode(SettingsWindowMode mode)
    {
        switch (mode)
        {
            case SettingsWindowMode.Windowed:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                break;
            case SettingsWindowMode.Borderless:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
                break;
            case SettingsWindowMode.Fullscreen:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "未知窗口模式。");
        }

        return SettingsApplyResult.Applied;
    }

    public SettingsApplyResult SetResolution(int width, int height)
    {
        DisplayServer.WindowSetSize(new Vector2I(width, height));
        return SettingsApplyResult.Applied;
    }

    public SettingsApplyResult SetVSync(bool enabled)
    {
        DisplayServer.WindowSetVsyncMode(enabled
            ? DisplayServer.VSyncMode.Enabled
            : DisplayServer.VSyncMode.Disabled);
        return SettingsApplyResult.Applied;
    }
}
