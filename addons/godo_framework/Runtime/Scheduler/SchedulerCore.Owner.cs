using Godot;

#nullable enable

namespace GoDo;

internal sealed partial class SchedulerCore
{
    private SchedulerOwnerRegistry _ownerRegistry = null!;

    /// <summary>当前绑定了至少一个任务的场景 Owner 数量，仅用于回归与诊断。</summary>
    internal int OwnerCount => _ownerRegistry.OwnerCount;

    /// <summary>当前绑定到场景 Owner 的任务数量，仅用于回归与诊断。</summary>
    internal int OwnedHandleCount => _ownerRegistry.HandleCount;

    partial void InitializeOwnerTracking() =>
        _ownerRegistry = new SchedulerOwnerRegistry(CancelOwned);

    partial void ValidateOwner(ScheduleOptions options) => _ownerRegistry.Validate(options.Owner);

    partial void TrackOwner(ScheduleOptions options, ScheduleHandle handle) =>
        _ownerRegistry.Track(options.Owner, handle);

    partial void UntrackOwner(ScheduleHandle handle) => _ownerRegistry.Untrack(handle);

    partial void ClearOwners() => _ownerRegistry.Clear();

#if DEBUG
    partial void CaptureOwnerDebug(ScheduleOptions options, ScheduledEntry entry)
    {
        if (options.Owner is Node owner)
            entry.SetOwnerDebug(owner.Name.ToString(), owner.GetPath().ToString(), owner.GetInstanceId());
    }
#endif
}
