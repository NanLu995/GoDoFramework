---
translation_of: PublicDocs/Manual/zh-cn/guides/save-settings-localization/index.md
translation_source_hash: sha256:d03777f9d33bec168037b72ee90bb4e4f2e03f4dc5b16a2c51b29d030a660753
---

# Design Multi-Slot Saves, Cross-Platform Settings, and Localization

SaveService stores game progress, SettingsService stores volume, locale, and platform display preferences, and LocalizationService queries current-language content. Keep these responsibilities separate: do not duplicate player settings in every progress slot, and do not make localization persist locale choice.

## 1. Plan stable save slots

Slots allow only ASCII letters, digits, underscores, and hyphens, up to 64 characters:

```csharp
SaveSlot autosave = SaveSlot.Create("autosave");
SaveSlot slot1 = SaveSlot.Create("slot-1");
```

A slot name is a file protocol, not player-entered display text. A multi-slot UI keeps its own titles and maps them to stable slots.

```csharp
SaveLoadResult<GameSave> result = saves.Load(slot1, GameSaveCodec.Instance);
switch (result.Status)
{
    case SaveLoadStatus.NotFound:
        ShowEmptySlot();
        break;
    case SaveLoadStatus.Loaded:
        ShowSlot(result.Value, result.SavedAtUtc);
        break;
    case SaveLoadStatus.RecoveredFromBackup:
        ErrorHub.Warn("Save recovered from backup.", "Game.Save", slot1.Value);
        ShowSlot(result.Value, result.SavedAtUtc);
        break;
}
```

NotFound is a normal result. `Exists` checks for the main file and its regular backup. Use `Load` to check whether a save can be read and `GetMigrationBackup` to inspect the dedicated migration backup. Deleting a slot attempts to remove the main file, both backup types, and temporary files. It returns `false` if no slot files exist. If a removal fails, `Delete` throws `SaveException`. Recheck the slot before retrying.

## 2. Let the Codec migrate versions

The framework container protects file integrity but does not understand game fields. Decode old formats according to `dataVersion` and return the current model:

```csharp
public GameSave Decode(ReadOnlySpan<byte> payload, int dataVersion)
{
    return dataVersion switch
    {
        1 => MigrateFromV1(DecodeV1(payload)),
        2 => MigrateFromV2(DecodeV2(payload)),
        CurrentVersion => DecodeCurrent(payload),
        _ => throw new InvalidDataException($"Unsupported save version: {dataVersion}")
    };
}
```

Do not overwrite the old file immediately after a successful read. Validate the migrated state in the game, then write the current version at the next explicit safe milestone. Retain old-version fixtures and test every supported migration path.

Field renames, enum reorderings, Resource-ID changes, and unit changes can all require migration. Debug and Release must use the same authoritative Codec and container format.

### Ask the player before writing the new version

Preview the main save when recovery could affect progress or the player needs to review the upgrade. Present `SourceVersion`, `TargetVersion`, and `Value` in the confirmation screen. Commit that same preview after the player confirms.

```csharp
ISaveMigrationService migration = Services.Get<ISaveMigrationService>();
PreparedSaveMigration<GameSave>? prepared =
    migration.PrepareMigration(slot1, CurrentVersion, GameSaveCodec.Instance);

if (prepared is not null && await ConfirmUpgradeAsync(prepared))
    migration.CommitMigration(prepared);
```

Implement `ConfirmUpgradeAsync` in the game. If the save is already current, load it normally. If the source changed before commit, prepare a new preview and confirm again. Run preparation and commit on the Godot main thread.

## 3. Understand backup recovery

Save first writes and rereads `.tmp`, promotes a healthy old main file to `.bak`, and commits the new file. A corrupt main file never replaces a healthy backup.

`RecoveredFromBackup` means this value came from `.bak`; the framework does not silently rewrite the main file. Recommended handling:

1. Tell the player that recent progress may have been lost.
2. Let the player enter and inspect the recovered state.
3. Write a new main file at the next safe save point.

Both files corrupt, Codec failure, and I/O failure throw `SaveException`. Report once at the boundary that can retry, choose another slot, or return to title.

Migration keeps a dedicated copy of the original save. Ordinary saves keep that copy in place. Use `migration.GetMigrationBackup(slot1)` to display its version and timestamp. After the player confirms, call `migration.RestoreMigrationBackup(slot1)` to restore the original bytes, then load using the corresponding version.

## 4. Control save frequency and payload

The current API performs synchronous main-thread I/O for ordinary small saves. Do not save every frame and do not wrap Godot file paths in `Task.Run`.

Save at explicit milestones such as level completion, checkpoints, settings confirmation, or a defined focus-loss policy. Build a plain-data snapshot before autosaving instead of letting the Codec traverse a changing scene tree.

Payload is limited to 64 MiB. Store stable IDs and required state, not texture, audio, scene, or other large Resource binaries.

## 5. Load and apply settings

Before Boot starts the first Procedure:

```csharp
ISettingsService settings = Services.Get<ISettingsService>();
SettingsLoadStatus status = settings.LoadAndApply();

if (status == SettingsLoadStatus.RecoveredFromBackup)
    ErrorHub.Warn("Settings recovered from backup.", "Game.Settings");
```

On first run, SettingsService prefers a system language supported by the project and otherwise uses the project default locale, then returns `DefaultsApplied`. `ResetToDefaults()` always restores the project default locale and does not reselect the system language. Setters update memory and runtime immediately but do not write automatically:

```csharp
settings.SetMasterVolume(0.8f);
settings.SetLocale("zh_CN");
settings.Save(); // when the player applies or confirms
```

Preview slider movement immediately, then Save on release or confirmation to avoid frequent disk writes. `ResetToDefaults()` also requires explicit Save for persistence.

Call `LoadAndApply`, `Save`, `ResetToDefaults`, and every `Set*` method only on Godot's main thread. They synchronously touch audio, localization, window, or save state and must not be wrapped in `Task.Run`. Load once before the first Procedure that depends on player settings, then save only at an explicit Apply or Confirm boundary.

## 6. Register game-owned settings modules

Do not add project-specific camera, combat, or accessibility fields to the framework `SettingsSnapshot`. Define game-owned data and an `ISettingsModule<TSettings>` implementation, then register it before the first settings load:

```csharp
ISettingsService settings = Services.Get<ISettingsService>();
settings.RegisterModule(new GamePreferencesModule(gamePreferencesRuntime));
settings.LoadAndApply();
```

The module owns defaults, data versions, migration, validation, runtime application, and encoding. The framework owns deterministic ordering, main-thread lifecycle, failure policy, and isolated slots. Framework settings remain in `godo-settings`; a `sample-preferences` module uses `godo-settings-module-sample-preferences`, so one damaged module cannot corrupt volume or locale settings.

An optional module can fall back to defaults and let startup continue. A critical module throws `SettingsModuleException` and blocks startup. Inspect `LastModuleFailures` for diagnostics or retry decisions. Pass business objects through the module constructor and release subscriptions in `Shutdown`; do not bypass the GoDoRuntime lifecycle with static global state.

## 7. Build settings UI from platform capabilities

```csharp
resolutionPanel.Visible = settings.Supports(SettingsCapability.Resolution);
windowModePanel.Visible = settings.Supports(SettingsCapability.WindowMode);
vsyncPanel.Visible = settings.Supports(SettingsCapability.VSync);
```

Windows Desktop supports volume, locale, window mode, resolution, and VSync. Mobile guarantees volume and locale. Unknown platforms safely fall back to common capabilities.

An unsupported setting returns `SettingsApplyResult.Unsupported` without changing the snapshot. Do not show a control that cannot apply, and never treat Unsupported as success.

`Current` is immutable. Invalid volume, locale, and resolution throw argument exceptions and preserve current state.

## 8. Organize translation keys and dynamic text

Use stable semantic keys:

```csharp
string title = localization.Translate("UI.SETTINGS.TITLE");
string count = localization.TranslatePlural(
    "INVENTORY.ITEM_COUNT",
    "INVENTORY.ITEM_COUNT_PLURAL",
    itemCount);
string displayCount = localization.Format(count, itemCount);
```

Use `{0}` in the translation to place the count. `Format` uses the player's chosen locale for numbers and dates. An invalid template throws `FormatException`. Check the placeholders for every language during content verification.

When testing `{0:F2}` or `{0:MMMM}`, switch to the target language and disable pseudolocalization. Godot's pseudolocalization can alter characters inside these format placeholders.

Do not use an English sentence as the key. Prefer Godot automatic translation for ordinary Controls. Refresh runtime-composed, cached, and non-Control text after `LocaleChangedEvent`.

A missing translation returns the source key without throwing or logging on the hot query path. Content validation should find missing keys before release.

AvailableLocales is built during service initialization. Runtime language-pack addition is not supported. `SetLocale` accepts only the default or a canonical locale matching loaded translation content.

## 9. Fonts, RTL, and pseudolocalization

LocalizationService does not replace Theme fonts. Configure a fallback chain covering every target script and verify font imports and memory on real target platforms.

Manually test RTL languages for:

- Control layout and automatic text direction.
- Icon meaning and placement, margins, and scrollbars.
- Focus order and gamepad navigation.
- Custom drawing, numbers, paths, and mixed-direction text.

Godot project settings or `TranslationServer.PseudolocalizationEnabled` control pseudolocalization; it is not a player setting. Use it to expose text expansion, hard-coded copy, clipping, and layout assumptions. `IsPseudolocalizationEnabled` is diagnostic only.

## 10. Pre-release checklist

- Test empty, normal, backup-recovered, and doubly corrupt save slots in UI.
- Retain a fixture for every supported dataVersion.
- Show only platform-supported settings and verify mobile behavior on-device.
- Configure the default locale and complete all critical strings.
- Check every locale for missing keys, plurals, context, and dynamic refresh.
- Run pseudolocalization, then test at least one RTL locale.
- Verify translations and fonts are included in exported packages.

## Common failures

- Settings are stored in every progress slot: locale and volume change with slot selection; use the fixed SettingsService slot.
- Backup recovery immediately overwrites silently: notify the player and save later at a safe point.
- Migration is tested only with the current model: retain real old payload fixtures.
- Every slider change writes disk: Apply immediately, Save on confirmation.
- Mobile shows resolution controls: check `Supports` first.
- Some text remains after locale change: cached or dynamic text ignored LocaleChangedEvent.
- Chinese or Arabic displays boxes: the Theme font fallback is incomplete.
- RTL testing mirrors text only: focus, icons, and custom drawing still need manual validation.
- Compression or SHA-256 is treated as encryption: neither provides privacy or anti-cheat guarantees.

For exact members, see <xref:GoDo.ISaveService>, <xref:GoDo.ISaveCodec%601>, <xref:GoDo.SaveLoadResult%601>, <xref:GoDo.ISettingsService>, <xref:GoDo.ISettingsModule%601>, <xref:GoDo.SettingsModuleFailurePolicy>, <xref:GoDo.SettingsCapability>, and <xref:GoDo.ILocalizationService>.
