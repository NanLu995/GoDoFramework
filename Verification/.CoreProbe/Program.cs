using System;
using GoDoFramework.Verification;

try
{
    int passed = StateMachineRegressionCases.Run(
        name => Console.WriteLine($"[CoreProbe] PASS: {name}"));
    Console.WriteLine($"[CoreProbe] PASS ({passed}/{StateMachineRegressionCases.ExpectedCount})");
    ResourceRegistryRegression.Run();
    Console.WriteLine("[CoreProbe] Resources PASS (3/3)");
    SchedulerRegression.Run();
    Console.WriteLine("[CoreProbe] Scheduler PASS (3/3)");
    DiagnosticsRegression.Run();
    Console.WriteLine("[CoreProbe] Diagnostics and Events PASS (3/3)");
    InputRegression.Run();
    Console.WriteLine("[CoreProbe] Input PASS (2/2)");
    DataAndAudioRegression.Run();
    Console.WriteLine("[CoreProbe] Settings, Save and Audio PASS (3/3)");
    ObservableValueRegression.Run();
    Console.WriteLine("[CoreProbe] ObservableValue PASS (5/5)");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"[CoreProbe] FAIL: {exception}");
    return 1;
}
