using System;
using System.IO;
using GoDo;

namespace GoDoFramework.Verification;

internal static class DataAndAudioRegression
{
    internal static void Run()
    {
        VerifySettingsPayload();
        VerifySaveSlot();
        VerifySfxAdmission();
    }

    private static void VerifySettingsPayload()
    {
        byte[] versionOne = Convert.FromHexString("0000803F0000003F0000000002656E0000000000050000D002000001");
        var expected = new SettingsPayload(1f, 0.5f, 0f, "en", SettingsWindowMode.Windowed, 1280, 720, true);
        Assert(SettingsPayloadCodec.Decode(versionOne, 1) == expected &&
            SettingsPayloadCodec.Encode(expected).AsSpan().SequenceEqual(versionOne),
            "Settings v1 的字段和二进制格式必须一致。");

        try
        {
            _ = SettingsPayloadCodec.Decode([.. versionOne, 0], 1);
        }
        catch (InvalidDataException)
        {
            return;
        }

        throw new InvalidOperationException("Settings v1 必须拒绝未知尾部数据。");
    }

    private static void VerifySaveSlot()
    {
        Assert(SaveSlot.Create("slot_01") == SaveSlot.Create("slot_01") && !default(SaveSlot).IsValid,
            "存档槽位应保持原有相等性和默认值语义。");

        try
        {
            _ = SaveSlot.Create("../invalid");
        }
        catch (ArgumentException)
        {
            return;
        }

        throw new InvalidOperationException("存档槽位必须拒绝路径分隔符。");
    }

    private static void VerifySfxAdmission()
    {
        var state = new SfxAdmissionState<object>(1);
        ResourceKey key = ResourceKey.Create("res://effect.wav");
        var pending = state.Reserve(key, SfxPriority.Low, 1, false);
        var rejected = state.Reserve(key, SfxPriority.High, 1, true);
        Assert(rejected.Status == SfxPlaybackStatus.PerKeyLimitReached,
            "同资源键的限额应先于全局优先级抢占。");

        ResourceKey otherKey = ResourceKey.Create("res://other.wav");
        var preempting = state.Reserve(otherKey, SfxPriority.High, 1, true);
        Assert(preempting.PreemptedPendingId == pending.PlaybackId && state.PendingCount == 1 &&
            state.ConsumePreempted(pending.PlaybackId), "高优先级请求应接管唯一可用位置。");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
