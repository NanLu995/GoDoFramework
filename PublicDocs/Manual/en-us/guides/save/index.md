---
translation_of: PublicDocs/Manual/zh-cn/guides/save/index.md
translation_source_hash: sha256:8bee6115c9271460413370c764544770f3e2ad1ade903232991be3022ef874a6
---

# Save: persist game progress

`SaveService` manages local slots, codecs, corruption recovery, and load results. Use it for versioned game progress; use Settings for player preferences. Define stable `SaveSlot` values and let project codecs own payload format and migration.

Keep the original capitalization of an existing slot. For example, use `Player-01` to load, save, or delete a slot created as `Player-01`. If `player-01` resolves to the same file, the service throws `SaveException` and reports the existing spelling. This also protects slots that only have a backup left.

Distinguish no save, backup recovery, and real failure. Do not write synchronously on a hot path, and do not treat local integrity checks as encryption or anti-tamper protection.

See the [Save, Settings, and Localization workflow](../save-settings-localization/index.md) for slots, codecs, and recovery.

## Capability map

<div class="godo-capability-list">
<section><h4>Create a stable slot</h4><p>The slot name is persistent protocol, independent of UI text.</p><pre class="godo-capability-call"><code>SaveSlot slot = SaveSlot.Create("player-01");</code></pre></section>
<section><h4>Save versioned data</h4><p>The project codec owns serialization, compatibility, and migration.</p><pre class="godo-capability-call"><code>saves.Save(slot, state, version: 3, codec);</code></pre></section>
<section><h4>Load and distinguish results</h4><p>Handle success, NotFound, backup recovery, and corruption separately.</p><pre class="godo-capability-call"><code>SaveLoadResult&lt;GameState&gt; result = saves.Load(slot, codec);</code></pre></section>
<section><h4>Inspect and delete</h4><p>Build slot UI or perform an explicit delete operation.</p><pre class="godo-capability-call"><code>bool exists = saves.Exists(slot);
bool deleted = saves.Delete(slot);</code></pre></section>
</div>

These APIs synchronously access local storage and do not belong in frame loops. See the [ISaveService API](xref:GoDo.ISaveService).
