using System;
using System.Collections.Generic;
using System.Numerics;
using GoDo;

namespace GoDoFramework.Verification;

internal static class InputRegression
{
    private static readonly InputActionId Move = InputActionId.Create("move");

    internal static void Run()
    {
        MainThreadGuard.Initialize();
        try
        {
            var host = new InputHost();
            var frame = new InputFrame(host, 2);
            if (frame.Axis1(Move) != 0.75f || !frame.JustPressed(Move) || frame.GetState(Move).Sequence != 2)
                throw new InvalidOperationException("纯 .NET 输入帧未保留采样状态。");

            var router = new InputActionRouter(host);
            int calls = 0;
            using InputRouteScope scope = router.PushScope("core-probe");
            using InputRouteBinding binding = scope.Bind(Move, InputActionTransitions.Started, (_, _) =>
            {
                calls++;
                return InputRouteResult.Handled;
            });

            router.Dispatch(new InputFrame(host, 1));
            router.Dispatch(frame);
            router.Dispatch(frame);
            if (calls != 1)
                throw new InvalidOperationException("同一采样帧应只派发一次。");
        }
        finally
        {
            MainThreadGuard.Reset();
        }
    }

    private sealed class InputHost : IInputFrameSource, IInputRouterHost
    {
        private readonly InputActionState _idle = new(
            InputActionValueType.Axis1D, Vector3.Zero, false, false, false,
            InputActionStatus.Idle, InputActionTransitions.None, 0, 0);

        private readonly InputActionState _state = new(
            InputActionValueType.Axis1D, new Vector3(0.75f, 0, 0), true, true, false,
            InputActionStatus.Ongoing, InputActionTransitions.Started, 0, 0);

        public ulong ContextRevision => 0;

        public IReadOnlyList<InputActionDescriptor> ActionDescriptors { get; } =
            [new(Move, InputActionValueType.Axis1D)];

        public ref readonly InputActionState Resolve(InputActionId action, ulong sequence) =>
            ref (sequence == 1 ? ref _idle : ref _state);

        public bool TryResolveActionIndex(InputActionId action, out int index)
        {
            index = action == Move ? 0 : -1;
            return index == 0;
        }
    }
}
