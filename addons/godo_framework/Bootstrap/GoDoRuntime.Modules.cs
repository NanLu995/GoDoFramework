using System;
using System.Collections.Generic;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class GoDoRuntime : Node
{
    private static readonly RuntimeModule[] Modules =
    [
        CreateModule<ISchedulerService>(ShutdownOrder.Scheduler,
            static runtime => runtime._schedulerService!,
            static runtime => StopService<ISchedulerService, SchedulerService>(ref runtime._schedulerService, static service => service.Shutdown())),
        CreateModule<ISceneService>(ShutdownOrder.Scene,
            static runtime => runtime._sceneService!,
            static runtime => StopService<ISceneService, SceneService>(ref runtime._sceneService)),
        CreateModule<ICameraService>(ShutdownOrder.Camera,
            static runtime => runtime._cameraService = new CameraService(),
            static runtime => StopService<ICameraService, CameraService>(ref runtime._cameraService, static service => service.Shutdown())),
        CreateModule<IInputService>(ShutdownOrder.Input,
            static runtime => runtime._inputService = new InputService(),
            static runtime => StopService<IInputService, InputService>(ref runtime._inputService, static service => service.Shutdown())),
        CreateModule<IInputActionRouter>(ShutdownOrder.InputRouter,
            static runtime => runtime._inputActionRouter = new InputActionRouter(runtime._inputService!),
            static runtime => StopService<IInputActionRouter, InputActionRouter>(ref runtime._inputActionRouter, static service => service.Shutdown())),
        CreateModule<IAudioService>(ShutdownOrder.Audio,
            static runtime => runtime._audioService!,
            static runtime => StopService<IAudioService, AudioService>(ref runtime._audioService)),
        CreateModule<ILocalizationService>(ShutdownOrder.Localization,
            static runtime => runtime._localizationService!,
            static runtime => StopService<ILocalizationService, LocalizationService>(ref runtime._localizationService)),
        CreateModule<IDataTableService>(ShutdownOrder.DataTable,
            static runtime => runtime._dataTableService!,
            static runtime => StopService<IDataTableService, DataTableService>(ref runtime._dataTableService, static service => service.Shutdown())),
        CreateModule<IUiService>(ShutdownOrder.UI,
            static runtime => runtime._uiService!,
            static runtime => StopService<IUiService, UiService>(ref runtime._uiService)),
        CreateModule<ISaveService>(ShutdownOrder.Save,
            static runtime => runtime._saveService = new SaveService(),
            static runtime => StopService<ISaveService, SaveService>(ref runtime._saveService)),
        CreateModule<ISaveMigrationService>(ShutdownOrder.SaveMigration,
            static runtime => runtime._saveService!.Migration,
            static runtime => runtime.StopSaveMigration()),
        CreateModule<ISettingsService>(ShutdownOrder.Settings,
            static runtime => runtime._settingsService = new SettingsService(
                runtime._audioService!, runtime._saveService!, runtime._localizationService!, runtime._schedulerService!),
            static runtime => StopService<ISettingsService, SettingsService>(ref runtime._settingsService, static service => service.Shutdown())),
        CreateModule<IProcedureService>(ShutdownOrder.Procedure,
            static runtime => runtime._procedureService = new ProcedureService(),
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

    private static RuntimeModule CreateModule<TContract>(
        ShutdownOrder order, Func<GoDoRuntime, TContract> resolve, Action<GoDoRuntime> stop)
        where TContract : class =>
        new(typeof(TContract), order, runtime => Services.Register(resolve(runtime)), stop);

    private static void VerifyServiceRegistrations()
    {
        var contracts = new HashSet<Type>(Modules.Length);
        foreach (RuntimeModule module in Modules)
        {
            if (!contracts.Add(module.Contract))
                throw new InvalidOperationException($"GoDoRuntime 模块清单重复声明服务接口: {module.Contract.FullName}");

            Services.VerifyUnregistered(module.Contract);
        }
    }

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

    private void StopSaveMigration()
    {
        if (_saveService is not { } save)
            return;

        save.Migration.Shutdown();
        Services.Unregister<ISaveMigrationService>(save.Migration);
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
        Type Contract,
        ShutdownOrder Order,
        Action<GoDoRuntime> Register,
        Action<GoDoRuntime> Stop);

    private enum ShutdownOrder
    {
        Scheduler,
        Procedure,
        Settings,
        SaveMigration,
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
