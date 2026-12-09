using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class UiService : Node
{
    private readonly record struct UiOpenRequest<TView>(
        UiId Id,
        ResourceKey Key,
        UiLayer Layer,
        Action<TView>? Configure,
        Action<float>? OnProgress,
        CancellationToken Token)
        where TView : Control;

    private static class UiOpenPipeline
    {
        public static Task<TView> Open<TView>(
            UiService service,
            UiOpenRequest<TView> request,
            bool fromCache,
            UiRuntimeConfigEntry entry = default)
            where TView : Control
        {
            if (fromCache)
                return CompleteCached(service, request, entry);

            ResourceLoadOperation<PackedScene> operation = ResourceHub.LoadAsync<PackedScene>(request.Key);
            if (request.OnProgress is not null)
                operation.ProgressChanged += request.OnProgress;

            UiOpenCancellation cancellation = CreateUiOpenCancellation(request.Token, request.Configure);
            if (request.Id.IsValid)
                service._openTracker.AddOpening(request.Id, cancellation);
            else
                service._openTracker.AddDirectOpening(request.Layer, request.Key, cancellation);

            int sceneVersion = request.Layer == UiLayer.Scene ? service._sceneVersion : -1;
            return CompleteLoadedAsync(service, request, operation, cancellation, sceneVersion);
        }

        private static Task<TView> CompleteCached<TView>(
            UiService service,
            UiOpenRequest<TView> request,
            UiRuntimeConfigEntry entry)
            where TView : Control
        {
            UiOpenCancellation cancellation = CreateUiOpenCancellation(request.Token, request.Configure);
            service._openTracker.AddOpening(request.Id, cancellation);
            try
            {
                request.OnProgress?.Invoke(1f);
                cancellation.ThrowIfCancellationRequested();
                request.Token.ThrowIfCancellationRequested();
#if DEBUG
                cancellation.SetDebugPhase(UiDebugOpenPhase.Preparing);
#endif
                TView view = service.TakeCachedOrInstantiate<TView>(request.Id, entry);
                Commit(service, request, cancellation, view);
                service.RegisterConfiguredView(view, request.Id, entry, out _);
#if DEBUG
                service._debug.RecordOpenSuccess(request.Id, request.Key, request.Layer, cancellation);
#endif
                return Task.FromResult(view);
            }
            catch (OperationCanceledException exception)
            {
#if DEBUG
                service._debug.RecordOpenCancellation(request.Id, request.Key, request.Layer, cancellation, exception);
#endif
                return Task.FromCanceled<TView>(exception.CancellationToken);
            }
            catch (Exception exception)
            {
#if DEBUG
                service._debug.RecordOpenFailure(request.Id, request.Key, request.Layer, cancellation, exception);
#endif
                return Task.FromException<TView>(exception);
            }
            finally
            {
                service._openTracker.RemoveOpening(request.Id, cancellation);
            }
        }

        private static async Task<TView> CompleteLoadedAsync<TView>(
            UiService service,
            UiOpenRequest<TView> request,
            ResourceLoadOperation<PackedScene> operation,
            UiOpenCancellation cancellation,
            int sceneVersion)
            where TView : Control
        {
            try
            {
                TView view = await LoadAndMountAsync(service, request, operation, cancellation, sceneVersion);
                if (request.Id.IsValid)
                    service.RegisterConfiguredView(view, request.Id, service._config.Get(request.Id), out _);

#if DEBUG
                service._debug.RecordOpenSuccess(request.Id, request.Key, request.Layer, cancellation);
#endif
                return view;
            }
#if DEBUG
            catch (OperationCanceledException exception)
            {
                service._debug.RecordOpenCancellation(request.Id, request.Key, request.Layer, cancellation, exception);
                throw;
            }
            catch (Exception exception)
            {
                service._debug.RecordOpenFailure(request.Id, request.Key, request.Layer, cancellation, exception);
                throw;
            }
#endif
            finally
            {
                if (request.Id.IsValid)
                    service._openTracker.RemoveOpening(request.Id, cancellation);
                else
                    service._openTracker.RemoveDirectOpening(request.Layer, cancellation);
            }
        }

        private static async Task<TView> LoadAndMountAsync<TView>(
            UiService service,
            UiOpenRequest<TView> request,
            ResourceLoadOperation<PackedScene> operation,
            UiOpenCancellation cancellation,
            int sceneVersion)
            where TView : Control
        {
            CancellationTokenRegistration registration = default;
            try
            {
                PackedScene scene;
                try
                {
                    if (request.Token.CanBeCanceled)
                    {
                        registration = request.Token.Register(
                            static state => ((UiOpenCancellation)state!).RequestFromCaller(),
                            cancellation);
                    }

                    Task completed = await Task.WhenAny(operation.Completion, cancellation.Completion);
                    if (completed != operation.Completion)
                        await cancellation.Completion;

                    scene = await operation.Completion;
                    cancellation.ThrowIfCancellationRequested();
                    request.Token.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    throw new UiOpenException(
                        request.Key,
                        UiOpenPhase.Loading,
                        $"UI 场景无法异步加载：{request.Key.Value}",
                        exception);
                }

                service.VerifyReady();
                if (request.Layer == UiLayer.Scene && sceneVersion != service._sceneVersion)
                {
                    throw new OperationCanceledException(
                        $"异步 Scene UI 加载期间主场景已经变更：{request.Key.Value}");
                }

                service.PruneInvalidEntries();
#if DEBUG
                cancellation.SetDebugPhase(UiDebugOpenPhase.Preparing);
#endif
                TView view = UiViewFactory.InstantiateView<TView>(scene, request.Key);
                Commit(service, request, cancellation, view);
                service.RestoreOpenedFocus(view, request.Layer);
                return view;
            }
            finally
            {
                registration.Dispose();
                if (request.OnProgress is not null)
                    operation.ProgressChanged -= request.OnProgress;
            }
        }

        private static void Commit<TView>(
            UiService service,
            UiOpenRequest<TView> request,
            UiOpenCancellation cancellation,
            TView view)
            where TView : Control
        {
#if DEBUG
            cancellation.SetDebugPhase(UiDebugOpenPhase.Committing);
#endif
            service.ConfigureAndMount(view, request.Key, request.Layer, request.Configure);
        }

        private static UiOpenCancellation CreateUiOpenCancellation<TView>(
            CancellationToken cancellationToken,
            Action<TView>? configure)
            where TView : Control
        {
#if DEBUG
            (string displayName, string fullName) = GetDebugOpeningSource(configure);
            return new UiOpenCancellation(cancellationToken, displayName, fullName);
#else
            return new UiOpenCancellation(cancellationToken);
#endif
        }

#if DEBUG
        private static (string DisplayName, string FullName) GetDebugOpeningSource<TView>(
            Action<TView>? configure)
            where TView : Control
        {
            if (configure is null)
                return ("未知", "未提供 configure 委托");

            Type? sourceType = configure.Target?.GetType() ?? configure.Method.DeclaringType;
            string typeName = sourceType?.Name ?? "<未知类型>";
            string fullTypeName = sourceType?.FullName ?? typeName;
            if (configure.Target is null)
            {
                return (
                    "静态",
                    TruncateDebugSource($"静态 · {fullTypeName}.{configure.Method.Name}"));
            }

            return (
                TruncateDebugSource(typeName),
                TruncateDebugSource(fullTypeName));
        }

        private static string TruncateDebugSource(string value) =>
            value.Length <= MaxDebugSourceTextLength
                ? value
                : value[..MaxDebugSourceTextLength];
#endif
    }
}
