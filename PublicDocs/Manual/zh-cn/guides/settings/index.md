# Settings：应用并持久化玩家设置

`SettingsService` 管理音量、语言、窗口模式、分辨率和 VSync 等平台相关设置。它与 Save 分开：设置可以即时应用且按平台能力降级，游戏进度不应承担这些兼容分支。

## 使用建议

1. 先查询目标平台支持的能力，再决定是否显示某个设置控件。
2. 玩家修改时先应用并检查结果，再在合适的确认点持久化。
3. 启动时加载快照并应用；首次运行优先采用项目支持的系统语言，否则使用项目默认 Locale。

## 关键规则

- 不把桌面窗口能力假设到移动平台。
- UI 只表达玩家选择；平台适配与应用结果由 SettingsService 处理。
- 音量与语言改变会影响其他模块，应使用服务提供的状态和事件刷新 UI。

平台能力、保存、音量和语言联动见[Save、Settings 与 Localization 工作流](../save-settings-localization/index.md)。

## 让玩家先试用 Windows 显示设置

点击“应用”时，把可见的设置页传给 `BeginDisplayPreview`，同时传入窗口模式和窗口尺寸。返回值为 `null` 时，当前环境不支持试用。试用成功后，用 `RemainingSeconds` 显示倒计时，让玩家选择“保留”或“还原”。

```csharp
var preview = settings.BeginDisplayPreview(
    settingsPage, SettingsWindowMode.Borderless, new Vector2I(1600, 900));
```

玩家选“保留”时，调用 `preview.Confirm()`，返回 `true` 后再调用 `settings.Save()`。选择“还原”时调用 `preview.Cancel()`。若玩家看不到确认按钮，超时后会尝试恢复先前的窗口状态，游戏暂停时也会计时。设置页隐藏或离开场景树时同样会回退。全屏会铺满当前显示器，所选窗口尺寸留给之后的窗口模式。应用失败时向玩家提示并刷新页面显示值。

## 能力全景图

<div class="godo-capability-list">
<section><h4>读取平台、能力与当前快照</h4><p>先判断控件是否应显示，再读取当前值。</p><pre class="godo-capability-call"><code>settings.Platform
settings.Capabilities
settings.Current
settings.Supports(SettingsCapability.WindowMode)</code></pre></section>
<section><h4>启动时加载并应用</h4><p>读取持久化快照；首次运行按项目支持的系统语言或默认 Locale 回退。</p><pre class="godo-capability-call"><code>SettingsLoadStatus status = settings.LoadAndApply();</code></pre></section>
<section><h4>应用音量与语言</h4><p>修改立即作用于 Audio 或 Localization，稍后再显式保存。</p><pre class="godo-capability-call"><code>settings.SetMasterVolume(1f);
settings.SetBgmVolume(0.7f);
settings.SetSfxVolume(0.9f);
settings.SetLocale("zh-CN");</code></pre></section>
<section><h4>应用显示设置</h4><p>只在平台支持对应能力时展示和调用。</p><pre class="godo-capability-call"><code>settings.SetWindowMode(SettingsWindowMode.Windowed);
settings.SetResolution(new Vector2I(1920, 1080));
settings.SetVSync(true);</code></pre></section>
<section><h4>持久化或恢复默认值</h4><p>确认玩家选择后保存；重置会重新应用项目默认快照。</p><pre class="godo-capability-call"><code>settings.Save();
settings.ResetToDefaults();</code></pre></section>
</div>

设置应用必须在 Godot 主线程执行；不支持的平台能力以结果反馈。完整契约见 [ISettingsService API](xref:GoDo.ISettingsService)。
