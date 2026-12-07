using System;
using Godot;

#nullable enable

namespace GoDo;

public readonly partial struct ResourceKey
{
    /// <summary>
    /// 尝试将 <c>res://</c> 路径解析为 Godot UID 资源键。
    /// <para>找不到 UID 时返回原始路径形式的资源键。</para>
    /// </summary>
    /// <param name="resPath">待查询 Godot 资源 UID 表的规范化 <c>res://</c> 资源路径。</param>
    /// <returns>找到 UID 时返回 UID 键，否则返回经过验证的原始路径键。</returns>
    /// <exception cref="ArgumentException"><paramref name="resPath"/> 不符合资源键规则。</exception>
    public static ResourceKey ResolveUid(string resPath)
    {
        ResourceKey pathKey = FromPath(resPath);
        long id = ResourceLoader.GetResourceUid(pathKey.Value);
        if (id == ResourceUid.InvalidId)
            return pathKey;

        return FromUid(ResourceUid.IdToText(id));
    }
}
