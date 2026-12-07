using System;
using System.Collections.Generic;

#nullable enable

namespace GoDo;

public static partial class ResourceRegistry
{
    /// <summary>清空现有映射，再按清单顺序加载语义 ID。</summary>
    /// <param name="manifest">要加载的资源清单。</param>
    /// <exception cref="ArgumentNullException"><paramref name="manifest"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException">清单中的非空条目包含无效资源定位串。</exception>
    /// <remarks>空 ID 和 null 条目会记录 Warning 并跳过；重复 ID 记录 Warning 并以后者覆盖前者。</remarks>
    public static void Load(ResourceManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        LoadEntries(EnumerateEntries(manifest), Warn);
    }

    /// <summary>清空现有映射，再按枚举顺序合并多个清单；重复 ID 以后者覆盖前者。</summary>
    /// <param name="manifests">按覆盖优先级从低到高排列的资源清单序列。</param>
    /// <exception cref="ArgumentNullException"><paramref name="manifests"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException">序列包含 null 清单，或清单中的非空条目包含无效资源定位串。</exception>
    public static void LoadMerge(IEnumerable<ResourceManifest> manifests)
    {
        ArgumentNullException.ThrowIfNull(manifests);

        LoadEntries(EnumerateEntries(manifests), Warn);
    }

    private static IEnumerable<(string Id, string Locator)?> EnumerateEntries(ResourceManifest manifest)
    {
        foreach (ResourceManifestEntry? entry in manifest.Entries)
            yield return entry is null ? null : (entry.Id, entry.Locator);
    }

    private static IEnumerable<(string Id, string Locator)?> EnumerateEntries(
        IEnumerable<ResourceManifest> manifests)
    {
        foreach (ResourceManifest manifest in manifests)
        {
            if (manifest is null)
                throw new ArgumentException("ResourceManifest 集合不能包含 null。", nameof(manifests));

            foreach ((string Id, string Locator)? entry in EnumerateEntries(manifest))
                yield return entry;
        }
    }

    private static void Warn(string message, string? context) =>
        ErrorHub.Warn(message, nameof(ResourceRegistry), context);
}
