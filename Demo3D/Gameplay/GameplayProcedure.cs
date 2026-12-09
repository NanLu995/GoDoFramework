using System;
using System.Threading.Tasks;
using Godot;
using GoDo;

#nullable enable

namespace Demo3D;

/// <summary>管理 3D 关卡、HUD 与收集完成后的流程切换。</summary>
public sealed class GameplayProcedure : IProcedure
{
    private const int CollectibleTotal = 5;

    private ProcedureContext? _context;
    private PauseModal? _pauseModal;
    private IDisposable? _pauseRequest;
    private UiScope<ReturnToMenuConfirmation>? _returnConfirmation;
    private ObservableValue<int>? _collectedCount;

    public string Name => "Gameplay";

    public async Task EnterAsync(ProcedureContext context)
    {
        _context = context;
        _pauseModal = null;
        var collectedCount = new ObservableValue<int>(0);
        _collectedCount = collectedCount;
        IUiService ui = context.GetService<IUiService>();
        context.LifetimeToken.Register(ReleasePause);
        context.RegisterCleanup(() =>
        {
            if (ReferenceEquals(_context, context))
            {
                _context = null;
                _collectedCount = null;
                CloseGameplayMenus(ui);
            }
        });
        using (UiScope<LoadingOverlay> loading = ui.OpenScoped<LoadingOverlay>(
            Demo3DKeys.LoadingOverlay,
            UiLayer.Overlay))
        {
            await context.GetService<ISceneService>().ChangeAsync(
                Demo3DKeys.GameplayScene,
                loading.View.SetProgress,
                context.LifetimeToken);
        }

        context.GetService<ICameraService>().ActivatePrimary(Demo3DKeys.GameplayCamera);
        context.RegisterCleanup(OpenHud(ui));
        context.Events.On<CollectibleCollectedEvent>(OnCollectibleCollected);
        context.Events.On<PauseRequestedEvent>(OnPauseRequested);
        context.Events.On<ResumeSelectedEvent>(OnResumeSelected);
        context.Events.On<ReturnToMenuSelectedEvent>(OnReturnToMenuSelected);
        context.GetService<IInputService>().SetBaseContext(Demo3DInput.Gameplay);
        EventChannel.Emit(new CollectionProgressChangedEvent(collectedCount.Value, CollectibleTotal));
    }

    public Task ExitAsync(ProcedureContext context)
    {
        _context = null;
        _collectedCount = null;
        CloseGameplayMenus(context.GetService<IUiService>());
        return Task.CompletedTask;
    }

    private void OnCollectibleCollected(CollectibleCollectedEvent evt)
    {
        if (_context is not { } context || _collectedCount is not { } collectedCount)
            throw new InvalidOperationException("GameplayProcedure 尚未进入，不能处理收集事件。");

        int current = collectedCount.Value + 1;
        collectedCount.Value = current;
        EventChannel.Emit(new CollectionProgressChangedEvent(current, CollectibleTotal));
        if (current >= CollectibleTotal)
            context.TryRequestChange<ResultProcedure>();
    }

    internal UiScope<GameplayHud> OpenHud(IUiService ui)
    {
        ObservableValue<int> collectedCount = _collectedCount
            ?? throw new InvalidOperationException("GameplayProcedure 尚未初始化收集进度。");
        return ui.OpenScoped<GameplayHud>(
            Demo3DKeys.GameplayHud,
            UiLayer.Scene,
            view => view.ConfigureCollectionProgress(collectedCount, CollectibleTotal));
    }

    internal bool TryHandleCancel()
    {
        if (_context is not { } context)
            return false;

        IInputService input = context.GetService<IInputService>();
        if (input.TryGetRebinding(out IInputRebinding? rebinding) && rebinding?.IsCapturing == true)
            return false;

        IUiService ui = context.GetService<IUiService>();
        if (ui.TryGetTop(UiLayer.Modal, out Control? top))
        {
            if (top is ReturnToMenuConfirmation confirmation && ReferenceEquals(confirmation, _returnConfirmation?.View))
            {
                confirmation.Cancel();
                return true;
            }

            if (top is not PauseModal pause || !ReferenceEquals(pause, _pauseModal))
                return false;

            pause.RequestResume();
            return true;
        }

        OnPauseRequested(default);
        return true;
    }

    private void OnPauseRequested(PauseRequestedEvent _)
    {
        ProcedureContext context = RequireContext();
        if (GodotObject.IsInstanceValid(_pauseModal))
            return;

        _pauseModal = context.GetService<IUiService>().Open<PauseModal>(
            Demo3DKeys.PauseModal,
            UiLayer.Modal);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _pauseRequest = Demo3DFlowCoordinator.AcquirePause(GetSceneTree());
    }

    private void OnResumeSelected(ResumeSelectedEvent _)
    {
        if (_returnConfirmation is not null)
            return;

        IUiService ui = RequireContext().GetService<IUiService>();
        ClosePauseModal(ui);
        ReleasePause();
        if (!GetSceneTree().Paused)
            Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    private async void OnReturnToMenuSelected(ReturnToMenuSelectedEvent _)
    {
        if (_context is not { } context || _returnConfirmation is not null || !GodotObject.IsInstanceValid(_pauseModal))
            return;

        try
        {
            IUiService ui = context.GetService<IUiService>();
            UiScope<ReturnToMenuConfirmation> scope = ui.OpenScoped<ReturnToMenuConfirmation>(
                Demo3DKeys.ReturnToMenuConfirmation, UiLayer.Modal);
            _returnConfirmation = scope;

            ReturnToMenuDecision decision;
            try
            {
                decision = await scope.View.Decision.WaitAsync(context.LifetimeToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                if (ReferenceEquals(_returnConfirmation, scope))
                {
                    _returnConfirmation = null;
                    if (!context.LifetimeToken.IsCancellationRequested)
                        scope.Dispose();
                }
            }

            if (decision == ReturnToMenuDecision.Confirm && ReferenceEquals(_context, context) &&
                !context.LifetimeToken.IsCancellationRequested)
            {
                context.TryRequestChange<MainMenuProcedure>();
            }
        }
        catch (Exception exception)
        {
            ErrorHub.Report(exception, nameof(GameplayProcedure), "处理返回主菜单确认");
        }
    }

    private void CloseGameplayMenus(IUiService ui)
    {
        UiScope<ReturnToMenuConfirmation>? confirmation = _returnConfirmation;
        _returnConfirmation = null;
        try
        {
            confirmation?.Dispose();
        }
        finally
        {
            try
            {
                ClosePauseModal(ui);
            }
            finally
            {
                ReleasePause();
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }
        }
    }

    private void ClosePauseModal(IUiService ui)
    {
        if (GodotObject.IsInstanceValid(_pauseModal))
            ui.TryClose(_pauseModal!);

        _pauseModal = null;
    }

    private void ReleasePause()
    {
        _pauseRequest?.Dispose();
        _pauseRequest = null;
    }

    private ProcedureContext RequireContext() =>
        _context ?? throw new InvalidOperationException(
            "GameplayProcedure 尚未进入，不能处理游戏流程操作。");

    private static SceneTree GetSceneTree() =>
        Engine.GetMainLoop() as SceneTree ??
        throw new InvalidOperationException("Demo3D 当前没有可用的 SceneTree。");

}
