# Procedure 使用说明

Procedure 是顶层游戏流程切换服务，用来表达启动、主菜单、加载、游戏中、暂停、结算和返回菜单等全局阶段。它借用状态机思想，但不是通用 StateMachine 框架，也不内置任何具体业务流程。

## 适用场景

- 需要在多个顶层阶段之间串行切换。
- 需要为每个阶段提供对称的进入和退出清理。
- 需要避免按钮连点或异步过渡导致重复切换。
- 需要把 Scene、UI、Audio、Save 等服务的调用顺序集中到业务流程类中。

## 非适用场景

- 角色 Idle / Run / Attack 等局部状态。
- AI、战斗阶段、技能阶段等玩法状态机。
- UI 内部页面的小范围切换。
- 需要流程栈、层级状态机、黑板或自动发现的复杂状态系统。

这些需求可以由游戏项目自行实现；只有出现跨项目重复痛点后，才考虑抽象新的通用机制。

## 快速上手

业务项目定义自己的流程类：

```csharp
using System.Threading.Tasks;
using GoDo;

public sealed class MainMenuProcedure : IProcedure
{
    public string Name => "MainMenu";

    public async Task EnterAsync(ProcedureContext context)
    {
        IUiService ui = context.GetService<IUiService>();
        IAudioService audio = context.GetService<IAudioService>();

        // 打开主菜单 UI、播放菜单 BGM 等。
        await Task.CompletedTask;
    }

    public Task ExitAsync(ProcedureContext context)
    {
        // 关闭主菜单 UI、清理临时状态等。
        return Task.CompletedTask;
    }
}
```

发起切换：

```csharp
IProcedureService procedures = Services.Get<IProcedureService>();
await procedures.ChangeAsync<MainMenuProcedure>();
```

无参且具有 `public` 构造函数的 Procedure 可使用泛型重载；需要携带本次业务数据时，显式创建流程实例：

```csharp
await procedures.ChangeAsync(new ResultProcedure(score, isNewRecord));
```

GoDoRuntime 只注册 `IProcedureService`，不会自动进入任何业务流程。游戏项目应在自己的启动场景或启动脚本中决定第一个 Procedure。

## Public API

### IProcedure

```csharp
public interface IProcedure
{
    string Name { get; }
    Task EnterAsync(ProcedureContext context);
    Task ExitAsync(ProcedureContext context);
}
```

- `Name`：用于诊断和异常信息。
- `EnterAsync`：进入流程。
- `ExitAsync`：退出流程。

### IProcedureService

```csharp
public interface IProcedureService
{
    event Action<ProcedureChangeException>? RequestedChangeFailed;
    IProcedure? Current { get; }
    bool IsChanging { get; }
    Task ChangeAsync(IProcedure next);
    Task ChangeAsync<TProcedure>() where TProcedure : IProcedure, new();
}
```

- `RequestedChangeFailed`：仅在 Context 请求的延迟切换失败且服务状态已经复位后通知；直接 `ChangeAsync` 的失败仍由返回任务传播，关闭取消不通知。
- `Current`：当前已成功进入的流程；无流程或进入失败后为 `null`。
- `IsChanging`：是否正在切换。
- `ChangeAsync`：退出当前流程并进入目标流程。
- `ChangeAsync<TProcedure>`：创建并进入具有 `public` 无参构造函数的目标流程；需要传递业务数据时使用实例重载。

### ProcedureContext

```csharp
public sealed class ProcedureContext
{
    public bool IsActive { get; }
    public CancellationToken LifetimeToken { get; }
    public EventScope Events { get; }
    public TService GetService<TService>() where TService : class;
    public bool TryGetService<TService>(out TService? service) where TService : class;
    public void RegisterCleanup(Action cleanup);
    public void RegisterCleanup(IDisposable disposable);
    public void RequestChange(IProcedure next);
    public void RequestChange<TProcedure>() where TProcedure : IProcedure, new();
    public bool TryRequestChange(IProcedure next);
    public bool TryRequestChange<TProcedure>() where TProcedure : IProcedure, new();
}
```

Procedure 模块本身不直接依赖 Scene、UI、Audio、Save 等具体服务。业务 Procedure 可以通过 `ProcedureContext` 显式获取服务；使用 `LifetimeToken`、`Events` 和 `RegisterCleanup` 把异步工作、事件监听及同步资源绑定到本次激活。清理按登记逆序执行。需要判断流程请求是否被首请求仲裁接受时使用 `TryRequestChange`。

## 切换语义

`ChangeAsync(next)` 的顺序为：

1. 验证主线程、目标流程和并发状态。
2. 如果存在旧流程，调用旧流程 `ExitAsync(context)`。
3. 将 `Current` 置为 `null`。
4. 调用新流程 `EnterAsync(context)`。
5. 进入成功后，将 `Current` 更新为新流程。
6. 无论成功或失败，最终复位 `IsChanging`。

`ChangeAsync` 不允许重入。流程内部或当前流程暴露给 UI 的业务方法需要切换流程时，应调用 `ProcedureContext.RequestChange(next)`。请求不会递归执行；ProcedureService 会在当前 Enter / Exit 或当前调用边界安全结束后串行处理。每次 Procedure 激活只接受第一个请求，后续请求不会覆盖目标；`TryRequestChange` 会以 `false` 明确返回拒绝结果。

一次连续切换最多完成 64 次进入，初始请求计一次。连续请求在第 65 次进入前被拒绝，最后一次成功进入的流程和它的 Context 保持有效。业务可检查请求链并通过新的 `ChangeAsync` 显式恢复。

## 失败语义

- `next == null`：抛出 `ArgumentNullException`。
- 已有切换正在执行时直接调用 `ChangeAsync`：抛出 `ProcedureChangeException`。
- 连续切换超限：在退出最后成功的流程之前抛出 `ProcedureChangeException`，`Phase` 为 `Requesting`，`ProcedureName` 指向被拒绝的下一流程。直接调用的任务传播异常，Context 发起的请求在状态复位后触发 `RequestedChangeFailed` 并向 ErrorHub 报告。
- 旧流程 `ExitAsync` 失败：抛出 `ProcedureChangeException`，不进入新流程，`Current` 保持旧流程。
- 新流程 `EnterAsync` 失败：抛出 `ProcedureChangeException`，`Current` 为 `null`。
- `EnterAsync` 或 `ExitAsync` 内部异常会作为 `ProcedureChangeException.InnerException` 保留。
- `ProcedureChangeException.Phase` 使用 `Requesting`、`Exiting`、`Cleanup` 或 `Entering` 标识失败边界；兼容旧构造函数产生 `Unknown`。
- 当前切换失败时，流程边界内产生但尚未执行的 `RequestChange` 会被丢弃，不会泄漏到下一次恢复切换。
- Context 请求执行失败会通过 ErrorHub 报告，并在状态复位后触发 `RequestedChangeFailed`；订阅者可以选择明确恢复目标。
- GoDoRuntime 关闭期间尚未完成的切换以 `ProcedureChangeException` 结束，内部异常为 `OperationCanceledException`，且不会重新写回 `Current`。
- 关闭时 `LifetimeToken` 的取消回调抛出异常，GoDoRuntime 会以 `Shutdown/Procedure` 为上下文报告异常，然后继续清理其余服务。
- `Name` 读取失败或返回空白时，异常和 Debug 诊断使用流程类型名作为回退。

Procedure 不会静默吞掉异常，也不会自动回滚旧流程。需要复杂恢复策略时，应由业务层明确处理。

## 生命周期与线程

- 所有公共 API 必须在 GoDoRuntime 记录的 Godot 主线程调用。
- 泛型 `ChangeAsync<TProcedure>` 和 `RequestChange<TProcedure>` 会先验证主线程，再执行目标流程构造函数。
- `IProcedureService` 由 GoDoRuntime 创建并注册到 Services。
- Context 在 Enter 失败、正常 Exit 后或服务关闭时失效；失效后不能继续登记清理、访问 `Events` 或请求切换。Exit 失败会保留当前激活及其资源。
- 推荐由当前 Procedure 决定下一步流程；UI 和场景脚本只通知当前 Procedure 玩家意图。
- GoDoRuntime 退出时会清空当前 Procedure 引用，但不会调用业务 Procedure 的 `ExitAsync`。项目退出阶段如需保存或清理业务状态，应由业务层主动完成。
- Procedure 对象由业务项目创建，框架不负责复用、释放或自动发现。

## 性能

Procedure 切换不是高频路径。首版优先保证生命周期清楚和失败可见，不为每帧零分配做额外复杂化。不要在 `_Process` 中频繁调用 `ChangeAsync`。

Debug 构建会保留上一个流程、当前目标、待处理请求、被仲裁拒绝的目标与原因、最近成功和最近一次失败的简短诊断。Entering/Exiting 期间还会使用已有单调起点报告当前切换耗时；并发拒绝不会重置正在进行的计时，切换结束后当前耗时归零，最近耗时保留本次总耗时。失败信息最多保存 256 个字符，不持有原始 Exception；只读 Debugger 仅在 Procedure 或“运行链路”页面被选中时读取。Release 构建不包含这些诊断状态。

## 常见误用

- 把角色状态、AI 状态放进 Procedure。
- 在 Procedure 内写具体玩法规则，把流程类变成大控制器。
- 在 `GoDoRuntime` 中主动进入业务 Procedure。
- 在 `EnterAsync` 或 `ExitAsync` 中直接调用 `ChangeAsync` 发起递归切换；应使用 `RequestChange`。
- 依赖 `Current` 表示“上一次退出过的流程”；`Current` 只表示当前成功进入的流程。

## 验证

自动回归入口：

```text
Verification/Automated/ProcedureRegression.tscn
```

覆盖范围：

- 初始状态为空。
- 首次进入流程。
- `ExitAsync` → `EnterAsync` 切换顺序。
- 并发切换拒绝。
- 阻塞 Enter 期间当前耗时增长，结束后清零。
- `ExitAsync` 失败保留旧流程。
- `EnterAsync` 失败后当前流程为空。
- `ProcedureContext` 获取已注册服务。
- `EnterAsync` 内部通过 `RequestChange` 请求后续流程。
- 当前流程方法通过 `RequestChange` 请求切换。
- 恰好达到连续切换上限仍成功。超限保留最后一次激活，已经丢弃的请求在显式恢复后不会重放。覆盖直接调用、Context 请求及其失败通知。
- 进入或退出失败后清理待处理请求。
- Shutdown 取消尚未完成的异步切换。
- 泛型入口在线程验证前不创建流程。
- `Name` 读取失败时保留原始生命周期异常。

手动验证建议：

- 用真实业务流程验证主菜单进入游戏。
- 连续点击开始按钮不会重复切换。
- 返回主菜单时 UI、场景、音频清理符合预期。
