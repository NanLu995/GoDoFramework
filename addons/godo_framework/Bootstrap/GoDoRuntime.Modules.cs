using System;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class GoDoRuntime : Node
{
    private static readonly RuntimeModule[] Modules =
    [
        new(ShutdownOrder.Scheduler,
            static runtime => Services.Register<ISchedulerService>(runtime._schedulerService!),
            static runtime => StopService<ISchedulerService, SchedulerService>(ref runtime._schedulerService, static service => service.Shutdown())),
        new(ShutdownOrder.Scene,
            static runtime => Services.Register<ISceneService>(runtime._sceneService!),
            static runtime => StopService<ISceneService, SceneService>(ref runtime._sceneService)),
        new(ShutdownOrder.Camera,
            static runtime => Services.Register<ICameraService>(runtime._cameraService = new CameraService()),
            static runtime => StopService<ICameraService, CameraService>(ref runtime._cameraService, static service => service.Shutdown())),
        new(ShutdownOrder.Input,
            static runtime => Services.Register<IInputService>(runtime._inputService = new InputService()),
            static runtime => StopService<IInputService, InputService>(ref runtime._inputService, static service => service.Shutdown())),
        new(ShutdownOrder.InputRouter,
            static runtime => Services.Register<IInputActionRouter>(runtime._inputActionRouter = new InputActionRouter(runtime._inputService!)),
            static runtime => StopService<IInputActionRouter, InputActionRouter>(ref runtime._inputActionRouter, static service => service.Shutdown())),
        new(ShutdownOrder.Audio,
            static runtime => Services.Register<IAudioService>(runtime._audioService!),
            static runtime => StopService<IAudioService, AudioService>(ref runtime._audioService)),
        new(ShutdownOrder.Localization,
            static runtime => Services.Register<ILocalizationService>(runtime._localizationService!),
            static runtime => StopService<ILocalizationService, LocalizationService>(ref runtime._localizationService)),
        new(ShutdownOrder.DataTable,
            static runtime => Services.Register<IDataTableService>(runtime._dataTableService!),
            static runtime => StopService<IDataTableService, DataTableService>(ref runtime._dataTableService, static service => service.Shutdown())),
        new(ShutdownOrder.UI,
            static runtime => Services.Register<IUiService>(runtime._uiService!),
            static runtime => StopService<IUiService, UiService>(ref runtime._uiService)),
        new(ShutdownOrder.Save,
            static runtime => runtime.RegisterSaveServices(),
            static runtime => runtime.StopSaveServices()),
        new(ShutdownOrder.Settings,
            static runtime => Services.Register<ISettingsService>(runtime._settingsService = new SettingsService(
                runtime._audioService!, runtime._saveService!, runtime._localizationService!)),
            static runtime => StopService<ISettingsService, SettingsService>(ref runtime._settingsService, static service => service.Shutdown())),
        new(ShutdownOrder.Procedure,
            static runtime => Services.Register<IProcedureService>(runtime._procedureService = new ProcedureService()),
            static runtime => StopService<IProcedureService, ProcedureService>(ref runtime._procedureService, static service => service.Shutdown())),
    ];

    private static readonly RuntimeModule[] ShutdownModules = GetShutdownModules();

    private static readonly Action<GoDoRuntime>[] FrameUpdates =
    [
        static _ => ResourceHub.Update(),
        static runtime => runtime.UpdateInput(),
        static _ => ErrorHub.FlushPending(),
        static runtime => runtime.ReportFileLogFailures(),
    ];

    private static RuntimeModule[] GetShutdownModules()
    {
        var modules = (RuntimeModule[])Modules.Clone();
        Array.Sort(modules, static (left, right) => ((int)left.Order).CompareTo((int)right.Order));
        return modules;
    }

    private static void StopService<TContract, TService>(ref TService? service, Action<TService>? shutdown = null)
        where TContract : class
        where TService : class, TContract
    {
        TService? instance = service;
        try
        {
            if (instance is not null && (instance is not GodotObject node || IsInstanceValid(node)))
                shutdown?.Invoke(instance);
        }
        finally
        {
            service = null;
            if (instance is not null)
                Services.Unregister<TContract>(instance);
        }
    }

    private void RegisterSaveServices()
    {
        _saveService = new SaveService();
        Services.Register<ISaveService>(_saveService);
        Services.Register<ISaveMigrationService>(_saveService.Migration);
    }

    private void StopSaveServices()
    {
        try
        {
            if (_saveService is { } save)
            {
                save.Migration.Shutdown();
                Services.Unregister<ISaveMigrationService>(save.Migration);
            }
        }
        finally
        {
            StopService<ISaveService, SaveService>(ref _saveService);
        }
    }

    private void UpdateInput()
    {
        if (_inputService?.IsReady != true)
            return;

        _inputService.Update();
        _inputActionRouter?.Dispatch(_inputService.Frame);
    }

    private void ReportFileLogFailures()
    {
        if (_fileLogWriter?.TryConsumeFailure(out string failureMessage) == true)
            ErrorHub.Warn(failureMessage, "LogFile");
        if (_fileLogWriter?.TryConsumeDroppedLineCount(out int droppedLineCount) == true)
        {
            ErrorHub.Warn(
                $"文件日志队列已满，丢弃 {droppedLineCount} 条日志。",
                "LogFile",
                context: $"QueueCapacity={RollingFileLogWriter.DefaultQueueCapacity}");
        }
    }

    private readonly record struct RuntimeModule(
        ShutdownOrder Order,
        Action<GoDoRuntime> Register,
        Action<GoDoRuntime> Stop);

    private enum ShutdownOrder
    {
        Scheduler,
        Procedure,
        Settings,
        Save,
        UI,
        DataTable,
        Audio,
        Localization,
        InputRouter,
        Input,
        Camera,
        Scene,
    }
}
