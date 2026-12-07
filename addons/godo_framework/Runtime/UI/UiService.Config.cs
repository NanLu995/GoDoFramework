using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    private sealed class UiConfigRegistry
    {
        private Dictionary<UiId, UiRuntimeConfigEntry>? _entries;

        public void Clear() => _entries = null;

        public void Replace(Dictionary<UiId, UiRuntimeConfigEntry> entries) => _entries = entries;

        public bool TryGet(UiId id, out UiRuntimeConfigEntry entry)
        {
            if (_entries is not null)
                return _entries.TryGetValue(id, out entry);

            entry = default;
            return false;
        }

        public static Dictionary<UiId, UiRuntimeConfigEntry> LoadEntries(ResourceKey key)
        {
            UiConfig config = ConfigHub.Load<UiConfig>(key);
            var entries = new Dictionary<UiId, UiRuntimeConfigEntry>();
            for (int i = 0; i < config.Entries.Count; i++)
            {
                UiConfigEntry entry = config.Entries[i];
                UiId id = UiId.Create(entry.Id);
                entries.Add(
                    id,
                    new UiRuntimeConfigEntry(
                        ResourceKey.Create(entry.Locator),
                        entry.Layer,
                        entry.InstanceMode,
                        entry.ReuseInstance));
            }
            return entries;
        }

        public UiRuntimeConfigEntry Get(UiId id)
        {
            if (!id.IsValid)
                throw new ArgumentException("UiId 未初始化。", nameof(id));
            if (_entries is null)
                throw new InvalidOperationException("UiService 尚未加载 UiConfig。");
            if (!_entries.TryGetValue(id, out UiRuntimeConfigEntry entry))
                throw new KeyNotFoundException($"UiConfig 中未找到 UI 标识：{id.Value}");

            return entry;
        }
    }

    private readonly struct UiRuntimeConfigEntry
    {
        public ResourceKey Key { get; }
        public UiLayer Layer { get; }
        public UiInstanceMode InstanceMode { get; }
        public bool ReuseInstance { get; }

        public UiRuntimeConfigEntry(
            ResourceKey key,
            UiLayer layer,
            UiInstanceMode instanceMode,
            bool reuseInstance)
        {
            Key = key;
            Layer = layer;
            InstanceMode = instanceMode;
            ReuseInstance = reuseInstance;
        }
    }

}
