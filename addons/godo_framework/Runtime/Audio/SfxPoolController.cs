using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>AudioService 内部的非空间音效池与并发限制。</summary>
internal sealed class SfxPoolController : IDisposable
{
    private delegate TResult PlaybackResultFactory<TResult>(
        SfxPlaybackStatus status,
        SfxPlaybackHandle handle);

    private static readonly PlaybackResultFactory<bool> LegacyResultFactory =
        static (status, _) => status == SfxPlaybackStatus.Started;
    private static readonly PlaybackResultFactory<SfxPlaybackResult> ControlledResultFactory =
        static (status, handle) => new SfxPlaybackResult(status, handle);

    private readonly NodePool<SfxVoice> _pool;
    private readonly Node _voiceRoot;
    private readonly SfxAdmissionState<SfxVoice> _admission;
    private readonly Dictionary<ulong, OwnerBinding> _ownerBindings = new();
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly CancellationToken _lifetimeToken;
    private readonly int _maxVoices;
    private int _requestVersion;
    private bool _disposed;

    public int ActiveCount => _admission.ActiveCount;
    public int PendingCount => _admission.PendingCount;
    public int PreparedCount => _pool.ActiveCount + _pool.IdleCount;
    public int MaxVoices => _maxVoices;
    public long RejectedCount => _admission.RejectedCount;
    public long PreemptedCount => _admission.PreemptedCount;

    public SfxPoolController(
        PackedScene voiceScene,
        Node voiceRoot,
        int maxVoices,
        int initialVoices)
    {
        _voiceRoot = voiceRoot ?? throw new ArgumentNullException(nameof(voiceRoot));

        if (maxVoices <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxVoices), "最大音效数量必须大于 0。");
        if (initialVoices < 0 || initialVoices > maxVoices)
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialVoices),
                "初始音效数量必须在 0 到最大音效数量之间。");
        }

        _maxVoices = maxVoices;
        _admission = new SfxAdmissionState<SfxVoice>(maxVoices);
        _lifetimeToken = _lifetimeCancellation.Token;
        _pool = new NodePool<SfxVoice>(voiceScene, initialVoices, maxVoices);
    }

    public Task<bool> PlayAsync(ResourceKey key) =>
        PlayCoreAsync(
            key,
            new SfxPlaybackOptions(),
            LegacyResultFactory);

    public Task<bool> PlayAsync(
        ResourceKey key,
        float volumeLinear,
        float pitchScale)
    {
        ValidatePlaybackParameters(volumeLinear, pitchScale);
        return PlayCoreAsync(
            key,
            new SfxPlaybackOptions(volumeLinear, pitchScale),
            LegacyResultFactory);
    }

    public Task<SfxPlaybackResult> PlayAsync(
        ResourceKey key,
        SfxPlaybackOptions options,
        Node? owner = null)
    {
        options = options.Normalize();
        ValidateOptions(options);
        return PlayCoreAsync(key, options, ControlledResultFactory, owner);
    }

    public Task PrepareAsync(
        ResourceKey key,
        CancellationToken cancellationToken)
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();
        return PrepareCoreAsync(key, cancellationToken);
    }

    public int Prewarm(int targetVoiceCount)
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();

        if (targetVoiceCount < 0 || targetVoiceCount > _maxVoices)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetVoiceCount),
                $"SFX Voice 预热目标必须在 0 到 {_maxVoices} 之间。");
        }

        return _pool.PrewarmTo(targetVoiceCount);
    }

    public bool IsPlaying(SfxPlaybackHandle handle)
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();
        return handle.IsValid && _admission.TryGetVoice(handle.Value, out _);
    }

    public bool TryStop(SfxPlaybackHandle handle)
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();

        if (!handle.IsValid || !_admission.TryGetVoice(handle.Value, out SfxVoice? voice))
            return false;

        ReleaseVoice(voice!);
        return true;
    }

    private async Task<TResult> PlayCoreAsync<TResult>(
        ResourceKey key,
        SfxPlaybackOptions options,
        PlaybackResultFactory<TResult> resultFactory,
        Node? owner = null)
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();
        if (owner is not null && !IsAvailableOwner(owner))
            throw new ArgumentException("音效所属节点必须已入树且未等待释放。", nameof(owner));

        SfxAdmissionState<SfxVoice>.AdmissionDecision admission = _admission.Reserve(
            key,
            options.Priority,
            options.MaxConcurrentPerKey,
            options.AllowStealLowerPriority);
        if (!admission.Accepted)
            return resultFactory(admission.Status, default);

        ulong playbackId = admission.PlaybackId;
        int requestVersion = _requestVersion;
        OwnerBinding? binding = null;
        bool reservationTransferred = false;

        try
        {
            if (owner is not null)
            {
                binding = new OwnerBinding(this, playbackId, owner);
                _ownerBindings.Add(playbackId, binding);
                binding.Subscribe();
                owner = null;
            }

            if (admission.PreemptedPlaybackId != 0)
                UnbindOwner(admission.PreemptedPlaybackId);
            if (admission.PreemptedVoice != null)
                RecyclePreemptedVoice(admission.PreemptedVoice);

            VerifyRequest(requestVersion, binding);
            ResourceLoadOperation<AudioStream> operation = ResourceHub.LoadAsync<AudioStream>(key);
            AudioStream stream;
            try
            {
                stream = await operation.Completion;
            }
            catch
            {
                VerifyRequest(requestVersion, binding);
                if (_admission.ConsumePreempted(playbackId))
                    return resultFactory(SfxPlaybackStatus.PreemptedBeforeStart, default);

                throw;
            }

            VerifyRequest(requestVersion, binding);
            if (_admission.ConsumePreempted(playbackId))
                return resultFactory(SfxPlaybackStatus.PreemptedBeforeStart, default);

            MainThreadGuard.VerifyAccess();
            ThrowIfDisposed();

            SfxVoice voice = _pool.Acquire(_voiceRoot);
            try
            {
                // 挂载 Voice 可触发场景回调，期间请求可能已被取消或抢占。
                VerifyRequest(requestVersion, binding);
                if (_admission.ConsumePreempted(playbackId))
                    return resultFactory(SfxPlaybackStatus.PreemptedBeforeStart, default);

                if (!_admission.Activate(playbackId, voice))
                    throw new InvalidOperationException("SFX 请求的准入预留状态已丢失。");

                reservationTransferred = true;
                voice.PlaybackFinished += OnPlaybackFinished;
                voice.PlayStream(stream, options.VolumeLinear, options.PitchScale);
            }
            catch
            {
                if (reservationTransferred && _admission.TryGetVoice(playbackId, out SfxVoice? active))
                    ReleaseVoice(active!);
                throw;
            }
            finally
            {
                if (!reservationTransferred)
                    _pool.Release(voice);
            }

            return resultFactory(SfxPlaybackStatus.Started, new SfxPlaybackHandle(playbackId));
        }
        catch (Exception exception) when (
            exception is not AudioPlaybackException &&
            exception is not OperationCanceledException)
        {
            throw new AudioPlaybackException(
                key,
                AudioGroup.Sfx,
                $"音效加载或播放准备失败: {key.Value}",
                exception);
        }
        finally
        {
            if (!reservationTransferred)
            {
                UnbindOwner(playbackId);
                _admission.AbandonPending(playbackId);
            }
        }
    }

    private void VerifyRequest(int requestVersion, OwnerBinding? binding)
    {
        if (requestVersion != _requestVersion)
            throw new OperationCanceledException("音效加载完成前已停止全部音效。");
        if (binding?.OwnerExited == true || binding?.Owner is { } owner && !IsAvailableOwner(owner))
            throw new OperationCanceledException("音效开始前所属节点已退树或正在释放。");
    }

    private static bool IsAvailableOwner(Node owner) =>
        GodotObject.IsInstanceValid(owner) && owner.IsInsideTree() && !owner.IsQueuedForDeletion();

    private void OnOwnerExited(OwnerBinding binding)
    {
        if (!_ownerBindings.TryGetValue(binding.PlaybackId, out OwnerBinding? current) ||
            !ReferenceEquals(current, binding))
            return;

        binding.OwnerExited = true;
        if (_admission.TryGetVoice(binding.PlaybackId, out SfxVoice? voice))
        {
            ReleaseVoice(voice!);
        }
        else
        {
            _admission.AbandonPending(binding.PlaybackId);
            UnbindOwner(binding.PlaybackId);
        }
    }

    private void UnbindOwner(ulong playbackId)
    {
        if (_ownerBindings.Remove(playbackId, out OwnerBinding? binding))
            binding.Unsubscribe();
    }

    private async Task PrepareCoreAsync(
        ResourceKey key,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CancellationTokenSource? linkedCancellation = null;

        try
        {
            CancellationToken waitToken = _lifetimeToken;
            if (cancellationToken.CanBeCanceled)
            {
                linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    _lifetimeToken);
                waitToken = linkedCancellation.Token;
            }

            ResourceLoadOperation<AudioStream> operation =
                ResourceHub.LoadAsync<AudioStream>(key);
            await operation.Completion.WaitAsync(waitToken);
        }
        catch (OperationCanceledException exception)
            when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(
                "调用方取消了 SFX 资源准备。底层共享加载可能仍会完成。",
                exception,
                cancellationToken);
        }
        catch (OperationCanceledException exception)
            when (_lifetimeToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(
                "AudioService 已退出，SFX 资源准备停止等待。底层共享加载可能仍会完成。",
                exception,
                _lifetimeToken);
        }
        catch (Exception exception) when (exception is not AudioPlaybackException)
        {
            throw new AudioPlaybackException(
                key,
                AudioGroup.Sfx,
                $"音效资源准备失败: {key.Value}",
                exception);
        }
        finally
        {
            linkedCancellation?.Dispose();
        }
    }

    private static void ValidatePlaybackParameters(
        float volumeLinear,
        float pitchScale)
    {
        if (!float.IsFinite(volumeLinear) || volumeLinear < 0f || volumeLinear > 1f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(volumeLinear),
                "单次音效线性音量必须是 0 到 1 之间的有限值。");
        }

        if (!float.IsFinite(pitchScale) || pitchScale <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pitchScale),
                "单次音效音高倍率必须是有限正数。");
        }
    }

    private static void ValidateOptions(SfxPlaybackOptions options)
    {
        ValidatePlaybackParameters(options.VolumeLinear, options.PitchScale);

        if (options.Priority < SfxPriority.Low || options.Priority > SfxPriority.Critical)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "SFX 优先级不是已定义值。");
        }

        if (options.MaxConcurrentPerKey < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "相同 SFX 并发上限不能小于 0。");
        }
    }

    public void StopAll()
    {
        MainThreadGuard.VerifyAccess();
        ThrowIfDisposed();
        _requestVersion++;
        foreach (OwnerBinding binding in _ownerBindings.Values)
            binding.Unsubscribe();
        _ownerBindings.Clear();
        _admission.CancelPending();

        SfxVoice[] voices = _admission.GetActiveSnapshot();
        for (int i = 0; i < voices.Length; i++)
            ReleaseVoice(voices[i]);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _lifetimeCancellation.Cancel();
        StopAll();
        _pool.Dispose();
        _lifetimeCancellation.Dispose();
        _disposed = true;
    }

    private void OnPlaybackFinished(SfxVoice voice)
    {
        MainThreadGuard.VerifyAccess();
        if (!_disposed)
            ReleaseVoice(voice);
    }

    private void ReleaseVoice(SfxVoice voice)
    {
        if (!_admission.Release(voice, out ulong playbackId))
            return;

        UnbindOwner(playbackId);
        RecyclePreemptedVoice(voice);
    }

    private void RecyclePreemptedVoice(SfxVoice voice)
    {
        voice.PlaybackFinished -= OnPlaybackFinished;
        _pool.Release(voice);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed class OwnerBinding(SfxPoolController controller, ulong playbackId, Node owner)
    {
        public ulong PlaybackId { get; } = playbackId;
        public Node? Owner { get; private set; } = owner;
        public bool OwnerExited { get; set; }

        public void Subscribe() => Owner!.TreeExited += OnTreeExited;

        public void Unsubscribe()
        {
            if (Owner is { } node && GodotObject.IsInstanceValid(node))
                node.TreeExited -= OnTreeExited;
            Owner = null;
        }

        private void OnTreeExited() => controller.OnOwnerExited(this);
    }
}
