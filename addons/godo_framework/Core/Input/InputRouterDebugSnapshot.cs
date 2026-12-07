namespace GoDo;

#if DEBUG
/// <summary>InputActionRouter 的 Debug-only 当前状态。</summary>
internal readonly record struct InputRouterDebugSnapshot(
    bool IsRegistered,
    ulong RouteRevision,
    ulong LastDispatchSequence,
    InputRouterDebugScopeEntry[] Scopes);

/// <summary>按实际派发优先级排列的路由 Scope。</summary>
internal readonly record struct InputRouterDebugScopeEntry(
    int Order,
    string DebugName,
    int BindingCount);
#endif
