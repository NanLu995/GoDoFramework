using System;
using System.Collections.Generic;
using GoDo;

namespace GoDoFramework.Verification;

internal static class ResourceRegistryRegression
{
    internal static void Run()
    {
        try
        {
            VerifyKeys();
            VerifyMergeAndWarnings();
            VerifyFailedLoadState();
        }
        finally
        {
            ResourceRegistry.Clear();
        }
    }

    private static void VerifyKeys()
    {
        Assert(ResourceKey.Create(" res://some\\key.tres ").Value == "res://some/key.tres",
            "资源键路径未规范化。");
        Assert(ResourceKey.Create("uid://test").IsUid, "UID 键未识别。");
        AssertInvalidPath(() => ResourceKey.Create("res://some/../key.tres"));
    }

    private static void VerifyMergeAndWarnings()
    {
        var contexts = new List<string?>();
        ResourceRegistry.LoadEntries(
            [null, (" ", "ignored"), ("entry", "res://old.tres"), ("entry", "uid://new")],
            (_, context) => contexts.Add(context));

        Assert(contexts.Count == 3 && contexts[0] is null && contexts[1] == "ignored" && contexts[2] == "entry",
            "资源条目告警顺序或上下文不正确。");
        Assert(ResourceRegistry.Count == 1 && ResourceRegistry.GetKey("entry").Value == "uid://new",
            "重复资源条目未被后者覆盖。");
    }

    private static void VerifyFailedLoadState()
    {
        ResourceRegistry.Clear();
        (string Id, string Locator)?[] entries = [("first", "res://valid.tres"), ("invalid", "bad")];
        AssertInvalidPath(() => ResourceRegistry.LoadEntries(entries, static (_, _) => { }));
        Assert(ResourceRegistry.Count == 1 && !ResourceRegistry.TryGetKey("first", out _),
            "首次失败加载不应把部分条目标记为可查询。");

        ResourceRegistry.LoadEntries([("old", "res://old.tres")], static (_, _) => { });
        AssertInvalidPath(() => ResourceRegistry.LoadEntries(entries, static (_, _) => { }));
        Assert(ResourceRegistry.TryGetKey("first", out _) && !ResourceRegistry.TryGetKey("old", out _),
            "已加载表再次加载失败时应保留已处理的新条目和原有加载状态。");
    }

    private static void AssertInvalidPath(Action action)
    {
        try
        {
            action();
        }
        catch (ArgumentException)
        {
            return;
        }

        throw new InvalidOperationException("无效路径没有触发 ArgumentException。");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
