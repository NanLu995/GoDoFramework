# GFramework 与 GoDoFramework 逐模块对照

> 文档类型：研究
> 状态：仅供参考
> 权威范围：两个本地仓库的模块对应关系、已查证的差异和后续研究问题
> 最近核对：2026-12-09
> 相关入口：[GoDo 架构基线](../01_架构/架构基线.md)、[GFramework 当前架构](../../../GFramework/engineering/architecture/current-architecture.md)

参考仓库为 E:/GodotProjects/GFramework，评估目标为 E:/GodotProjects/GoDoFramework。下文区分框架公共能力、可选集成和 Demo3D 实现。箭头式候选或优先级属于研究判断。模块对照以本地源码和已有用例为依据，两个项目之间的性能、平台兼容性和整体稳定性仍需同条件验证。

## 两边都有的模块

| 模块 | GFramework | GoDoFramework | 可继续研究的差距 |
| --- | --- | --- | --- |
| 1. Runtime 启停 | 可等待就绪和共享停止结果，取消启动后等待清理，按已尝试启动记录逆序回滚。 | 单一 Autoload、同步装配、显式关闭顺序。已新增可等待就绪、共享主动停止和早期启动回滚。 | [已实现并验收](#1-runtime-启停)。异步启动参与者和主动取消初始化待真实框架服务验证。 |
| 2. 服务装配 | 标准 .NET DI、构造注入、作用域与资源所有权校验。 | 组合根显式装配，Services 按接口登记长期服务。Runtime 在发布内置接口前检查注册冲突。 | [已实现并验收](#2-服务装配)。独立作用域和自动释放由实际多会话需求驱动。 |
| 3. 事件 | 实例级 EventBus、多宿主隔离、并发注册与发布、派发快照。 | EventChannel 支持 Node 退树解绑、Once、优先级、重入和订阅者异常隔离。Debug 与 Release 均检查主线程。 | [已实现并验收](#3-事件)。后台投递和多会话隔离待实际需求。 |
| 4. 日志 | 标准 ILogger、可插拔输出、JSON 格式、过滤及采样。 | LogHub、ErrorHub 和 Debugger 联动，支持滚动文件及按模块开启的发布版信息日志。 | [已实现并验收](#4-日志)。外部采集需求可作为后续适配依据。 |
| 5. 错误处理 | 各模块定义错误边界，部分观察者故障隔离，生命周期汇总清理失败。 | ErrorHub 统一诊断，关闭时先停止接收，再分发已入队报告及释放 Reporter。 | [已实现并验收](#5-错误处理)。关闭期间的 Fatal 保留标准错误流输出。 |
| 6. 资源加载 | 同键共享加载、单个等待者取消、租约、延迟到最终归还后释放。 | ResourceKey、类型校验、线程化加载、请求合并、进度及 Godot 缓存。已提供独立取消等待，Scene 已接入。 | [已实现并验收](#6-资源加载)。显式租约适用于有独立卸载需求的资源。 |
| 7. 对象池 | 同时覆盖纯 C# 对象与 Godot 节点，按实例身份判定所有权。 | NodePool 管理 PackedScene 节点。激活成功后才登记租借，回调期间关闭会清理当前节点。 | [已实现并验收](#7-对象池)。纯 C# 池根据实际分配与耗时评估。 |
| 8. 调度与协程 | 协程作用域、子协程、条件与事件等待、完成结果和执行阶段。 | Scheduler 支持多时钟、Process/Physics、定时、Owner 退树取消及有界诊断，已补齐带超时的类型化事件等待。 | [已完成源码和测试复核](#8-调度与协程)。用真实流程评估批量等待与协程组合需求。 |
| 9. 暂停 | 分组暂停令牌，首次暂停和最终恢复可交给对应子系统，UI 可随可见性持有暂停。 | 已提取可选全局暂停组件；支持独立租约、Owner 退树清理和原状态恢复。 | [已完成源码和测试复核](#9-暂停)。按实际玩法、音频或动画需要评估独立分组。 |
| 10. 状态机 | 异步串行迁移、Guard、历史回退。 | 强类型局部同步状态、FIFO 重入、实际切换次数上限与明确故障终态，已补齐同步 Guard。 | [已完成源码和测试复核](#10-状态机)。异步导航和历史恢复留给具备实际流程需求的消费项目评估。 |
| 11. 顶层游戏流程 | Architecture 管应用生命周期，SceneRouter 可在结束旧场景前先检查和准备。 | Procedure 显式协调场景、UI、输入和流程资源清理，已限制单次连续切换次数。 | [已完成源码和测试复核](#11-顶层游戏流程)。按实际业务评估目标准备与恢复边界。 |
| 12. 场景 | Push/Pop/Replace、进入离开守卫、异步准备及目标进入失败后的恢复。 | 主场景异步加载与安全替换，已补齐挂载后取消和目标有效性检查。 | [已完成源码和测试复核](#12-场景)。需要多个同时保留的世界时再评估场景栈。 |
| 13. UI | 类型化路由参数和对话框结果、导航守卫、输入桥、默认焦点候选。 | 四层管理、UiConfig、UiScope、复用、异步取消、场景层清理和焦点恢复。已隔离复用 UI 的不同打开周期。 | [已完成源码和测试复核](#13-ui)。用第二个业务对话框评估统一结果契约。 |
| 14. 输入 | 原生 InputMap 快照、换键冲突策略、设备跟踪和 UI 动作桥。 | 语义 Action/Context、帧快照、离散 Router、作用域消费、重触发门禁、改键和提示，GUIDE 已补齐可选双槽位交换。 | [已完成源码和测试复核](#14-输入)。出现只使用原生 InputMap 的消费项目后再评估可选后端。 |
| 15. 存档 | 文档级迁移图、分块、内容会话校验、按键恢复历史备份。 | 多槽位容器、完整性校验、只读迁移预演与原字节恢复，已拒绝命中同一槽位文件的大小写别名。 | [已完成源码和测试复核](#15-存档)。有损迁移提示可用业务 Codec 与现有迁移服务试点。 |
| 16. 设置 | 类型化设置，应用与保存分离，支持批量操作和结果通知，示例在应用或保存失败时恢复窗口。 | 系统设置和业务模块分槽，排序、生命周期、失败隔离，Windows 已补窗口模式和尺寸限时试用。 | [已完成源码和自动回归](#16-设置)，Windows 真实窗口待验收。 |
| 17. 配置 | YAML + Schema、类型生成、跨表引用校验、编辑工具和开发期重载。 | Godot Resource、Inspector 编辑、强类型校验、唯一键索引，已补开发期手动重读与校验独立候选。 | [已完成源码和自动回归](#17-配置)。更大的热重载范围需用实际内容项目评估。 |
| 18. 本地化 | JSON 文本表、可插拔格式化器、紧凑数字和可关闭富文本动画。 | TranslationServer、Locale 校验、上下文、复数、变更通知和设置联动，已补按玩家语言格式化动态文本。 | [已完成源码和自动回归](#18-本地化)。按实际界面需求评估紧凑数字与富文本。 |
| 19. ECS | Arch 可选集成有启动失败终态、分阶段更新与按需统计。 | Friflo World 随场景创建，由单阶段驱动，更新故障后停止驱动并保留 World 供诊断。 | [已完成源码和自动回归](#19-ecs)。按实际项目评估多阶段和初始化编排。 |

## GoDo 有明确优势的 Godot 专用模块

| 模块 | GFramework 的相邻能力 | GoDo 的优势与证据 |
| --- | --- | --- |
| 20. Audio | Godot 总线映射和音量设置适配。 | 独立管理 BGM、SFX、3D SFX、播放句柄和声音池，支持非空间音效绑定节点。 [已完成源码和自动回归](#20-audio) |
| 21. Camera | 可将 Camera3D 作为通用场景行为的 Owner。 | 语义 Rig、主镜头激活和恢复，Phantom Camera 可选集成，支持同一 Rig 重新入树和注册。 [已完成源码和自动回归](#21-camera) |
| 22. DataTable | 类型化配置表、跨表校验、内容目录和补丁。 | 离线编译确定性数据、Client/Server 分离、导出门禁和 Manifest 逐表摘要。 [源码、回归和工作区门禁已验证](#22-datatable)。 |
| 23. 编辑器插件 | VS Code 配置工具支持 Schema 表单、批量编辑和保存时校验。 | Godot 内统一管理框架与资源。单表和全量导出在 Schema 变化后要求重新预览。 [已完成源码与自动验收](#23-编辑器插件) |
| 24. 运行时 Debugger | 事件总线可选记录按类型发布量及回调成功和失败总数。 | 游戏内统一观察运行链路和模块快照，Events 页可短时采集每种事件的投递结果。 [已完成源码与自动验收](#24-运行时-debugger) |

## GFramework 独有或覆盖更完整的能力

| 模块 | GFramework 的能力 | GoDo 的差距与研究条件 |
| --- | --- | --- |
| 25. CQRS | 类型化请求、通知、异步流、处理中间件和调用方作用域。 | 现有流程由类型化服务直接处理，事实通知由 EventChannel 广播。已确认暂缓引入 CQRS。 [对照和重评条件](#25-cqrs) |
| 26. Store 与绑定属性 | Reducer、只读状态、Selector、批量通知和可选历史。 | 局部可观察值已接入收集 HUD，晚订阅可立即取得当前状态。 [源码与验收](#26-store-与绑定属性) |
| 27. DLC 与资料型 Mod | 包版本、依赖解析、来源追踪、内容补丁、可信 PCK 挂载和存档关联。 | 已验证 PCK 数据读取与 DataTable 校验。已确认等待首个官方 DLC 后试点。 [对照与试点条件](#27-dlc-与资料型-mod) |
| 28. 代码 Mod / Harmony | 桌面托管 .NET 的可信 DLL 装载、生命周期和可选方法补丁。 | 已确认维持 Native AOT 和编译时显式扩展。 [对照与验证](#28-代码-mod--harmony) |
| 29. Roslyn 源码生成器 | 配置、节点引用、信号、导出集合、场景和 CQRS 注册生成，支持生成前诊断。 | 离线生成 DataTable 已加入同表 C# 属性名冲突校验。 [源码与验收](#29-roslyn-源码生成器) |
| 30. 通用并发、存储和函数式工具 | 按键异步锁、作用域存储、Option/Result 和宿主线程派发。 | GoDoRuntime 已提供可等待的主线程投递，关闭时取消尚未开始的任务。 [源码与验收](#30-通用并发存储和函数式工具) |

## 模块研究记录

### 1. Runtime 启停

本轮以 GFramework `cf439ac8` 和 GoDo `ea5ce20` 为改动前基准，研究组合根的启动、停止和失败回滚。服务装配另见第 2 项。以下先记录基准差距，再记录 GoDo 实际改动和验收结果。

#### 改动前已核实的事实

- **启动与就绪**。GFramework 的每个 `Architecture` 实例只接受一次初始化。同步入口拒绝异步参与者或异步宿主，异步入口支持取消。`WaitUntilReadyAsync` 持有共享结果，启动失败或取消时等清理结束才完成。GoDo 用唯一 Autoload 启动，`_EnterTree()` 记录主线程并初始化核心设施，`_Ready()` 同步注册长期服务。现有回归断言正常服务注册、主线程状态、帧优先级和 UI 根挂载。GoDo 的优势是把启动直接绑定到 Godot 节点生命周期，GFramework 则提供调用方可等待的就绪结果。 [GFramework 启动入口](../../../GFramework/GFramework.Core/Architectures/Architecture.cs#L82) · [取消和就绪测试](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L231) · [GoDo 启动](../../addons/godo_framework/Bootstrap/GoDoRuntime.cs#L73) · [GoDo 正常启动回归](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs#L53)
- **部分启动与回滚**。GFramework 在调用参与者的初始化前记录其清理责任，失败时逆序停止已尝试启动的参与者，再释放 provider 所拥有的资源。现有用例断言抛错的参与者也被停止、后续参与者未启动，并检查已激活但尚未开始业务生命周期的资源仍会释放。GoDo 的 `_Ready()` 捕获初始化失败，调用与 `_ExitTree()` 共用的清理流程，按显式表顺序检查有效引用并注销服务。现有用例注入缺失节点及 Save 重复注册，断言 Runtime 可清理并重新创建。`_EnterTree()` 的核心设施初始化位于 `_Ready()` 的异常处理之外，所查六项回归未在该阶段注入失败。 [GFramework 启动记录](../../../GFramework/GFramework.Core/Architectures/Architecture.cs#L209) · [部分启动失败测试](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L208) · [资源激活失败测试](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L296) · [GoDo 服务退出](../../addons/godo_framework/Bootstrap/GoDoRuntime.Modules.cs#L68) · [GoDo 启动故障回归](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs#L146)
- **停止顺序与失败可见性**。GFramework 的 `DestroyAsync` 取消并等待正在进行的启动，重复停止共享同一结果，清理失败在尝试其余步骤后汇总给调用方。已有断言覆盖启动时停止、并发共享、单次清理及异常汇总。GoDo 用同步退出和重入保护，按 `ShutdownOrder` 先关闭 Scheduler 再关闭 Procedure，逐步向 ErrorHub 上报失败并继续清理。回归断言 Procedure 取消回调执行前 Scheduler 的未决等待已取消且服务已注销，注入的 Procedure 异常只报告一次，重新启动后旧迁移服务仍失效。GoDo 已覆盖节点与全局状态收尾，GFramework 额外给调用方一个可等待的停止结果。 [GFramework 停止](../../../GFramework/GFramework.Core/Architectures/Architecture.cs#L277) · [停止和异常测试](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L247) · [GoDo 关闭与诊断](../../addons/godo_framework/Bootstrap/GoDoRuntime.cs#L188) · [GoDo 关闭故障回归](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs#L89)
- **Godot 宿主等待的边界**。GFramework 将节点挂载和分离切回 Godot 主线程。锚节点退树触发异步销毁并观察异常，退树回调本身同步返回。其 QuickStart 由宿主缓存退出任务，显式等待 `DestroyAsync` 后调用 `SceneTree.Quit`。GoDo 的 `_ExitTree()` 则直接执行同步框架清理。它能使已有 Procedure 生命周期失效，但没有等待跨模块异步收尾的 Runtime 契约。核心并发测试、Godot 模块安装测试和样例实现各自覆盖上述边界的一部分，尚无本轮实跑证据证明进程关闭期间的异步工作完成。 [GFramework 主线程挂载](../../../GFramework/GFramework.Godot/Architectures/AbstractArchitecture.cs#L64) · [锚点异常观察](../../../GFramework/GFramework.Godot/Architectures/AbstractArchitecture.cs#L202) · [Godot 模块安装测试](../../../GFramework/GFramework.Godot.Tests/Architectures/AbstractArchitectureModuleInstallationTests.cs#L16) · [QuickStart 退出入口](../../../GFramework/Samples/GodotIntegration/GettingStarted/QuickStartRoot.cs#L145) · [GoDo Procedure 关闭](../../addons/godo_framework/Runtime/Procedure/ProcedureService.cs#L85)

#### GoDo 改动与已验证结果

- 保留单一 Autoload 和同步装配。加入 `WaitUntilReadyAsync`，在长期服务完成注册且 UI 根挂载后发布共享结果，单个等待者可取消。加入 `StopAsync`，从宿主退出入口主动停止框架，重复请求共享结果，清理按现有顺序执行并汇总失败。启动的核心设施、服务装配及 UI 根挂载错误共用回滚，失败的 Autoload 交由宿主退出时释放。 [GoDoRuntime 使用说明](../../addons/godo_framework/Bootstrap/USAGE.md)
- Godot 4.7.2 定向回归通过 Runtime 10/10、ResourceHub 9/9、SceneService 8/8、UiService 22/22。Runtime 用例包含早期初始化异常、停止与退树交错、等待者单独取消、重复停止和关闭失败隔离。Windows 托管 ExportRelease 在隔离项目的实际窗口收到 `WM_CLOSE` 后，通过共享关闭任务清理框架和 UI 根，再正常退出。 [Runtime 回归](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs#L22)
- 首帧测量使用同一台 Windows 机器、同一最小消费场景和 Godot GL Compatibility 渲染配置。每个版本预热一次后交替测量 10 次新进程。进程启动到首个游戏画面绘制完成的中位数为 594.0 → 585.5 ms，Runtime 从节点构造到 UI 根挂载的中位数为 67.87 → 68.09 ms，同区间主线程托管分配为 571,448 → 572,160 B。两边都在同一处理帧完成挂载和首个画面绘制，未增加等待帧。首帧用 `RenderingServer.FramePostDraw` 标记，耗时波动区间重叠，本轮没有证据支持首帧提速。

#### 待验证的取舍

GFramework 的可取消异步启动参与者仍是能力差距。GoDo 第一版保持内置服务同步装配。实际框架服务出现异步就绪依赖时，再验证参与者取消、部分启动回滚及等待预算。退出前保存、等待业务操作和是否继续退出仍由宿主决定。性能证据仅覆盖上述 Windows 托管导出与最小场景。

### 2. 服务装配

#### 已核实的优劣与差距

- GFramework 在最终服务描述上验证生命周期组件绑定，并启用 `ValidateOnBuild` 与 `ValidateScopes`。构造注入和独立 DI 作用域适合同时存在多个会话或替换后端的项目。已有断言覆盖作用域隔离、单例误持有作用域依赖、组件绑定被替换时零激活。容器负责释放它创建的实例，外部传入实例的最终释放仍归调用方。该方案需要游戏开发者掌握注册、作用域和所有权规则。 [配置与校验](../../../GFramework/GFramework.Core/Architectures/Architecture.cs#L185) · [绑定校验回归](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L124) · [作用域回归](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L180) · [所有权回归](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L81)
- GoDo 的组合根显式构造和传递长期依赖，例如 Settings 接收 Audio、Save、Localization。`Services` 只保存由组合根或业务显式注册的引用，按实例身份注销。对于单 Godot 宿主，这种接线容易追踪，节点和服务的释放责任可从组合根查到。跨会话隔离、自动构造与自动释放仍由宿主自行处理。改进前，若较晚注册的内置接口重复，前面的长期服务可能已经发布，需靠 Runtime 回滚。 [模块清单](../../addons/godo_framework/Bootstrap/GoDoRuntime.Modules.cs#L11) · [Services 契约](../../addons/godo_framework/Core/Services/USAGE.md)

#### GoDo 改动与已验证结果

- 内置接口声明、注册和预检共用同一模块清单。Runtime 在执行长期服务注册前检查清单重复及既有注册冲突，诊断给出具体接口。`Services.Register` 继续防止实际注册时的重复。Save 及迁移接口均纳入检查，关闭仍先停迁移服务，再注销 Save。 [预检实现](../../addons/godo_framework/Bootstrap/GoDoRuntime.Modules.cs#L65)
- Runtime 11/11、Services 6/6、Save 19/19、Settings 13/13。分别预置普通存档和迁移接口，断言冲突时尚未发布 Scheduler 和 UI 等内置服务、原实例未被覆盖、清理后能完整重启。独立用例在服务注册完成后注入 UI 根挂载失败，仍能清理并重启。Windows 托管导出的真实窗口关闭通过。`win-x64` Native AOT 发布生成程序集，GodotSharp 仍有 `IL2104` 和 `IL3053`，本轮托管窗口测试不覆盖 AOT 导出运行。 [冲突和回滚回归](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs#L179)
- Windows 托管导出沿用第 1 项的最小项目与测量口径，基准已包含第 1 项 Runtime 改动。预热后交替测量各 10 次。首帧中位数为 594.0 → 593.5 ms，Runtime 构造到 UI 根挂载中位数为 69.39 → 69.26 ms，主线程分配中位数增加 2,168 B。两个版本均在同一个处理帧挂载 UI 并绘制首个画面，耗时差异落在样本波动内。

#### 待验证的取舍

通用依赖图校验、按键解析、独立 DI 作用域和容器自动释放留待真实消费项目验证。优先选择单进程中的两个独立会话或两个同类后端，检查显式所有权是否已足够，再据此评估框架扩展范围。当前预检覆盖框架长期接口冲突，业务服务仍按原注册契约接入。

### 3. 事件

#### 已核实的优劣与差距

- GFramework 每个 EventBus 拥有独立订阅表，支持普通广播、最高优先级派发和被处理后中止。注册并发安全，发布时在锁内取得稳定排序快照，回调在发布线程和锁外执行。同一回调可能被并发发布同时调用，更新 Godot UI 仍需回到主线程。已有数个并发发布和注册断言、快照修改断言以及异常终止派发断言。每次有监听的发布会构造快照和事件上下文。 [EventBus](../../../GFramework/GFramework.Core/Events/EventBus.cs#L11) · [并发回归](../../../GFramework/GFramework.Core.Tests/Events/EventBusPriorityTests.cs#L345) · [快照与异常测试](../../../GFramework/GFramework.Core.Tests/Events/EventOwnershipTests.cs#L62)
- GoDo 用一张进程内订阅表。HUD 等业务节点享有退树解绑，`Once` 在执行前标记移除，派发期间移除立即跳过后续对应回调，单个监听异常会报告并继续。GoDo 普通派发直接遍历已排序列表。此前 Debug 可通过日志间接拦截后台 `Emit`，注册仍可误用。Release 移除 Debug 日志后，实测后台 `Emit` 直接执行监听。 [事件契约](../../addons/godo_framework/Core/EventChannel/USAGE.md#api-与派发语义) · [派发实现](../../addons/godo_framework/Core/EventChannel/EventChannel.Registry.cs#L341)

#### GoDo 改动与已验证结果

- 发布、注册、解绑和诊断统一校验 Runtime 记录的 Godot 主线程。后台 `EventScope.Dispose()` 在标记已释放前失败，之后仍可在主线程释放。Godot 自身的 `TreeExiting` 清理路径继续工作，即使 Runtime 已停。 [线程与生命周期回归](../../Verification/Automated/EventChannelRegression.cs#L109)
- 改动前 Debug 回归证实 `On` 接受后台调用，独立 Release 探针证实后台 `Emit` 执行一次监听。改动后 Debug 事件 16/16、Windows 托管 Release 事件 14/14，另通过 CoreProbe、Runtime 11/11、UI 22/22、Procedure 25/25。GFramework 结论基于本地源码与现有测试断言。
- Windows .NET 10 Release 微基准使用 0、1、64 个预注册轻量监听。每个配置交替跑各 5 个进程，每进程预热后测 8 组，每组十万次 `Emit`。各配置的中位数分别为 1.49 → 6.61、38.73 → 42.28、108.46 → 112.75 ns/次。前后所有样本的派发区间均为 0 B 托管分配。该证据覆盖 GoDo 的稳定订阅、无回调故障路径。

#### 待验证的取舍

GFramework 的实例总线适合单进程并行会话。GoDo 在出现这类宿主前保留现有进程级总线。网络或后台读档若多次重复切回主线程，可先用一个实际生产者验证有界投递、关闭时丢弃或完成在途通知以及排队延迟，再评估框架 API。

### 4. 日志

#### 已核实的优劣与差距

- GFramework 使用标准 `ILogger<T>`。宿主可设置级别、选择输出和采样，按字段输出 JSON。实际游戏可用 Release 的 Information 追溯关键流程，也可用提供程序接入已有采集工具。源码使用有界队列，`Append` 入队失败时丢弃记录，当前入口不返回丢弃计数。现有断言覆盖标准 Provider、JSON 字段和异步刷新。 [日志配置](../../../GFramework/GFramework.Godot/Logging/GodotLoggerOptions.cs#L31) · [异步输出](../../../GFramework/GFramework.Core/Logging/Appenders/AsyncLogAppender.cs#L112) · [异步输出测试](../../../GFramework/GFramework.Core.Tests/Logging/AsyncLogAppenderTests.cs#L69)
- GoDo 内置 Godot 控制台、Debugger 聚合历史和本地滚动文件，ErrorHub 提供结构化错误及异常根因。文件队列有上限和丢弃统计，游戏项目接入简单。改动前 Release 裁剪 Debug 和 Info，遇到读档卡住或阶段缺失时，玩家日志缺少正常流程的起止证据。 [GoDo 日志契约](../../addons/godo_framework/Core/LogHub/USAGE.md)

#### GoDo 改动与已验证结果

- 新增 `LogHub.ReleaseInfo` 和 `LogChannel.ReleaseInfo`，由游戏在主线程按模块启用。两种构建都通过现有本地文件队列写入，模块状态随 Runtime 停止清除。普通 Info 仍在 Release 裁剪。启用时需要格式化消息并尝试非阻塞入队，与错误报告共享队列容量，适合低频里程碑。 [实现](../../addons/godo_framework/Core/LogHub/LogHub.cs#L75)
- Debug 14/14，Windows 托管 ExportRelease 12/12。回归读取真实测试档并验证成功起止，随后用失败 Codec 验证读档起点和原始异常链同文件可查。另验证默认关闭、精确模块名、关闭／重启后的过滤，以及容量为 2 且消费者停用时第三条有效记录立即丢弃并计数。Runtime 11/11、Save 19/19 和 CoreProbe 通过。 [日志回归](../../Verification/Automated/LogHubRegression.cs#L294)

#### 待验证的取舍

明确外部采集需求后，再验证结构化输出或适配器的数据边界和运行成本。本轮证据覆盖 Windows 托管导出、确定性的满队列行为和本地写盘，其他平台的文件权限及退出刷新需要相应平台验收。

### 5. 错误处理

#### 已核实的优劣与差距

- GFramework 将清理和恢复失败交还调用方。Architecture 尝试剩余清理并汇总异常，SceneRouter 用例覆盖退出失败后仍尝试清理及恢复。已提交状态的部分观察者通过独立边界隔离。这使调用方有机会选择恢复或退出。 [生命周期异常测试](../../../GFramework/GFramework.Core.Tests/Architectures/ArchitectureCompositionTests.cs#L260) · [场景清理测试](../../../GFramework/GFramework.Game.Tests/Scene/SceneRouterReliabilityTests.cs#L155)
- GoDo 用 ErrorHub 处理跨模块结构化报告、主线程分发、Reporter 和队列诊断，主动关闭的调用方也可通过 Runtime 观察汇总的框架清理异常。改动前 ErrorHub 持续排空后台队列，同时允许新的报告进入队列。复现用例关闭前只接受了两条报告，后台在关闭期间继续提交后，旧版共分发了 1,026 条，说明初始队列容量无法限定退出时需要处理的总量。 [ErrorHub 契约](../../addons/godo_framework/Core/ErrorHub/USAGE.md) · [关闭复现与回归](../../Verification/Automated/ErrorHubRegression.cs#L247)

#### GoDo 改动与已验证结果

- 关闭和后台入队共用同一个锁。关闭先停止接收，再按原顺序分发已入队报告和释放 Reporter。迟到的 Fatal 写入标准错误流，其他迟到报告被丢弃。Runtime 重新启动时恢复接收。回调和写入均在锁外执行。 [关闭实现](../../addons/godo_framework/Core/ErrorHub/ErrorHubPipeline.cs#L202)
- Debug ErrorHub 10/10，Windows 托管 ExportRelease 9/9。关闭时后台再提交 1,024 条 Warning 和一条 Fatal，用例确认只分发原有两条，Fatal 保留降级输出，重复关闭只释放一次 Reporter，重启后只处理新报告。另通过 Runtime 11/11、LogHub 14/14、EventChannel 16/16 和 CoreProbe。

#### 待验证的取舍

关闭时要处理的报告数量受已入队记录限制。退出总耗时仍取决于报告回调和 Reporter 自己的释放行为。本轮证据覆盖 Windows 托管环境与可控后台并发场景。

### 6. 资源加载

#### 已核实的优劣与差距

- GFramework 的 `AcquireAsync` 为每个调用方单独等待共享操作。租约记录资源所有权，可以在卸载或关闭时延迟到最后一个持有者归还再释放。适合有显式回收责任的加载器，调用方需要配合释放租约。现有用例验证合并、独立取消、全部等待取消后释放和关闭后延迟释放。 [共享等待源码](../../../GFramework/GFramework.Core/Resource/ResourceManager.cs#L64) · [取消测试](../../../GFramework/GFramework.Core.Tests/Resource/ResourceManagerTests.cs#L125) · [延迟释放测试](../../../GFramework/GFramework.Core.Tests/Resource/ResourceOwnershipTests.cs#L79)
- GoDo 复用 Godot 自己的加载和缓存，通过 ResourceKey、类型检查、合并和进度让调用方统一访问资源。开发者可用共享任务实现单次取消，但模块此前自行接线。玩家取消进场或离开加载界面时，应结束当前请求的等待，同时保留其他仍需要同一资源的请求。 [共享加载入口](../../addons/godo_framework/Runtime/Resources/ResourceHub.cs#L119)

#### GoDo 改动与已验证结果

- `ResourceLoadOperation<T>.WaitAsync` 提供调用级取消。无令牌时直接返回原共享任务，令牌取消时只结束该次等待，底层继续加载。Scene 使用这个入口处理调用方取消和退树，仍区分调用方取消与生命周期失败。Godot 缓存继续承载加载后的资源。 [等待契约](../../addons/godo_framework/Runtime/Resources/ResourceLoadOperation.cs#L38) · [Scene 接线](../../addons/godo_framework/Runtime/Scene/SceneService.cs#L111)
- Debug ResourceHub 11/11、Scene 8/8、Runtime 11/11、UI 22/22。Windows 托管导出 ResourceHub 9/9。回归验证一个等待者取消后另一个成功，全部等待者取消后共享失败可清理并重试，场景取消保留原始令牌与当前场景。无令牌路径验证返回同一任务。 [资源回归](../../Verification/Automated/ResourceHubRegression.cs#L182) · [场景回归](../../Verification/Automated/SceneServiceRegression.cs#L171)

#### 待验证的取舍

显式租约和主动卸载留给有独立资源所有权的加载器。现有证据覆盖 Godot 共享加载和取消路径。大批资源并发加载时的帧耗时，需要按实际游戏的资源规模测量。

### 7. 对象池

#### 已核实的优劣与差距

- GFramework 提供纯 C# 对象池与 Godot 节点池，并按实例身份跟踪所有权。纯 C# 对象池只在 `OnAcquire` 成功后登记借出，回调中的提前归还有专项用例。归还回调抛错后对象仍由调用方持有，可修正后再归还。 [GFramework 对象池](../../../GFramework/GFramework.Core/Pool/AbstractObjectPoolSystem.cs#L42) · [所有权回归](../../../GFramework/GFramework.Core.Tests/Pool/PoolOwnershipTests.cs#L144)
- GoDo 的 NodePool 管理节点挂载、树外缓存、空闲容量和 Debug 租借诊断，现有 Audio 服务使用它复用 2D 和 3D 音效节点。归还回调失败时释放节点，避免缓存状态不确定的实例。旧版在 `OnAcquire` 返回前接受对当前节点的归还，回归已复现。 [GoDo NodePool](../../addons/godo_framework/Runtime/Pool/USAGE.md) · [音效池](../../addons/godo_framework/Runtime/Audio/SfxPoolController.cs#L58)

#### GoDo 改动与已验证结果

- 激活成功并检查节点有效性后才登记活动租借。回调里的提前归还返回 false。若回调关闭对象池，当前节点完成清理后释放，已关闭的池不会重新缓存节点。 [实现](../../addons/godo_framework/Runtime/Pool/NodePool.cs#L129)
- Debug NodePool 16/16、Windows 托管导出 NodePool 14/14、Audio 19/19。新用例确认外层 Acquire 持有的节点仍在父节点下，下一次 Acquire 使用不同实例，回调关闭后没有残留租借或缓存。 [回归](../../Verification/Automated/NodePoolRegression.cs#L208)
- Windows Headless Debug 的现有 AudioSfxBenchmark 通过。稳定缓存批次在 1、8、32 路的提交 P95 分别为 0.055、0.100、0.138 ms。数据覆盖修改后的音频提交路径，包含对象池之外的音频开销。

#### 待验证的取舍

纯 C# 对象池、按键池和租借代际保护需结合实际消费场景评估。现有音频基准未做两版对照，不能据此判断本次修复的独立性能影响。

### 8. 调度与协程

#### 已核实的优劣与差距

- GFramework 的迭代器协程可组合父子协程、作用域和失败策略，事件等待能随协程统一推进与释放。`WaitForEventWithTimeout` 在 `Update` 中推进超时并检查事件结果，现有测试覆盖事件、超时、载荷和事件完成后继续更新的行为。本轮复核了这些测试断言。 [GFramework 调度器](../../../GFramework/GFramework.Core/Coroutine/CoroutineScheduler.cs#L138) · [事件等待实现](../../../GFramework/GFramework.Core/Coroutine/Instructions/WaitForEventWithTimeout.cs#L15) · [事件等待用例](../../../GFramework/GFramework.Core.Tests/Coroutine/WaitForEventWithTimeoutTests.cs#L53)
- GoDo 已有 C# `async/await`、三种时钟、Process/Physics、Owner 退树及后台 Token 取消。玩法冷却可以服从暂停和慢动作，暂停菜单、连接超时可以使用 RealTime。优先队列适合大量尚未到期的任务。改进前，流程等待 EventChannel 事件仍需自己组合监听、超时、取消和解绑，各调用方要自行处理竞争。 [GoDo Scheduler](../../addons/godo_framework/Runtime/Scheduler/USAGE.md)

#### GoDo 改动与已验证结果

- 新增 `WaitForEventAsync<TEvent>` 扩展方法，复用 Scheduler 的一次性 `DelayAsync` 与 EventChannel 的类型化派发。事件到达返回载荷，超时抛 `TimeoutException`，调用方取消、Owner 退树或框架关闭按取消处理。先到的结果生效，结算解除监听。提前收到事件时，已有的主线程取消队列负责在下次 Scheduler 更新清理超时任务。每次等待有注册与 Task 分配，持续等待期间没有新增轮询。 [实现](../../addons/godo_framework/Runtime/Scheduler/SchedulerExtensions.cs)
- Debug 和 Windows 托管 Release 导出的 Scheduler Runtime 均为 10/10。回归覆盖事件和超时在同一帧的两种顺序、非法输入、预取消、后台取消、Owner 与 Runtime 关闭。Debug 另检查结算后无残留监听和超时任务。Scheduler Core 26/26、EventChannel 16/16、Procedure 25/25、Runtime 11/11。 [回归](../../Verification/Automated/SchedulerRuntimeRegression.cs)
- Windows Debug 的现有基准中，1,000 个等待任务的 10,000 次空闲推进为 0 B。1,000 个普通任务同轮派发时，改动版和省略新扩展方法的基线均分配 1,864 B，均触发既有零分配断言。基准直接调用核心调度，未使用新等待方法。 [调度基准](../../Verification/Performance/SchedulerBenchmark.cs)

#### 待验证的取舍

实际连接或流程切换可先使用单次等待和明确的时钟。若遇到大量同时等待、多个请求共用事件类型、父流程需要统一取消多个子流程，再测项目规模下的分配和生命周期成本，评估加入业务关联、组合等待或作用域的价值。现有结果覆盖 Windows 托管运行，跨平台表现及双方吞吐量差异待测。

### 9. 暂停

#### 已核实的优劣与差距

- GFramework 的 `PauseStackManager` 支持分组令牌、首尾状态通知、原因查询和 `using` 生命周期。UI 可为每个可见页面或窗口分别持有令牌。现有用例断言分组独立、乱序释放和多个模态各自持有暂停。本轮核对源码与断言。Godot 适配器只处理 `Global`，直接赋值 `SceneTree.Paused`。其他组是否停止相应子系统取决于项目接入。 [暂停栈](../../../GFramework/GFramework.Core/Pause/PauseStackManager.cs#L70) · [分组和乱序测试](../../../GFramework/GFramework.Core.Tests/Pause/PauseStackManagerTests.cs#L118) · [UI 令牌测试](../../../GFramework/GFramework.Game.Tests/UI/UiServiceTests.cs#L436) · [Godot 适配器](../../../GFramework/GFramework.Godot/Pause/GodotPauseHandler.cs#L30)
- 改动前 GoDo 的 Demo3D 已实现暂停菜单、结算和调试面板各自持有暂停，并在最后一次释放时还原最初的场景树状态。基线 Demo3D 回归通过。与 GFramework 相比，GoDo 有保留已有暂停的行为，其他消费项目则缺少可直接使用的框架入口。 [Demo3D 暂停所有权回归](../../Verification/Automated/Demo3DFlowRegression.cs#L302)

#### GoDo 改动与已验证结果

- `ScenePauseController.Install` 由业务启动显式安装到场景树根下，`Acquire` 返回独立令牌。Owner 退树或控制器退出会清理对应请求，第一次持有前已暂停时能保留该状态。Demo3D 的菜单、结算和调试面板复用这个组件。活动令牌只在 Godot 主线程释放。每次获取分配一个令牌，组件没有逐帧更新。 [框架实现](../../addons/godo_framework/Runtime/Pause/ScenePauseController.cs) · [Demo3D 接入](../../Demo3D/Boot/Demo3DFlowCoordinator.cs)
- Debug 与 Windows 托管导出的 Scheduler Runtime 均为 11/11，覆盖 Owner 退树、控制器退出、旧令牌隔离、重复安装、离线程释放及暂停前后的三种时钟。Demo3D 1/1、Input Runtime 6/6、Runtime 生命周期 11/11。Demo3D 验证不同顺序释放、已有暂停的还原、菜单交互及进入结算后的流程。 [组件与时钟回归](../../Verification/Automated/SchedulerRuntimeRegression.cs#L125) · [业务回归](../../Verification/Automated/Demo3DFlowRegression.cs#L302)

#### 待验证的取舍

全局暂停适合需要冻结整棵场景树的单机业务，暂停期间的菜单仍需设置节点处理模式。若项目需要把战斗、动画、音频和 UI 分开控制，再用实际消费者验证分组的粒度与所需处理器。当前未量化引擎的全局暂停传播成本，手动菜单操作及 Windows 以外的平台表现待验收。

### 10. 状态机

#### 已核实的优劣与差距

- GFramework 的状态机支持同步或异步 Enter/Exit 与准入条件，并用 `SemaphoreSlim` 让迁移串行执行。支持等待取消、有界的成功历史和 `GoBackAsync`。已有测试断言等待者独立取消、拒绝回退保留历史、停止等待正在进行的迁移。本轮核对了这些断言。该设计适合需要等待 I/O 或多步骤返回的流程。 [异步切换](../../../GFramework/GFramework.Core/State/StateMachine.cs#L139) · [所有权回归](../../../GFramework/GFramework.Core.Tests/State/StateMachineOwnershipTests.cs#L17)
- GoDo 提供强类型上下文、同步 Enter/Exit、可选 Tick、回调中登记 FIFO 后续请求及单次调用的实际迁移次数上限。适合逐帧驱动角色动作、敌人或技能。改动前，禁止硬直转冲刺之类的规则需要每个调用方自行判断。异步场景、UI 和资源交接已有 Procedure。 [GoDo StateMachine](../../addons/godo_framework/Runtime/StateMachine/USAGE.md) · [GoDo Procedure](../../addons/godo_framework/Runtime/Procedure/USAGE.md)

#### GoDo 改动与已验证结果

- 派生类可重写 `CanTransition`，在旧状态退出前统一判断。同步拒绝返回 `Rejected`，排队请求按轮到执行时的当前状态判断，拒绝不消耗迁移额度。Guard 抛错时传播原异常并清除待处理请求，保留已经完成的切换。 [实现](../../addons/godo_framework/Core/StateMachine/StateMachine.cs#L62) · [Guard 回归](../../Verification/Automated/StateMachineRegressionCases.cs#L139)
- Debug 与 Windows 托管导出的状态机回归均为 15/15，包含首次或相同实例请求跳过判断、允许和拒绝、FIFO、重入保护、异常与重试。Windows Debug 和托管 Release 的现有基准均通过。1,000 和 10,000 台机器的稳态 Tick、普通 Change 与队列复用后的嵌套 Change 均为 0 B，构造分配样本仍为 56 B/台。Windows Debug 普通切换的单次样本由约 21 ns 增至约 24 ns，包含默认准入的调用与重入保护。 [现有基准](../../Verification/Performance/StateMachineBenchmark.cs)

#### 待验证的取舍

Guard 可在实际技能或动作状态机中统一处理准入规则。基准覆盖基础切换和默认 Guard，业务重写的成本要按实际规则和实体数测量。若异步或历史需求来自场景、UI 和资源流程，先复核 Procedure 和 UI 的现有生命周期能力，再决定在哪一层补齐。双方吞吐量与其他平台表现待测。

### 11. 顶层游戏流程

#### 已核实的优劣与差距

- GFramework 的 Architecture 管理应用生命周期，场景级导航由 `SceneRouter` 串行执行。`ReplaceAsync` 先执行 Guard 和目标准备，准备失败时保留旧场景。场景生命周期回调中重入导航会被拒绝。现有测试覆盖守卫拒绝、加载准备失败、取消和停止等待。 [替换与准备](../../../GFramework/GFramework.Game/Scene/SceneRouterBase.cs#L213) · [导航串行与重入](../../../GFramework/GFramework.Game/Scene/SceneOperationQueue.cs) · [场景恢复测试](../../../GFramework/GFramework.Game.Tests/Scene/SceneRouterReliabilityTests.cs#L51)
- GoDo 的 `Procedure` 显式协调场景、UI、输入，通过 Context 管理激活期间的资源和失败诊断。目标进入失败时旧流程已经退出，即便 SceneService 还能保留旧场景，旧流程的激活资源也可能已经清理。连续切换改动前，隔离探针让两个流程在 `EnterAsync` 中轮流请求切换，单次 `ChangeAsync` 返回前实际完成 256 次进入。探针在第 256 次停止请求，生产代码当时没有这个上限。 [GoDo 切换](../../addons/godo_framework/Runtime/Procedure/ProcedureService.cs) · [Demo3D 游戏流程](../../Demo3D/Gameplay/GameplayProcedure.cs#L24)

#### GoDo 改动与已验证结果

- 一次连续切换最多完成 64 次进入，初始请求计入。超限在下一次退出前抛出 `ProcedureChangeException`，阶段为 `Requesting`。保留最后成功的流程与 Context，清除未执行请求并复位。直接调用从 Task 获得异常，Context 请求仍由既有失败通知和 ErrorHub 报告。新增的计数只发生在实际流程切换中。 [实现](../../addons/godo_framework/Runtime/Procedure/ProcedureService.cs)
- Procedure Debug 和 Windows 托管导出均通过 28/28。新增用例覆盖恰好 64 次进入、拒绝第 65 次、直接和 Context 两条路径的失败报告、旧激活保留与显式恢复，以及恢复时不重放丢弃的请求。Debug 还通过 Demo3D 1/1、Runtime 生命周期 11/11、Scheduler Runtime 11/11。 [流程回归](../../Verification/Automated/ProcedureRegression.cs)

#### 待验证的取舍

若实际游戏要求缺包、无权限或目标准备失败时保住当前可交互流程，再按请求来源和资源所有权设计可选预检。连续切换限制的是一轮内的迁移次数，单个 Enter/Exit 的耗时与超时仍由业务或后续独立方案处理。

### 12. 场景

#### 已核实的优劣与差距

- GFramework 的场景路由支持 `Push`、`Pop`、`Replace`、进入和离开守卫以及目标异步准备。`Push` 进入失败会清理目标并尝试恢复暂停的旧场景。`Replace` 的准备失败可保留旧场景，准备成功后会清理旧栈再进入新场景。现有测试分别断言两条失败路径。Godot 适配器有独立的场景拥有者、加载、暂停和恢复回调，适合需要保留多个场景实例的导航。 [路由实现](../../../GFramework/GFramework.Game/Scene/SceneRouterBase.cs#L213) · [恢复回归](../../../GFramework/GFramework.Game.Tests/Scene/SceneRouterReliabilityTests.cs#L74) · [Godot 生命周期适配](../../../GFramework/GFramework.Godot/Scene/SceneBehaviorBase.cs#L100)
- GoDo 的单场景替换直接使用 `SceneTree.CurrentScene`，复用 ResourceHub 的异步加载和进度报告。旧场景在提交成功后释放。已有回归验证加载失败保留旧场景及 SceneService 在目标挂载期间退树的路径。改动前的隔离探针表明，目标在 `_Ready()` 中取消调用方令牌或排队释放自身时仍会提交、释放旧场景并发出成功事件。第二种情况下，释放完成后已无有效的 `CurrentScene`。 [GoDo 场景服务](../../addons/godo_framework/Runtime/Scene/SceneService.cs) · [既有挂载退树用例](../../Verification/Automated/SceneServiceRegression.cs#L258)

#### GoDo 改动与已验证结果

- 在目标挂载回调返回后、写入 `CurrentScene` 前，复查调用方取消、SceneService 生命周期及目标节点状态。调用方取消仍传播带原令牌的 `OperationCanceledException`，无效、排队释放或脱离根节点的目标以 `Committing` 阶段失败。两种失败都清理候选节点并保留旧场景，成功广播只在提交完成后发出。 [实现](../../addons/godo_framework/Runtime/Scene/SceneService.cs#L282)
- SceneService 在 Debug 和 Windows 托管导出均通过 10/10。新用例验证两个挂载故障、帧末目标释放、旧场景仍有效、零成功广播，以及下一次切换成功。Debug 另通过 ResourceHub 11/11、UiService 22/22 和 Demo3D 1/1。 [新增回归](../../Verification/Automated/SceneServiceRegression.cs#L305)

#### 待验证的取舍

现有提交边界以框架拥有的候选节点、当前主场景和成功事件为对象。业务在挂载回调中的外部操作应按自身生命周期管理。多场景栈的内存、暂停和恢复策略应由保留多个世界的实际用例验证。目标平台的首次场景加载与挂载耗时需要单独测量。

### 13. UI

#### 已核实的优劣与差距

- GFramework 的 UI 路由支持类型化参数、守卫、输入桥和对话框结果。`UiInstanceHandle` 将请求与一次打开关联，关闭和完成均按该身份定位。现有用例断言等待结果期间队列可以打开另一个窗口、确认结果在清理完成后交付、取消时关闭窗口。此模型适合需要通用对话框参数和关闭结果的项目。 [打开与完成](../../../GFramework/GFramework.Game/UI/UiService.cs#L75) · [每次打开的实例身份](../../../GFramework/GFramework.Game/UI/UiService.Operations.cs#L68) · [对话框回归](../../../GFramework/GFramework.Game.Tests/UI/UiServiceTests.cs#L260)
- GoDo 提供 Scene、View、Modal、Overlay 四层、UiConfig、异步打开取消、复用和焦点恢复。Demo3D 的返回菜单确认已通过业务类型表达确认或取消，由 GameplayProcedure 等待和关闭。改动前 `UiScope` 按节点引用关闭。隔离探针确认，同一个节点从缓存重新打开后，释放第一次打开的旧 Scope 会关闭新界面并将其放回缓存。 [GoDo 使用指南](../../addons/godo_framework/Runtime/UI/USAGE.md) · [Demo3D 确认逻辑](../../Demo3D/Gameplay/GameplayProcedure.cs#L133)

#### GoDo 改动与已验证结果

- GoDo 的 `UiService` 在既有配置界面登记中记录单次打开的身份，`OpenScoped` 在登记时捕获该身份。Scope 释放只关闭仍匹配本次打开的 `Control`。旧 Scope 结束自身所有权后，新界面继续保持打开，焦点和缓存仍由原有关闭流程管理。新增检查仅在打开或释放时执行。 [打开登记](../../addons/godo_framework/Runtime/UI/UiService.Open.cs#L122) · [作用域释放](../../addons/godo_framework/Runtime/UI/UiScope.cs)
- Debug 与 Windows 托管导出的 UI 回归均通过 23/23。新用例验证同一个节点关闭并重新打开后，旧 Scope 重复释放不会关闭新界面或提前归还缓存。新 Scope 正常只归还一次。现有缓存、焦点、异步打开和取消回归通过，Debug 同时通过 Demo3D 1/1、SceneService 10/10。 [回归](../../Verification/Automated/UiServiceRegression.cs#L839)

#### 待验证的取舍

用第二种业务对话框验证统一的结果表达，尤其区分玩家拒绝、外部关闭和流程取消，并观察等待方继续时是否已完成关闭。真实设备的焦点操作、大型 UI 内存预算与对话框动态复用尚待实际项目验证。

### 14. 输入

#### 已核实的优劣与差距

- GFramework 能直接读取和应用 Godot InputMap 快照，支持主绑定冲突交换、默认恢复和设备跟踪。已有用例断言冲突交换后的两个原生绑定和快照导入后的状态。InputMap 适配会在修改前读取动作快照，并将结果应用回后端。 [原生适配](../../../GFramework/GFramework.Godot/Input/GodotInputBindingStore.cs#L45) · [主绑定交换](../../../GFramework/GFramework.Game/Input/InputBindingStore.cs#L66) · [交换用例](../../../GFramework/GFramework.Godot.Tests/Input/GodotInputBindingStoreTests.cs#L146)
- GoDo 为游戏提供语义 Action、Context 所有权、每帧快照和离散 Router。GUIDE 后端提供输入捕获、冲突查询、设备提示与 SaveService 持久化。其旧改键入口只修改指定槽位，Demo3D 遇到冲突时拒绝应用，玩家无法在一次确认中交换两个现有绑定。 [GoDo Input](../../addons/godo_framework/Runtime/Input/USAGE.md) · [Demo3D 改键流程](../../Demo3D/Gameplay/GameplayHud.cs#L118)

#### GoDo 改动与已验证结果

- `IInputRebindingSwap` 可单独探测。`PrepareSwap` 展示两个当前绑定，`TryApplySwap` 在确认后重新验证预览、双向冲突和设备、值类型兼容条件。GUIDE 在独立字典中暂存两项并一次应用，有效 Context 只重建一次，变化事件只发一次。拒绝保留现有绑定，出现应用错误时沿用旧配置恢复路径。显式保存继续使用原格式。 [交换契约](../../addons/godo_framework/Core/Input/IInputRebindingSwap.cs) · [GUIDE 实现](../../addons/godo_framework/Integrations/GuideInput/Runtime/GuideInputRebinding.cs#L263)
- 独立存档目录下的 Debug 和 Windows 托管导出 GUIDE 回归均为 12/12。覆盖同键、跨设备、多个冲突、反向冲突和旧预览拒绝，通知内可同时查询两个新绑定，两个动作都能实际触发，保存和重载恢复两个键位，并复核旧配置快照。现有 3 个 Action 连续 1,000 次采样在两种构建中均测得 0 B；换键本身是低频操作。 [GUIDE 回归](../../Verification/Automated/GuideInputBackendRegression.cs#L328)

#### 待验证的取舍

框架提供预览与确认接口，玩家看到的冲突文案和确认交互由消费项目决定。交换是否适用于实际手柄与不同平台需要手动测量；面向纯 InputMap 的后端仍需实际使用项目和稳定的 Context 语义作为设计输入。

### 15. 存档

下表依据 2026-12-07 的本地源码对照，GFramework HEAD `cf439ac8`，GoDo HEAD `ea5ce20`。本轮复核了相关源码和已有断言。隔离运行的 GoDo 回归见下节。

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 具体差距 |
| --- | --- | --- | --- |
| 业务格式演进 | 在当前 DTO 构造前迁移原始 JSON 块。迁移图支持显式降级，出现多条等长最短路径时要求调用方指定。已有断言验证不兼容字段形状转换、未知字段保留、路径歧义和有损升级的 `RequiresConfirmation` 标记。 | `ISaveCodec<T>` 根据源版本解码并转换，编码后按目标版本重新解码校验。已有断言验证同版本返回空结果、源版本较高时拒绝、Codec 失败保留正式档。容器对业务格式保持中立。 | GoDo 由业务决定步骤、保留未知字段的策略和有损提示，迁移服务公开源版本与目标版本。 [GFramework 迁移图](../../../GFramework/GFramework.Game/Data/SaveMigrationGraph.cs#L34) · [文档迁移测试](../../../GFramework/GFramework.Game.Tests/Data/DocumentSaveTests.cs#L47) · [有损升级测试](../../../GFramework/GFramework.Game.Tests/Data/DocumentSaveTests.cs#L303) · [GoDo 预演](../../addons/godo_framework/Runtime/Save/SaveService.Migration.cs#L18) · [GoDo 版本回归](../../Verification/Automated/SaveServiceRegression.cs#L262) |
| 预演和提交 | 预演封存文档快照。提交检查仓库、槽位、源指纹及目标内容会话，备份写入后复查。同一仓库实例按槽位串行执行关键操作，预演支持取消。已有用例断言候选不可被展示数据改写、并发删除受槽位互斥约束、取消后原档不变。 | 预演封存业务 Payload。同步提交绑定服务实例，成功后一次性消费，暂存前和替换前核对完整文件 SHA-256。已有断言覆盖只改容器头、删除原档、暂存期间写入、跨服务、关闭后提交及二次提交。 | 两边都保护候选和源文件。GoDo 以主线程、单写入进程为使用前提，异步取消与目标内容会话校验分别由 GFramework 的仓库和内容集成提供。 [GFramework 提交](../../../GFramework/GFramework.Game/Data/SaveRepository.Preparation.cs#L108) · [文档提交与取消测试](../../../GFramework/GFramework.Game.Tests/Data/DocumentSaveTests.cs#L154) · [同槽位并发测试](../../../GFramework/GFramework.Game.Tests/Data/SaveRepositoryConcurrencyTests.cs#L21) · [GoDo 提交](../../addons/godo_framework/Runtime/Save/SaveService.Migration.cs#L48) · [GoDo 过期与归属回归](../../Verification/Automated/SaveServiceRegression.cs#L289) |
| 完整性与恢复 | 迁移和恢复分别创建槽内独立备份键，恢复接收指定键并为被替换档另建备份。现有用例断言备份或写入失败时保留原档，以及恢复后两份文件字节一致。 | 普通容器校验 Payload 的 SHA-256，正式档损坏时尝试普通备份。迁移使用独立的 `.migration.bak`，普通保存不会轮换它，下一次迁移成功时更新它。恢复原始字节并保留被覆盖的健康正式档为普通备份。现有用例覆盖轮换、两类备份独立性、替换及回滚失败。 | GFramework 可以按键恢复多个历史点。GoDo 每槽保留最近一次迁移前的专用备份，并在普通加载中提供容器校验和损坏回退。 [GFramework 恢复](../../../GFramework/GFramework.Game/Data/SaveRepository.Preparation.cs#L133) · [写入失败与恢复测试](../../../GFramework/GFramework.Game.Tests/Data/DocumentSaveTests.cs#L185) · [GoDo 普通加载](../../addons/godo_framework/Runtime/Save/SaveService.cs#L97) · [GoDo 恢复与故障回归](../../Verification/Automated/SaveServiceRegression.cs#L347) |
| 内容包与分块 | 主游戏块和各 Mod 块可独立迁移。匹配内容目录时检查缺包、版本和指纹，必要时调用游戏恢复策略，提交时拒绝已变更的内容会话。已有断言覆盖未启用 Mod 的块保留、缺包修复和会话变化。 | Save 容器保存一份由 Codec 解释的 Payload，公开服务以槽位、版本、预演和备份为边界。 | GoDo 游戏可在自己的 Payload 中保存内容标识。框架级独立分块、缺包恢复与会话校验是剩余差距。 [GFramework 内容检查](../../../GFramework/GFramework.Game/Data/SaveRepository.Content.cs#L13) · [Mod 块测试](../../../GFramework/GFramework.Game.Tests/Data/DocumentSaveTests.cs#L253) · [缺包修复测试](../../../GFramework/GFramework.Game.Tests/Data/ContentSaveTests.cs#L85) · [目标会话变化测试](../../../GFramework/GFramework.Game.Tests/Data/ContentSaveTests.cs#L221) · [GoDo Save 契约](../../addons/godo_framework/Runtime/Save/USAGE.md#L3) |

GoDo 第三批已有 Runtime 注册及退出注销、19 项 Save 回归入口，以及由真实 `v0.7.0` 包生成旧档的升级回归。后者断言业务字段迁移、备份原始字节和恢复原始字节。模块记录显示 Windows 托管 ExportRelease 已运行迁移与恢复，`win-x64` Native AOT 虽生成发布和打包产物，但卡在 C# 节点实例化，尚未进入迁移验证入口。当前证据也未建立跨进程写入、断电恢复、其他平台表现或两边性能差异。 [Runtime 注册](../../addons/godo_framework/Bootstrap/GoDoRuntime.Modules.cs#L87) · [19 项回归入口](../../Verification/Automated/SaveServiceRegression.cs#L22) · [旧包升级断言](../../Verification/Package/verify_core_package_lifecycle.py#L188) · [导出验证记录](../../addons/godo_framework/Runtime/Save/USAGE.md#L85)

#### GoDo 改动与已验证结果

- 改动前在隔离 Windows 项目中分别用两个只差大小写的 `SaveSlot` 写入 `11` 和 `22`。两个 ID 按序号比较不同，但第二次写入命中了同一正式文件，两次读取均为 `22`。GoDo 现在统一检查该槽位相关文件的实际拼写与文件系统身份，拒绝命中同一文件的别名。原有大写槽位继续按原名使用，存档格式和文件名保持原样。 [槽位标识](../../addons/godo_framework/Core/Save/SaveSlot.cs#L43) · [检查入口](../../addons/godo_framework/Runtime/Save/SaveService.cs#L460)
- 隔离存档目录中的 Debug 和 Windows 托管导出均为 22/22。新增回归验证旧大写槽位、正式档和仅存普通备份的别名拒绝、迁移预演后的大小写变化、专用备份和暂存保护，以及通过原拼写精确恢复。检查仅在存档调用中执行，按槽位文件名匹配目录条目，不读取其他槽位内容。 [新增用例](../../Verification/Automated/SaveServiceRegression.cs#L243)

#### 待验证判断、GoDo 改动范围和验收

最小可借鉴契约是将破坏性变换变成玩家可理解的确认项，例如迁移后某个旧字段会被清除。若有实际用例，先由一个消费项目在自己的 Codec 和读档流程中记录受影响字段及结果，以现有 `PrepareMigration` 生成候选，在业务确认后提交同一份预演。预计改动限于该项目的 Codec、确认流程和测试数据，沿用 GoDo 的公共 API、容器、备份与场景入口。涉及框架源码的实现另行确认。

建议用一个真实旧档和两个对照样本验收。以下均为未来试点的验收条件。

1. 无损样本正常显示迁移结果。有损样本明确列出受影响字段，取消后正式档及任何已有备份的字节保持原样。
2. 确认后读出目标版本和预期业务字段，专用备份逐字节等于原档。恢复后用旧版 Codec 读出原业务值，并逐字节比对正式档。
3. 预演后另存或删除原档，提交旧预演应被拒绝。原槽位保持最新状态，业务流程提示重新预演。再运行现有 Save 和 Runtime 生命周期回归，在计划交付的托管导出中重复关键用例。

多路径、降级和多历史点各自需要业务证据。多个发行分支汇合时验证 Codec 能否清楚解释路径，连续两次升级后确需回到第一版时验证现有备份能否满足恢复流程，真实缺包读档出现后再验证内容会话与修复规则。若试点仍在 Godot 主线程执行，用常见与最大预期槽位测量预演、提交的耗时和托管分配，并按读档界面的帧预算判定。若后续涉及运行时序列化改动，另行核对 Native AOT 的元数据约束和目标 RID 实际导出行为。

### 16. 设置

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 应用与保存 | 类型化模块由显式 Dispatcher 逐项应用。批量应用会汇总失败并通知各项结果。保存单独调用，使用可取消的异步入口。已有测试断言单项失败仍处理剩余项。 | 系统设置和业务模块独立存档，应用顺序稳定，区分可选失败与关键失败。音量和语言可立即生效，显式保存用于避免滑块频繁写盘。已有测试断言故障隔离、旧设置兼容与备份恢复。 | GFramework 的批量结果适合验证多个模块的应用结果。GoDo 的分槽适合逐步加入业务域并限制坏档影响，保存为同步逐槽 I/O。没有证据表明 GFramework 的原生显示切换并发执行，也未测得两边的处理耗时。 [GFramework 应用](../../../GFramework/GFramework.Game/Setting/SettingsSystem.cs#L40) · [批量结果测试](../../../GFramework/GFramework.Game.Tests/Setting/SettingsSystemTests.cs#L19) · [GoDo 保存](../../addons/godo_framework/Runtime/Settings/SettingsService.cs#L149) |
| 窗口变更与失败恢复 | DodgeTheCreeps 业务示例捕获当前实际窗口设置，应用候选后保存。失败时尝试恢复，恢复也失败则保留两次异常。 | 改动前的业务入口分别即时更改模式和尺寸，应用后进入可保存快照。Windows 适配器的单项即时入口调用 DisplayServer 后返回 Applied。 | 示例的失败回退值得借鉴。玩家看不到确认按钮的情况需要独立的倒计时策略，未在该示例中发现这一机制。 [GFramework 示例](../../../GFramework/Samples/DodgeTheCreeps.Advanced/Settings/SettingsService.cs#L118) · [GoDo 窗口适配器](../../addons/godo_framework/Runtime/Settings/WindowsSettingsPlatformAdapter.cs#L15) |

#### GoDo 改动与已验证结果

- 新增 `BeginDisplayPreview` 与用于倒计时、确认和取消的 `DisplaySettingsPreview`。Windows 先捕获当前原生窗口状态，再试用模式与窗口尺寸。确认只写内存快照，保存由业务调用。取消、超时、设置页隐藏、Owner 退树和服务关闭时尝试回退，部分应用失败时保留原始异常并尝试恢复。试用复用 Scheduler 的真实时间任务与 Owner 信号，无新增逐帧处理或场景节点。 [试用服务](../../addons/godo_framework/Runtime/Settings/SettingsService.DisplayPreview.cs#L16) · [使用契约](../../addons/godo_framework/Runtime/Settings/USAGE.md#L24)
- 改用实际 DisplayServer 识别 `--headless`，避免 Windows 无头进程误走窗口适配器。隔离的 Debug 和 Windows 托管 Release 的设置回归均通过 17/17，包含显式保存隔离、无头降级、页面隐藏和退树、部分失败与恢复失败、游戏暂停时超时。试用使用模拟 Windows 适配器，计时使用真实 Scheduler。 [平台适配](../../addons/godo_framework/Runtime/Settings/SettingsPlatformAdapterFactory.cs#L9) · [设置测试](../../Verification/Automated/SettingsServiceRegression.cs#L37)

#### 待验证判断和实际窗口验收

限时确认适合游戏内的高风险显示变更。Windows 独立窗口需以实际桌面验证窗口、无边框、全屏之间切换时，确认后保存候选值，取消或暂停期间超时后恢复原来的可见状态。多显示器和不同 DPI 的验证应检查恢复时所在屏幕以及窗口化时的客户区位置和尺寸。全屏按 Godot 的定义铺满显示器，试用选择的尺寸供窗口化时使用。真实显示切换延迟、驱动行为和多显示器恢复目前未实测。

### 17. 配置

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 配置来源与诊断 | YAML 与 Schema 分开，生成强类型配置和读表入口。加载能校验跨表引用，诊断可提供文件、表和逻辑字段路径。 | Godot Inspector 可直接编辑配置 Resource 和子资源，业务通过 `Validate()` 声明内容约束。失败保留资源键、配置类型和具体异常。 | 外部表格的批量约束和诊断在 GFramework 更完整。GoDo 的资产、场景和 Inspector 接线适合本就依赖 Godot Resource 的配置。 [GFramework 生成器](../../../GFramework/GFramework.Game.SourceGenerators/Config/SchemaConfigGenerator.cs#L20) · [字段诊断](../../../GFramework/GFramework.Game.Abstractions/Config/ConfigLoadDiagnostic.cs#L11) · [GoDo 配置契约](../../addons/godo_framework/Runtime/Config/USAGE.md#L3) |
| 加载、重载与失败 | 首载可异步读文件与取消，按注册顺序加载，所有候选都通过验证后按表发布。可访问源码目录时可以监听变化并重验受影响的表。已有断言验证坏 Schema 或引用失败时保留旧值。 | 普通同步加载由 ResourceHub 统一处理。改动前，在隔离项目中保留原实例，将磁盘值从 42 改为 77，再次通过 `ConfigHub.Load` 读到的仍是同一实例和 42。 | 手动重读可解决 Godot 资产调参时缓存看不到新值的问题。两边暂无可对比的 I/O 与内存基准。 [GFramework 首载](../../../GFramework/GFramework.Game/Config/YamlConfigLoader.cs#L98) · [重载检查](../../../GFramework/GFramework.Game/Config/YamlConfigLoader.cs#L1127) · [失败回归](../../../GFramework/GFramework.Game.Tests/Config/YamlConfigLoaderTests.cs#L3124) |

#### GoDo 改动与已验证结果

- `ConfigHub.LoadCandidate<T>` 使用 ResourceHub 的内部同步入口和 Godot `CacheMode.IgnoreDeep`，从当前资源内容读取候选及依赖，复用普通加载的类型检查和配置验证。调用方可先构建业务索引，然后替换持有的引用。读取或验证失败时可以继续使用已持有的实例，普通加载仍复用原来的缓存。 [候选入口](../../addons/godo_framework/Runtime/Config/ConfigHub.cs#L31) · [资源加载](../../addons/godo_framework/Runtime/Resources/ResourceHub.cs#L54)
- 回归在独立的可写数据目录内测试正常缓存中的 42、有效候选 77、坏值 -1 拒绝和修复后的 88。另验证外部依赖也会刷新，失败与成功重读都保留旧缓存中的主资源和依赖。配置 Debug 与 Windows 托管 Release 为 7/7，现有资源 Debug 回归为 11/11。 [配置回归](../../Verification/Automated/ConfigRegression.cs#L79) · [候选使用方式](../../addons/godo_framework/Runtime/Config/USAGE.md#L44)

#### 待验证判断

单份候选适合开发期手动调参。真实项目需要确认重读调用点和配置引用的替换边界，例如下一波刷新前更新敌人目录。同步重读会读入依赖链，较大配置的主线程延迟和两份资源同时存活的峰值需要实测。出现多个配置必须一起更新的实际项目后，再评估跨表验证、文件监听和多表发布的契约。

### 18. 本地化

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 翻译与语言切换 | 读取 JSON 表，用语言管理器关联回退表与当前 CultureInfo。 | 复用 Godot PO、上下文、复数规则和 Control 自动翻译。Settings 负责将玩家语言持久化，动态文案能监听语言切换。 | Godot 项目可沿用原生翻译工具与布局。GFramework 的文本表与格式器适合纯 C# 的文本处理。 [GFramework 语言和表](../../../GFramework/GFramework.Core/Localization/LocalizationManager.cs#L220) · [GoDo 翻译和切换](../../addons/godo_framework/Runtime/Localization/LocalizationService.cs#L66) |
| 动态参数与表现 | 支持命名参数、条件、复数和可插拔的格式器。现有断言覆盖多参数、紧凑数字与非法格式参数回退。Godot 富文本组件另提供关闭动态效果的开关。 | 改动前只返回翻译模板。隔离测试中切至 `fr-FR` 后，`Translate` 得到 `Bonjour`，普通 C# 格式化仍显示 `1.25`，显式法语格式才为 `1,25`。 | 按玩家语言动态格式化是已复现的差距。紧凑数字需要项目定义单位，文本动画属于界面表现。 [GFramework 格式化](../../../GFramework/GFramework.Core/Localization/LocalizationString.cs#L155) · [格式化用例](../../../GFramework/GFramework.Core.Tests/Localization/LocalizationIntegrationTests.cs#L110) · [富文本开关](../../../GFramework/GFramework.Godot/Text/GfRichTextLabel.cs#L32) |

#### GoDo 改动与已验证结果

- 新增 `LocalizationExtensions.Format`。通过玩家当前 Locale 选择 .NET 区域性，使用标准位置占位符，允许译者重新排列参数。普通翻译和复数模板均可作为输入。找不到 .NET 区域性时使用 `InvariantCulture`。无效模板通过 `FormatException` 反馈。 [格式化实现](../../addons/godo_framework/Runtime/Localization/LocalizationExtensions.cs#L20)
- 独立 Debug 和 Windows 托管 Release 回归均通过 10/10。新增用例验证法语小数点、月份名称、参数换序、单复数模板、无效占位符、区域性回退，以及线程和 UI 区域性保持原值。 [回归用例](../../Verification/Automated/LocalizationRegression.cs#L185)

#### 待验证判断

动态数字和日期可在数据或 Locale 变化时刷新。Windows 以外的区域性数据、RTL 界面、字体覆盖和高频文本场景仍需按目标平台验收。额外隔离验证确认 Godot 伪本地化会改写 `F2` 和 `MMMM`，真实格式验收应使用目标语言并关闭该诊断。紧凑数字和富文本动画按实际界面需求分别评估。

### 19. ECS

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 宿主与生命周期 | Arch 宿主借用外部 World，显式启动和停止。初始化失败也为尝试过的系统执行逆序业务清理。系统有 BeforeUpdate、Update、AfterUpdate 三个阶段。 | Friflo 宿主随 Godot 节点入树创建 World，退出关闭，选择普通帧或物理帧驱动。业务场景直接注册原生 Friflo 系统。 | GFramework 提供系统装配与初始化编排，GoDo 专注于场景所有权和 Godot 调度。两边的“阶段”对应不同层次。 [GFramework 宿主](../../../GFramework/GFramework.Ecs.Arch/ArchRuntime.cs#L38) · [GoDo 宿主](../../addons/godo_framework/Integrations/FrifloEcs/Runtime/EcsWorldHost.cs#L20) |
| 更新错误与性能 | 任一阶段异常后进入故障终态，已有断言验证后续不会再次执行系统。统计按需开启。空系统示例测量宿主开销。 | 改动前真实普通帧中首次系统异常会被 Godot 记录，宿主仍开启 Process。四帧内失败探针被调用四次，后续系统更新三次。Friflo Debugger 只读取性能状态，现有基准运行实体移动查询。 | 故障后继续执行是已复现的问题。两套基准采用不同负载，无法比较后端性能。 [Arch 故障断言](../../../GFramework/GFramework.Ecs.Arch.Tests/Ecs/ArchRuntimeTests.cs#L43) · [Arch 基准](../../../GFramework/Samples/ArchRuntimeDemo/Program.cs#L38) · [Friflo 基准](../../Verification/Performance/FrifloEcsBenchmark.cs#L20) |

#### GoDo 改动与已验证结果

- 新增 `EcsWorldHost.IsFaulted`。系统异常后关闭普通帧与物理帧，重新抛出原异常，并保留当前 World 供诊断。故障 World 拒绝重新启用。退树关闭后可重新入树创建 World，旧 World 抛出的异常不会标记已经换上的新 World。Debugger 显示“故障停机”。 [故障处理](../../addons/godo_framework/Integrations/FrifloEcs/Runtime/EcsWorldHost.cs#L120) · [回归](../../Verification/Automated/FrifloEcsRegression.cs#L194)
- 隔离 Debug 为 11/11，Windows 托管 Release 为 9/9（仅运行时用例）。两种真实 Godot 帧阶段各验证首次异常、后续帧停止和重新入树恢复。Windows Godot 4.7.2 Headless Debug 将移动查询基准改为经过宿主调用，1 万和 10 万实体的单次样本平均约 0.046 ms 和 0.359 ms，两档稳态当前线程分配均为 0 B。该样本不含 Godot 帧派发、物理或渲染。

#### 待验证判断

当前停机保护适合本地场景中发生半更新时避免继续推进。实际项目要按业务选择如何退出故障场景，并从可用状态重建新 World。跨平台、Native AOT 运行、多个系统与真实游戏负载需要单独验证。

### 20. Audio

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 音量与总线 | `AudioBusMap` 可把主音量、BGM、SFX 映射到项目已有 Bus。设置适配同步写入 Godot 音量，查找失败时警告。 | 内置 Master、BGM、SFX 映射。缺少 BGM 或 SFX 时运行时建立并发送到 Master。 | GFramework 适配可接入已有自定义 Bus，GoDo 的默认接线可直接用于新项目。 [GFramework 音量设置](../../../GFramework/GFramework.Godot/Setting/GodotAudioSettings.cs#L24) · [总线映射](../../../GFramework/GFramework.Godot/Setting/Data/AudioBusMap.cs#L10) · [GoDo 总线](../../addons/godo_framework/Runtime/Audio/AudioBusController.cs#L13) |
| 播放与生命周期 | 已检查的 Godot 音频适配提供音量应用。 | 具有 BGM 交叉淡化、资源准备、分离的非空间与 3D Voice 池、容量和抢占。3D 跟随音效可在目标失效后回收。改动前，在隔离项目中移除场景节点后，非空间循环音效的句柄仍活动，调用 `TryStopSfx` 才回收。 | 长期音频服务需要允许运行中的场景声明某条循环音效何时结束。两边没有可比的播放基准。 [GoDo 播放契约](../../addons/godo_framework/Runtime/Audio/USAGE.md#L73) · [3D 跟随测试](../../Verification/Automated/AudioServiceRegression.cs) |

#### GoDo 改动与已验证结果

- `PlaySfxAsync(key, options, owner)` 通过节点退树信号和现有播放 ID 管理单次播放。节点退出立即回收该 Voice 或归还待加载名额。自然结束、手动停止、抢占、资源失败、StopAll 和服务关闭解除订阅。共享资源仍可为其他请求完成。 [接口](../../addons/godo_framework/Runtime/Audio/IAudioService.cs#L171) · [准入与清理](../../addons/godo_framework/Runtime/Audio/SfxPoolController.cs)
- Debug 和 Windows 托管 Release 均为 22/22，纯 .NET CoreProbe 通过。用例断言待加载名额即时可复用、已抢占的请求保留结果、旧节点退出不停止复用的同一个 Voice，以及无绑定音效继续播放。现有 Release 百路缓存突发用例单次记录约 8.64 ms 和 81168 字节当前线程分配。该数据覆盖旧播放入口，含测试与框架开销。 [节点绑定回归](../../Verification/Automated/AudioServiceRegression.cs#L605)

#### 待验证判断

关卡环境循环声适合绑定到声明其所有权的节点。实际音频输出、正式关卡切换中的听感和其他目标平台仍需在消费项目中验证。节点绑定的额外提交成本尚未独立量化。

### 21. Camera

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 主镜头编排 | `Node3DSceneBehavior` 可封装包括 Camera3D 在内的 Node3D 生命周期。在本地场景、Godot 和示例目录未发现同职责的主镜头服务。 | 提供按语义 ID 注册、切换和恢复最近有效 Rig 的入口。不同场景可短暂使用同名 Rig，同一场景拒绝重复 ID。Phantom Camera 可选适配将激活映射为优先级。 | 仅需一台 Camera3D 的场景可以直接使用引擎节点。多镜头及跨场景恢复在 GoDo 有专用契约。 [GFramework Node3D 场景行为](../../../GFramework/GFramework.Godot/Scene/Node3DSceneBehavior.cs#L20) · [GoDo 相机服务](../../addons/godo_framework/Runtime/Camera/CameraService.cs#L40) |
| 重用场景节点 | 已查路径提供通用场景生命周期。 | 改动前，真实 Godot 测试中同一 Rig 退树再入树后，节点已在树上，但镜头 ID 无法激活。原来只在首次 Ready 注册，退树便注销。 | 基于场景池或临时摘除的复用，需要在每次入树时重新初始化后端并注册。 [Rig 生命周期](../../addons/godo_framework/Runtime/Camera/CameraRig.cs#L24) |

#### GoDo 改动与已验证结果

- 退树时按实例注销并清理，随后为该 Rig 请求下一次入树的 Ready。再次入树沿用同一后端初始化与注册路径，激活由业务显式调用。只有注册成功的 Rig 才保留注册服务引用。请求发生在生命周期边界，运行中没有新增逐帧工作。 [GoDo 实现](../../addons/godo_framework/Runtime/Camera/CameraRig.cs#L37)
- 隔离 Debug 与 Windows 托管 Release 均通过核心 17/17、Phantom Camera 7/7。用例覆盖多次重入、同场景重复 ID 拒绝、冲突清除后重新注册、以及真实 Phantom 后端重入后重置并可再次激活优先级。 [核心重入回归](../../Verification/Automated/CameraServiceRegression.cs#L237) · [Phantom 回归](../../Verification/Automated/PhantomCameraRigRegression.cs#L51)

#### 待验证判断

复用镜头的实际场景仍需验证转场是否连续，以及第三人称跟随、鼠标环绕与避障表现。现有自动测试确认注册与优先级，真实镜头表现及 Windows 之外的平台需要消费项目验收。

### 22. DataTable

#### 已验证事实

| 契约 | GFramework | GoDoFramework | 实际开发差距 |
| --- | --- | --- | --- |
| 数据准备 | 按加载计划合并内容包与补丁，校验最终引用，构造强类型读表入口。已有断言覆盖合并顺序、来源追踪和缺失引用。 | 离线校验 CSV、Schema 和外键，生成确定性 `.gdtb`、C# 读取器和 Client/Server 产物。运行时逐表同步读取，在表之间让出一帧，完整成功后一次发布。 | GFramework 的优势在运行期内容组合和追踪来源。GoDo 的优势在可重复构建、客户端与服务端隔离及稳定的二进制读取。两边暂无同负载性能实测。 [GFramework 内容加载](../../../GFramework/GFramework.Game/Content/ContentCatalogLoader.cs#L54) · [引用测试](../../../GFramework/GFramework.Game.Tests/Content/ContentRuntimeTests.cs#L241) · [GoDo 编译器](../../addons/godo_framework/Tools/DataTable/godo_datatable.py#L1377) |
| 数据批次一致性 | 内容组合后复核包指纹。已有测试覆盖发现包后文件被改动时拒绝发布。 | 旧读取器能验证单表自身的 SHA-256。隔离验证中，保留原 Manifest，混入另一批合法生成的 `Item.gdtb`，仍读到了改后的铁剑价格 321，原值为 120。 | 单表正确还需要保证它属于同一次编译。GoDo 可沿用现有表内哈希，在发布前绑定 Manifest 与各表。 [指纹变化断言](../../../GFramework/GFramework.Game.Tests/Content/ContentRuntimeTests.cs#L281) · [表级加载](../../addons/godo_framework/Runtime/DataTable/DataTableService.cs#L96) |

#### GoDo 改动与已验证结果

- 新编译批次在所有表条目中输出 `payload_sha256`，客户端与服务端 Manifest 保留对应表摘要。读取器核对文件头与 Manifest，再沿用原有 payload 校验。读取文件次数和 SHA-256 计算次数不增加。全表均无摘要时沿用旧包规则，部分缺失或字段无效会拒绝加载。 [编译器](../../addons/godo_framework/Tools/DataTable/godo_datatable.py#L1437) · [读取契约](../../addons/godo_framework/Core/DataTable/DataTableDefinition.cs#L46) · [验证与发布](../../addons/godo_framework/Runtime/DataTable/DataTableService.cs#L323)
- Python 编译器回归 41/41。Debug 与 Windows 托管 Release 隔离回归均为原有 14/14、混批与旧包 5/5。混批失败时前序已读取的表也不可查询，换回正确文件后能从原目录重试。隔离导出使用重生成的新配套产物，通过发布门禁。 [运行时回归](../../Verification/Automated/DataTableServiceRegression.cs#L137) · [隔离导出](../../Verification/Experimental/DataTable/verify_export_release.py#L137)

#### 待验证与交付状态

win-x64 Native AOT 发布和导出成功，独立原生进程中的 Manifest 源生成解析和读表委托契约通过。完整导出包在 Godot C# 节点类型实例化阶段报错，未进入数据表回归。经确认同步工作区 Base 样例的 Manifest 与 C# 读取器，三个 CSV 和三个 `.gdtb` 均逐字节保留。工作区 `verify-generated` 通过。

### 23. 编辑器插件

#### 已验证事实

- GFramework 的 VS Code 工具支持 Schema 表单、同域批量修改和保存后校验，Problems 面板能按文件定位，诊断范围固定在文件首行。Node 纯逻辑测试通过 135/135。 [VS Code 工具](../../../GFramework/tools/gframework-config-tool/src/extension.js#L530) · [配置测试](../../../GFramework/tools/gframework-config-tool/test/configValidation.test.js)
- GoDo 在 Godot 内集中管理 Runtime 安装、健康检查、资源清单、UI 配置、数据表和编辑器扩展。隔离复现中，确认框显示旧位置，外部修改 Schema 后，实际生成写入了两个新位置。 [GoDo EditorPlugin](../../addons/godo_framework/USAGE.md) · [DataTable 确认流程](../../addons/godo_framework/Tools/DataTable/Editor/datatable_editor_extension.gd#L525)

#### GoDo 改动与已验证结果

- 单表及全量预览均使用同一次读取的 Schema 内容生成目标和摘要。确认时拒绝路径或摘要变化，后台编译器在解析同一份已校验内容后才计算输出位置。计算只发生在编辑器命令期间。 [预览与确认校验](../../addons/godo_framework/Tools/DataTable/Editor/datatable_editor_extension.gd#L525) · [编译器校验](../../addons/godo_framework/Tools/DataTable/godo_datatable.py#L140)
- Windows 临时项目中，Godot 4.7.2 无界面验收通过 10/10，覆盖单表与全量的切换 Schema、原地编辑、取消、后台开始读取前的编辑和重新预览。拒绝情形保留旧产物且未在新目标生成文件。Python 编译器回归通过 43/43，工作区 `verify-generated` 和 Debug 构建通过。 [编译器回归](../../Verification/Experimental/DataTable/verify_prototype.py#L224) · [编辑器契约](../../addons/godo_framework/Tools/DataTable/USAGE.md#L101)

#### 设计判断与待验证

GoDo 的首要收益来自统一 Godot 项目操作与确认后写入的一致性。GFramework 的表单与批量编辑适合密集维护配置。GoDo 是否需要类似的实时诊断或批量编辑，取决于团队在真实数据维护中的耗时和错误频率。可视 Godot 编辑器的弹窗操作仍待人工验收。

### 24. 运行时 Debugger

#### 已验证事实

- GFramework 可在创建 EventBus 时开启每实例统计，记录各类型发布数及总成功、失败回调数。按类型计数使用锁。隔离验证确认无监听的发布仍计数，回调异常会中止投递并传播。 [GFramework EventBus](../../../GFramework/GFramework.Core/Events/EventBus.cs#L13) · [统计用例](../../../GFramework/GFramework.Core.Tests/Events/EventStatisticsTests.cs)
- GoDo 在游戏内提供 Procedure、Scene、UI 联合诊断及资源、调度、事件、控制台等快照。原 Events 页显示当前监听来源，发布频率要从日志判断。GoDo 保留监听异常后继续派发的契约。 [Debugger](../../addons/godo_framework/Debugger/USAGE.md) · [EventChannel 派发](../../addons/godo_framework/Core/EventChannel/EventChannel.Registry.cs)

#### GoDo 改动与已验证结果

- Events 可手动开启采集，按类型显示发布、无回调、成功与失败。每次保留最多 64 种类型并累计省略的发布次数。切页、折叠或停止后冻结计数，重新开启清空。EventChannel 回归通过 18/18，Debugger 场景回归通过。Debug 和 Release 编译通过，程序集元数据确认 Release 无采集类型、内部入口和 Debugger 节点类型。 [采集实现](../../addons/godo_framework/Debugger/DebuggerOverlay.Framework.cs#L209) · [行为回归](../../Verification/Automated/DebuggerOverlayRegression.cs#L1656)
- Windows 上隔离测量实际 EventChannel 派发，使用优化的 .NET 10 并关闭日志采集。预热后 7 轮取中位数。8 种类型且每种 2 个回调，关闭到开启为 22.6 到 37.1 ns/次。65 种类型且每种 4 个回调，含一种超限类型，关闭到开启为 33.5 到 52.5 ns/次。两组派发循环开关前后实测托管分配均为 0 B。数字仅涵盖派发循环，启动分配和 UI 排版未纳入。

#### 设计判断与待验证

按需采集适合区分漏发、未注册和回调失败。真实项目帧耗时受日志和业务回调影响。可视 Godot 编辑器仍需手动核对窄视口的计数列和省略提示。

### 25. CQRS

#### 已验证事实

- GFramework 用同一运行时分发单响应请求、异步通知及结果流。通知支持顺序和并发等待策略，处理器可经过有序管道，调用方作用域可以覆盖整个流枚举。已有用例覆盖作用域、顺序、异常与发布策略，本轮核对用例源码，未重跑 GFramework CQRS 测试。 [派发源码](../../../GFramework/GFramework.Cqrs/Internal/CqrsDispatcher.cs#L92) · [作用域测试](../../../GFramework/GFramework.Cqrs.Tests/Cqrs/CqrsScopedRuntimeTests.cs#L21) · [通知测试](../../../GFramework/GFramework.Cqrs.Tests/Cqrs/CqrsNotificationPublisherTests.cs#L149)
- GoDo 通过具体接口返回任务、结果和失败，EventChannel 承担主线程事实通知。Demo3D 的主菜单和关卡流程直接等待场景切换，向加载界面报告进度，并传递流程取消令牌。Godot 4.7.2 Windows 无界面回归中，Procedure 通过 28/28，Scene 通过 10/10。 [关卡调用](../../Demo3D/Gameplay/GameplayProcedure.cs#L38) · [架构边界](../01_架构/架构基线.md#51-eventchannel-事件分层)

#### 已确认取舍与重评条件

维持类型化服务与 EventChannel 的现有分工，暂缓引入 CQRS。源码确认 GFramework 的统一管道和流式调用能力更完整。当前已核实的 GoDo 工作流可以直接表达结果、取消和清理，新增派发层的收益尚待实际调用证明。

当多个业务入口重复维护相同的校验、计时、取消或流处理步骤时，先选一条实际链路验证。验收要求包括减少重复、保留失败语义、取消后释放调用方资源，以及 Godot 对象操作仍由主线程负责。若后续采用运行时注册，须单独验证静态注册与 Native AOT 构建。

### 26. Store 与绑定属性

#### 已验证事实

- GFramework 的 Store 支持 Selector、批量通知和可选历史。隔离测试确认 Selector 回放当前值、跳过相等或无关变化并支持解绑。同时复现了独立 `BindableProperty` 在初始回调写入新值时漏掉一次通知。 [Selector](../../../GFramework/GFramework.Core/StateManagement/StoreSelection.cs#L130) · [绑定属性](../../../GFramework/GFramework.Core/Property/BindableProperty.cs#L125)
- GoDo 原收集 HUD 只接收进度事件。隔离 Demo3D 启动后，原 HUD 显示 `1 / 5` 时创建的第二个 HUD 显示 `0 / 5`，两个 HUD 在下一次收集才一起更新。输入设备提示已有读当前值再跟踪增量变化的用法。 [HUD](../../Demo3D/Gameplay/GameplayHud.cs)

#### GoDo 改动与验收

- 新增 `ObservableValue<T>` 与 `IReadOnlyObservableValue<T>`。关卡每次进入时创建自己的当前值，HUD 订阅时立即取得当前进度，退树释放订阅。相等值跳过通知，观察回调写回同一实例时明确拒绝。初次回调失败解除订阅，更新后的观察异常由 ErrorHub 报告。 [使用说明](../../addons/godo_framework/Core/ObservableValue/USAGE.md) · [关卡接入](../../Demo3D/Gameplay/GameplayProcedure.cs)
- 纯 .NET CoreProbe 的该模块专项在 Debug、Release 与 Windows 原生 AOT 均通过 5/5。稳定订阅后的整数更新循环通过零托管分配校验。Windows Godot 4.7.2 隔离副本的 Demo3D 流程回归通过，覆盖晚打开立即显示 `1 / 5`、两个 HUD 同步、关闭后释放以及重开归零。Debug、Release 工程编译和公开 API 审计通过。 [独立回归](../../Verification/.CoreProbe/ObservableValueRegression.cs) · [HUD 回归](../../Verification/Automated/Demo3DFlowRegression.cs)

#### 设计判断与待验证

此次实现覆盖局部当前值的读取和观察。完整 Store 的采用取决于背包、任务等业务是否形成多处派生状态与批处理需求。Godot 无界面回归仍有既有 GuideInput 重绑定空引用，并在退出时报告一个未定位来源的 RefCounted 警告。可视 HUD 与完整游戏 AOT 导出未在本项验证。

### 27. DLC 与资料型 Mod

#### 已验证事实

- GFramework 可根据兼容版本和依赖排序内容包，应用内容补丁，并识别存档缺失的包。隔离探针用模拟原生调用验证了全部包先通过信任校验才挂载，已校验的包按计划顺序挂载。模拟第二个包挂载失败后，宿主要求重启，并停止提供此前已挂载内容的路径。实际 Godot PCK 挂载和完整内容包套件本轮未重跑。 [依赖解析](../../../GFramework/GFramework.Game/Content/ContentPackResolver.cs) · [挂载器](../../../GFramework/GFramework.Godot/Content/GodotContentPackMounter.cs#L50) · [缺包读档用例](../../../GFramework/GFramework.Game.Tests/Data/ContentSaveTests.cs#L117)
- GoDo 的 DataTable 已验证从 PCK 读取编译数据、校验 Manifest 并提交独立数据集。发版工具可检查 Client、Server 的表集。包选择、版本冲突和存档依赖仍需要外层流程处理。 [DataTable 运行时](../../addons/godo_framework/Runtime/DataTable/USAGE.md#L86) · [PCK 验证入口](../../Verification/Experimental/DataTable/README.md)

#### 已确认取舍与试点条件

暂缓引入通用内容包系统。首个官方 DLC 确定后，先试点一个受信的本地包与一个独立数据集，沿用 ResourceHub、DataTable 和 Save 的现有职责。

试点验证包校验后正常加载、错版本在挂载之前拒绝、缺包时原存档保持可用供后续恢复，以及原生挂载失败时明确标记重启。研究结论尚未进入运行时代码。

### 28. 代码 Mod / Harmony

#### 已验证事实

- GFramework 在桌面托管 .NET 中支持游戏发版后加载已批准的 DLL。宿主检查声明的 API 版本、游戏身份、能力依赖和包指纹，使用独立的依赖加载上下文，并在关闭时逆序清理。Harmony 扩展按 Mod 管理补丁和撤销。代码以游戏进程权限执行，启用状态、版本或顺序变化需要重启。已核对源码和相关测试，未运行完整测试套件。 [Mod 宿主](../../../GFramework/GFramework.Game/Modding/GameModHost.cs#L48) · [加载上下文](../../../GFramework/GFramework.Game/Modding/GameModLoadContext.cs#L11) · [Harmony 用例](../../../GFramework/GFramework.Game.Harmony.Tests/HarmonyModExtensionTests.cs#L34)
- 隔离 Windows x64 探针使用同一个测试 DLL 和同一个动态装载入口。托管 .NET 能成功加载，Native AOT 抛出 `PlatformNotSupportedException`。GoDo 的 Procedure 回归通过 28/28，覆盖正常流程清理和运行时关闭的现有契约。该探针不涉及完整游戏导出。 [GoDo 架构边界](../01_架构/架构基线.md#L168) · [.NET Native AOT 限制](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/#limitations-of-native-aot-deployment) · [Procedure 回归](../../Verification/Automated/ProcedureRegression.cs)

#### 已确认取舍与试点条件

维持编译时显式接入，暂缓引入代码 Mod 宿主和运行时补丁。若实际游戏出现可选玩法扩展需求，先用一条静态接入链路验证显式能力声明和资源所有权，验收重复启停、部分初始化失败后的清理和目标平台 AOT 发布。

### 29. Roslyn 源码生成器

#### 已验证事实

- GFramework 提供配置类型、节点引用、信号、场景辅助和 CQRS 注册表等编译期生成。本轮隔离运行配置生成器，确认两个 Schema 键映射到同一个 C# 属性名时返回 `GF_ConfigSchema_014` 且不生成文件，修正后恢复生成。 [工具目录](../../../GFramework/docs/zh-CN/source-generators/index.md) · [冲突用例](../../../GFramework/GFramework.SourceGenerators.Tests/Config/SchemaConfigGeneratorTests.cs#L2293)
- GoDo 支持离线生成 DataTable 数据和 C# 读取器。修复前用 `item_code` 与 `itemCode` 复现两个字段生成 `ItemCode`。临时项目中的 `check`、`generate`、`verify-generated` 都通过，已有读取器被替换，C# 构建随后报 `CS0100` 和 `CS0102`。 [读取器生成](../../addons/godo_framework/Tools/DataTable/godo_datatable.py#L599)

#### GoDo 改动与验收

- 在读取 Schema 时沿用已有命名转换，并按表检查生成属性名。诊断包含表名、原字段及冲突的属性名。拒绝发生在写入前，全量与单表都走同一校验。 [编译器源码](../../addons/godo_framework/Tools/DataTable/godo_datatable.py#L198)
- Python 编译器回归 45/45，覆盖三个命令、单表模式、拒绝后原产物摘要一致、跨表同名与改名后恢复。修正后的临时 C# 读取器编译通过，工作区 Base 数据集的 `verify-generated` 通过。 [编译器回归](../../Verification/Experimental/DataTable/verify_prototype.py#L224)

#### 判断与验证边界

优先借鉴生成前诊断，沿用现有离线编译入口。节点和信号生成只核对了源码及已有用例，其他生成器的采用需结合项目实际重复代码和构建成本。

### 30. 通用并发、存储和函数式工具

#### 已验证事实

- GFramework 提供按键异步锁、按前缀的作用域存储和 Option/Result。Godot 宿主内部提供可等待的主线程调度。隔离验证确认排队时取消会跳过动作，开始后仍可等待实际结果，回调异常传回调用方。 [异步锁](../../../GFramework/GFramework.Core/Concurrency/AsyncKeyLockManager.cs#L22) · [作用域存储](../../../GFramework/GFramework.Game/Storage/ScopedStorage.cs#L14) · [主线程派发](../../../GFramework/GFramework.Godot/Architectures/GodotMainThreadDispatcher.cs#L12)
- GoDo 已保护 EventChannel 等 API 的主线程边界，Save 按自己的临时文件和备份契约处理失败。EventChannel 的 Godot 回归通过 18/18。原有后台调用者需要自行编排投递、取消和完成信号。 [线程守卫](../../addons/godo_framework/Core/MainThreadGuard.cs#L47) · [Save 使用说明](../../addons/godo_framework/Runtime/Save/USAGE.md)

#### GoDo 改动与验收

- 新增 `GoDoRuntime.InvokeOnMainThreadAsync(Action, CancellationToken)`。已就绪时主线程直接执行，后台通过 Godot 延后队列投递。取消、关闭和退树会完成尚未执行的投递任务，执行中的动作继续向等待者交付结果或原始异常。 [实现](../../addons/godo_framework/Bootstrap/GoDoRuntime.Dispatch.cs) · [使用指南](../../addons/godo_framework/Bootstrap/USAGE.md)
- Godot 4.7.2 Windows 无界面生命周期回归通过 12/12，覆盖后台投递线程、排队取消、执行中取消、回调异常、就绪前拒绝、主动关闭和直接退树。Debug、Release 编译和 1068 项公开 API 文档审计通过。 [回归源码](../../Verification/Automated/GoDoRuntimeLifecycleRegression.cs)
- 在同一 Windows Debug 场景中，空动作主线程直接调用实测约 22 ns/次、循环新增托管分配为 0 B。64 个空动作的后台提交约 0.74 μs/次、261 B/次，使用默认取消令牌。数字只计提交线程，未包含 Godot 排队等待和业务回调耗时。

#### 判断与待验证

主线程投递适合把偶发的后台结果交给界面和框架服务。按键锁、通用存储和 Option/Result 仍由实际业务需求驱动。当前只在 Windows 无界面场景执行了功能回归，其他目标平台和完整导出仍待随消费项目验证。 [Godot 线程限制](https://docs.godotengine.org/en/4.7/tutorials/performance/thread_safe_apis.html#scene-tree)

## 收尾验收

2026-12-09 使用 Godot 4.7.2 在 Windows 隔离副本复核当前工作区。发布门禁的 12 个阶段全部取得通过结果。首次检查中，文档站发现 `ObservableValue<T>` 和 `IReadOnlyObservableValue<T>` 的 API 导航分组缺失，加入 Core 分组后中英文站点通过。冷副本完成 Godot 导入后，22 项 Core 和 7 项可选集成及 Demo 工作台回归均通过。

- DataTable 独立生成回归通过 45/45，工作区生成物校验、Client / Server PCK 导出检查及 Windows 托管 ExportRelease 通过。导出可执行文件中的 DataTable 运行时回归通过 14/14，混批和旧包回归通过 5/5。
- Debug、Release 构建通过。公开 API 兼容性门禁通过，识别 68 个新增项。文档站审计通过 1068 个 GoDo API 项。四个发布 ZIP 生成成功，核心 ZIP 的 `v0.7.0 → v0.8.0` 安装、存档兼容、替换升级和安全卸载通过。
- 已修复 GoDo 的 GUIDE 适配层。Esc 取消时，包装对象没有有效的底层输入，适配器按取消完成待处理任务。收尾回归直接等待 Esc 结束采集。修复前触发空引用，采集未结束。修复后 `Demo3DFlowRegression` 通过 1/1 且无空引用，`GuideInputBackendRegression` 通过 12/12。 [重绑定回调](../../addons/godo_framework/Integrations/GuideInput/Runtime/GuideInputRebinding.cs#L560) · [Esc 回归](../../Verification/Automated/Demo3DFlowRegression.cs#L386)
- Demo3D 退出仍报告一条独立的 ObjectDB 警告。隔离实验直接调用 Godot API 异步冷加载 `GameplayScene.tscn` 即可复现。同步加载场景或预热 `CameraRig.cs` 后再异步加载，均未出现警告。预热仅在隔离副本验证。 [关卡场景](../../Demo3D/Gameplay/GameplayScene.tscn) · [Godot 上游同类报告](https://github.com/godotengine/godot/issues/122001)
- 完整游戏的 Native AOT 实际导出运行和其他平台未在本轮复验。 [发布门禁](../../release/README.md)

## 主对话研究任务

以本文件为底稿，按表格编号逐个复核两个本地仓库。每轮先给出双方优劣、建议和验收方式，确认改进取舍后执行并更新对应条目。表中 30 项均已完成对照和取舍。第 1 至 24 项及第 26、29、30 项已完成源码与自动验收，第 25、27、28 项已归档暂缓方案。

每轮记录双方实现入口及关键用例、实际行为差异、GoDo 已覆盖的部分、可借鉴的一条具体契约、最小落地范围和验收条件。将已核实的事实、设计判断以及尚待实验的结论分别标明。涉及性能、安全或平台兼容时，注明证据覆盖范围。

先执行只读研究。改动框架源码和 public API 之前，按项目协作规则提交单项计划与验证方式。任何实现以 GoDo 的代码、Godot 宿主约束、Native AOT 要求及许可证约束为准。
