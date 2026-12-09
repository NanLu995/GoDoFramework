using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>Config 的无交互回归验证入口。</summary>
public sealed partial class ConfigRegression : Node
{
    private static readonly ResourceKey ValidKey =
        ResourceKey.Create("res://Verification/Automated/Fixtures/ConfigTestValid.tres");
    private static readonly ResourceKey InvalidKey =
        ResourceKey.Create("res://Verification/Automated/Fixtures/ConfigTestInvalid.tres");
    private static readonly ResourceKey MissingKey =
        ResourceKey.Create("res://Verification/Automated/Fixtures/ConfigTestMissing.tres");

    private int _passed;

    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            Run("有效配置加载与校验", VerifyValidConfig);
            Run("无效配置异常上下文", VerifyInvalidConfig);
            Run("缺失资源异常透传", VerifyMissingConfig);
            Run("ConfigTable 查询与比较器", VerifyTableLookup);
            Run("ConfigTable 缺失键", VerifyMissingTableKey);
            Run("ConfigTable 拒绝重复键与空项", VerifyInvalidTableEntries);
            Run("重读候选、依赖隔离与修复后重试", VerifyConfigCandidates);

            GD.Print($"[ConfigRegression] PASS ({_passed}/7)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[ConfigRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }

    private void Run(string name, Action verification)
    {
        verification();
        _passed++;
        GD.Print($"[ConfigRegression] PASS: {name}");
    }

    private static void VerifyValidConfig()
    {
        ConfigTestResource config = ConfigHub.Load<ConfigTestResource>(ValidKey);
        AssertEqual("valid", config.Id, "有效配置 Id 错误");
        AssertEqual(42, config.Value, "有效配置 Value 错误");
    }

    private static void VerifyInvalidConfig()
    {
        ConfigValidationException exception = AssertThrows<ConfigValidationException>(
            static () => ConfigHub.Load<ConfigTestResource>(InvalidKey),
            "无效配置没有抛出 ConfigValidationException");

        AssertEqual(InvalidKey, exception.Key, "校验异常 Key 错误");
        AssertEqual(typeof(ConfigTestResource), exception.ConfigType, "校验异常配置类型错误");
        Assert(exception.InnerException is InvalidOperationException, "校验异常没有保留原始异常");
    }

    private static void VerifyMissingConfig()
    {
        ResourceLoadException exception = AssertThrows<ResourceLoadException>(
            static () => ConfigHub.Load<ConfigTestResource>(MissingKey),
            "缺失配置没有透传 ResourceLoadException");
        AssertEqual(MissingKey, exception.Key, "缺失配置异常 Key 错误");
    }

    private static void VerifyConfigCandidates()
    {
        string name = $"config-reload-{Guid.NewGuid():N}";
        string path = $"user://{name}.tres";
        string dependencyPath = $"user://{name}-dependency.tres";
        long uid = ResourceUid.CreateId();
        ResourceUid.AddId(uid, path);
        ResourceKey key = ResourceKey.Create(ResourceUid.IdToText(uid));
        try
        {
            WriteConfig(dependencyPath, 10);
            WriteConfig(path, 42, dependencyPath);
            ConfigTestResource original = ConfigHub.Load<ConfigTestResource>(key);

            WriteConfig(dependencyPath, 20);
            WriteConfig(path, 77, dependencyPath);
            ConfigTestResource current = ConfigHub.LoadCandidate<ConfigTestResource>(key);
            Assert(!ReferenceEquals(original, current), "候选复用了旧配置实例");
            Assert(!ReferenceEquals(original.Dependency, current.Dependency), "候选复用了旧外部依赖");
            AssertEqual(77, current.Value, "没有读到最新配置");
            AssertEqual(20, current.Dependency!.Value, "没有重读外部依赖");

            WriteConfig(dependencyPath, 30);
            WriteConfig(path, -1, dependencyPath);
            ConfigValidationException rejected = AssertThrows<ConfigValidationException>(
                () => current = ConfigHub.LoadCandidate<ConfigTestResource>(key), "无效候选没有被拒绝");
            AssertEqual(key, rejected.Key, "候选失败未保留资源键");
            AssertEqual(typeof(ConfigTestResource), rejected.ConfigType, "候选失败未保留配置类型");
            Assert(rejected.InnerException is InvalidOperationException, "候选失败未保留具体校验原因");
            AssertEqual(77, current.Value, "校验失败改变了调用方持有的配置");
            AssertEqual(20, current.Dependency!.Value, "校验失败改变了调用方持有的依赖");

            WriteConfig(path, 88, dependencyPath);
            current = ConfigHub.LoadCandidate<ConfigTestResource>(key);
            AssertEqual(88, current.Value, "修复后没有刷新候选");
            AssertEqual(30, current.Dependency!.Value, "修复后没有刷新依赖");
            Assert(ReferenceEquals(original, ConfigHub.Load<ConfigTestResource>(key)), "重读污染了正常加载缓存");
            AssertEqual(42, original.Value, "重读修改了旧缓存实例的内容");
            AssertEqual(10, original.Dependency!.Value, "重读修改了旧缓存的外部依赖");

            ResourceLoadException missing = AssertThrows<ResourceLoadException>(
                () => ConfigHub.LoadCandidate<ConfigTestResource>(MissingKey), "缺失候选未报告资源错误");
            AssertEqual(MissingKey, missing.Key, "加载失败未保留缺失资源键");
        }
        finally
        {
            ResourceUid.RemoveId(uid);
            File.Delete(ProjectSettings.GlobalizePath(path));
            File.Delete(ProjectSettings.GlobalizePath(dependencyPath));
        }
    }

    private static void WriteConfig(string path, int value, string? dependencyPath = null)
    {
        const string script = "res://Verification/Automated/Fixtures/ConfigTestResource.cs";
        string header = $"[gd_resource type=\"Resource\" script_class=\"ConfigTestResource\" format=3]\n" +
            $"[ext_resource type=\"Script\" path=\"{script}\" id=\"1\"]\n";
        if (dependencyPath is not null)
            header += $"[ext_resource type=\"Resource\" path=\"{dependencyPath}\" id=\"2\"]\n";
        string fields = $"[resource]\nscript = ExtResource(\"1\")\nId = \"fixture\"\nValue = {value}\n";
        if (dependencyPath is not null)
            fields += "Dependency = ExtResource(\"2\")\n";
        File.WriteAllText(ProjectSettings.GlobalizePath(path), header + fields);
    }

    private static void VerifyTableLookup()
    {
        Entry[] entries =
        {
            new("alpha", 1),
            new("BETA", 2),
        };
        var table = new ConfigTable<string, Entry>(
            entries,
            static entry => entry.Id,
            StringComparer.OrdinalIgnoreCase);

        AssertEqual(2, table.Count, "ConfigTable Count 错误");
        AssertEqual(1, table.Get("ALPHA").Value, "Get 没有使用指定比较器");
        Assert(table.TryGet("beta", out Entry? beta), "TryGet 没有找到已有键");
        AssertEqual(2, beta!.Value, "TryGet 返回配置项错误");
    }

    private static void VerifyMissingTableKey()
    {
        var table = new ConfigTable<string, Entry>(
            new[] { new Entry("known", 1) },
            static entry => entry.Id);

        Assert(!table.TryGet("missing", out Entry? missing), "缺失键 TryGet 返回 true");
        Assert(missing is null, "缺失键 TryGet 没有输出 null");
        AssertThrows<KeyNotFoundException>(
            () => table.Get("missing"),
            "缺失键 Get 没有抛出 KeyNotFoundException");
    }

    private static void VerifyInvalidTableEntries()
    {
        AssertThrows<ArgumentException>(
            static () => new ConfigTable<string, Entry>(
                new[] { new Entry("same", 1), new Entry("same", 2) },
                static entry => entry.Id),
            "重复键没有被拒绝");

        AssertThrows<ArgumentException>(
            static () => new ConfigTable<string, Entry>(
                new Entry[] { new("valid", 1), null! },
                static entry => entry.Id),
            "空配置项没有被拒绝");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"{message}；期望 {expected}，实际 {actual}");
        }
    }

    private static TException AssertThrows<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }

        throw new InvalidOperationException(message);
    }

    private sealed record Entry(string Id, int Value);
}
