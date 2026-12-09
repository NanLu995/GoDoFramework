# 记录日志、上报错误与查看运行状态

GoDo 把日志调用和错误处理分为两层：业务代码通常通过 LogHub 记录正常流程或上报问题；Warning、Error 和 Fatal 会进入 ErrorHub 的结构化报告、Reporter 与后台队列。需要监听报告或扩展 Reporter 时再直接使用 ErrorHub。Debug 构建还会自动显示只读 Debugger，方便在游戏运行时查看框架状态。

Release 构建会裁剪开发日志，保留错误报告，并允许项目为指定模块记录排障所需的正常流程。

## 先选择正确的出口

| 情况 | 使用 |
|---|---|
| 正常进入流程、缓存命中、开发期状态变化 | `LogHub.Debug` / `LogHub.Info` |
| 可以恢复，但结果发生了降级 | `LogHub.Warn` |
| 当前操作失败 | `LogHub.Error` |
| 游戏已无法安全继续 | `LogHub.Fatal`，再由业务边界决定退出或回到安全页面 |
| 给玩家显示提示 | 游戏自己的 UI；不要直接展示控制台文本 |

`Fatal` 只是最高错误等级，不会自动退出游戏。重试、回退、返回标题页或退出进程，始终由知道业务上下文的调用方决定。

## 1. 为正常流程添加开发日志

```csharp
private static readonly LogChannel Log = LogHub.For("Game.Inventory");

Log.Info("进入主菜单流程");
Log.Debug("资源已命中缓存", context: "item=sword");
```

输出格式统一为：

```text
[模块] [等级] (可选上下文) 消息
```

上面的两次调用分别产生：

```text
[Game.Inventory] [INFO] 进入主菜单流程
[Game.Inventory] [DEBUG] (item=sword) 资源已命中缓存
```

模块名应稳定，例如 `Game.Boot`、`Game.Save`、`Game.Inventory`。`LogHub.For` 返回不分配托管对象的只读值类型，适合在一个类型中绑定一次模块名并重复使用。一次性日志仍可调用 `LogHub.Info(message, module)`。消息说明发生了什么，`context` 放槽位、资源 ID 或流程名等定位信息。不要把等级和模块再次拼进消息。

Debug 用于详细排障，Info 只用于启动完成、流程切换、场景提交等低频正常里程碑。两者都只能从 Godot 主线程调用，并带有 `Conditional("DEBUG")`：Release 构建会在调用点移除，连参数表达式也不会求值。因此不要依赖日志参数中的函数产生副作用。

### 在发布版追踪读档进度

在 Runtime 就绪后，从 Godot 主线程启用需要追踪的模块。读档开始和成功时记录里程碑，捕获异常时照常用 `Error` 记录失败。

```csharp
LogHub.SetReleaseInfoEnabled("Game.Save", true);
LogChannel saveLog = LogHub.For("Game.Save");
saveLog.ReleaseInfo("开始读档", context: "operation=continue");
```

在 `user://logs/godo_framework.log` 中查找模块与操作上下文。模块名区分大小写，开关默认关闭，并随 Runtime 停止清除。该入口在 Debug 和 Release 均写入本地文件，与错误报告共享有界队列。用于低频里程碑。构造较昂贵的消息前，可以先调用 `LogHub.IsReleaseInfoEnabled("Game.Save")`。

## 2. 上报可恢复问题

当操作可以继续，但使用了备用值或降级路径：

```csharp
LogHub.Warn(
    "音量配置缺失，已使用默认值。",
    "Game.Settings",
    context: "key=audio.master");
```

Warning 应该能回答“哪里降级、采用了什么结果”。不要把频繁出现的正常状态当作 Warning；错误风暴会淹没真正的问题。

## 3. 在功能边界处理异常

只在能够决定恢复策略的边界捕获：

```csharp
try
{
    SaveLoadResult<PlayerSave> result = saves.Load<PlayerSave>(
        SaveSlot.Create("slot-1"),
        PlayerSaveCodec.Instance);

    ApplySave(result.Value);
}
catch (SaveException exception)
{
    LogHub.Error(exception, "Game.Save", context: "slot=slot-1");
    ShowLoadFailedDialog();
}
```

同一个失败只上报一次。如果底层抛出异常并由上层统一处理，底层不要先上报再重新抛出，否则控制台、Reporter 和玩家遥测都会出现重复记录。

异常被包装时不需要丢掉上层语义：上层消息描述哪个操作失败，最内层异常描述直接原因。Godot 控制台会始终附带有界的 `Cause` 摘要，所以 Release 也能看到根因；Debug 构建还会输出完整 `ExceptionChain`。ErrorHub 只负责保真呈现，不会根据异常类型自动猜测修复方法，因此最内层异常消息应尽量写清缺少的资源、无效值或建议检查项。

无法继续启动时可以：

```csharp
catch (Exception exception)
{
    LogHub.Fatal(exception, "Game.Boot", context: "phase=initialization");
    ShowFatalStartupScreen();
}
```

这里仍由启动边界选择显示安全页面、返回标题页或退出。

## 4. 临时监听错误并显示游戏 UI

`OnError` 是原始 C# event。生命周期短于 GoDoRuntime 的 Node 必须对称解绑：

```csharp
public override void _EnterTree()
{
    ErrorHub.OnError += OnError;
}

public override void _ExitTree()
{
    ErrorHub.OnError -= OnError;
}

private void OnError(ErrorReport report)
{
    if (report.Level >= ErrorLevel.Error)
        ShowErrorToast(report.Message);
}
```

监听者应快速返回，不要修改错误系统状态，也不要在回调中再次调用 ErrorHub。某个监听者抛出异常时，ErrorHub 会隔离它并继续通知其他监听者。

面向玩家的文案通常需要本地化和隐私清理。`ErrorReport.Message` 更适合开发诊断，不应默认原样展示给玩家。

## 5. 添加自定义 Reporter

需要写文件或接入错误平台时，实现 `IErrorReporter`：

```csharp
public sealed class GameErrorReporter : IErrorReporter, IDisposable
{
    public void Report(in ErrorReport report)
    {
        // 只做快速入队；不要在这里同步写磁盘或等待网络。
    }

    public void Dispose()
    {
        // 刷新自己的有限队列并释放资源。
    }
}
```

在一次性 Boot 中注册并保留同一实例：

```csharp
_reporter = new GameErrorReporter();
ErrorHub.AddReporter(_reporter);
```

如果需要提前卸载：

```csharp
ErrorHub.RemoveReporter(_reporter);
_reporter.Dispose();
```

Reporter 在错误分发调用栈上同步执行，因此禁止 `.Wait()`、`.Result` 和同步网络请求。GoDoRuntime 关闭时会清理仍注册的 Reporter，并对实现 `IDisposable` 的实例调用 `Dispose()`。

接入远程平台前还应由游戏项目明确决定用户同意、隐私字段过滤、离线缓存、重试上限和平台合规策略；框架不会替你上传数据。

## 6. 使用运行时 Debugger

启用 `GoDoRuntime.tscn` Autoload 后，Debug 构建会自动出现紧凑状态按钮，不需要配置快捷键。

- 折叠状态只显示 FPS；出现 Warning 或 Error 时文字会按最高严重度变色，具体数量在概览中查看。鼠标或单指拖动该入口可移动位置，移动超过 8 个逻辑像素时不会误触展开。
- 点击后先看到卡片式运行概览；点击概览中的 Warning 或 Error 卡片会清空旧搜索并跳到 Console，只显示对应等级，同时保留暂停状态。也可通过左侧树状导航查看 System、Performance、Services、Events、Input、Scheduler、Audio、Scene、Resources、Pool、DataTable、UI、Procedure、可选的 ECS 结构化仪表盘和 Console 页面；独立顶层“运行链路”联合显示 Procedure、Scene 与 UI。
- 点击或轻触入口展开；入口靠近屏幕边缘时，完整面板会优先保持当前尺寸并自动移入视口，折叠后入口回到原位置。鼠标或单指拖动标题栏可移动窗口，拖动右下角“拖动调整大小 ↘”可调整整个 Debugger 尺寸；位置只在本次运行中保留，位置或尺寸不合适时点击“重置”。
- 展开时每 0.25 秒刷新当前页面；折叠时不会创建模块快照。
- Scheduler 页面除汇总指标外，还列出最多 64 条活动任务及最近 16 条结束记录，可用 Owner、存活时间和结束原因定位跨场景残留；这些记录只存在于 Debug 构建。
- 面板只读，不允许修改服务或游戏数据。
- Release 构建不会创建 Debugger，业务逻辑不能依赖它。

页面显示“未注册”表示对应服务当前不存在；“不支持 Debug 快照”表示接口已经注册，但使用的不是提供该诊断快照的框架内置实现。某个页面读取状态时发生异常，只会把该页临时替换为包含页面名、异常类型和消息的失败提示，其他页面仍可使用；后续读取成功时该页会自动恢复。遇到这三种状态时应先检查服务注册和实现类型，不要把临时诊断失败误判为整个框架停止运行。

Services 页面展示注册接口和当前实现类型的对应关系。可按接口或实现的短名称、完整类型名搜索，选择一项后会在底部显示完整的“接口 → 实现”关系。该页面只读，不会返回服务实例，也不能替换注册。

System 页面显示当前平台、Debug 构建、渲染方法和引擎运行时间，并分组列出 Godot/.NET 版本、进程架构、Locale、窗口模式与尺寸、VSync、渲染驱动和显卡信息。静态环境只在面板初始化时读取一次，动态窗口状态仅在停留于该页面时刷新；平台不支持的值显示“不可用”。

Performance 页面显示 FPS、Process/Physics 耗时，以及 Godot 引擎内存和 .NET 托管堆的最近 30 秒趋势；详情按内存、对象、渲染、2D/3D 物理和 Pipeline 分组。折线左侧是随最近样本范围变化的参照刻度，右侧彩色数值是对应折线的最新值。它只在当前页面被选中时每 0.25 秒采样，离开后停止采样。FPS 和部分监控约每秒更新一次，短时间不变属于正常现象；Pipeline 是本次运行的累计值。该页适合快速发现方向，定位具体函数仍应使用 Godot Profiler。

Events 页面顶部汇总事件类型和监听器数量。搜索框可按事件短名称或完整类型名过滤；选择一项后会显示完整类型名，并列出最多 64 个当前监听来源的回调方法、`On` / `Once` / `Bind` / `EventScope` 注册方式、Owner、优先级和已注册时长。回调与 Owner 的完整名称或 Node 路径可在 Tooltip 中查看。`Off`、`Once` 派发、Node 退出树或 `EventScope.Dispose()` 后，对应来源会立即消失。

排查某个通知时，点击“开始采集”再复现问题。事件表显示每种类型的发布次数、没有任何回调执行的发布次数，以及成功、失败的回调次数。一次发布可能触发多个回调。如果有发布但一直无回调，可以检查对应的监听注册时机。单次采集最多记录 64 种类型，状态行会提示省略的发布次数。停止、切页或折叠后可以继续查看结果，再次开始会清空结果。采集仅保留汇总计数。

Input 页面用状态卡显示当前后端、活动设备、采样序号和 Action 数量，并显示 Context 与路由修订号。Context 表区分 Base、旧 LIFO 和 Lease 所有权、Token 与当前有效性；Router 表按优先级列出 Scope 和 Binding 数量。Action 表包含值、Idle/Ongoing/Performed 状态、同窗迁移、持续时间、进度和重触发门禁；搜索过滤完整快照，最多显示前 32 个匹配项。页面只读，不记录原始逐键历史。

Audio 页面通过结构化状态区分 BGM 加载、播放、暂停、Crossfade、自然结束和停止，并给出当前已提交资源键。框架内置 AudioService 执行 Play、Crossfade 或 FadeOut 时，状态说明还显示从请求创建开始的存活时间；Stop、完成、取消或被新请求替代后立即移除。自定义 `IAudioService` 继续显示接口状态，但不要求提供这项内部诊断。SFX 卡片分别显示非空间与 3D 池的活跃、等待、已准备声部、容量，以及服务初始化以来累计的拒绝和优先级抢占次数；3D 详情还显示当前目标跟随数量与独立上限。下方显示 Master、BGM、SFX 三组线性音量。任一已准备数量低于副本实测突发预算时，应在加载流程预热对应池而不是战斗帧扩容；跟随数长期顶住上限时，应先区分短音效与持续移动声，再按目标设备实测调整预算；拒绝持续增长通常表示同资源限制或全局/跟随预算正在生效，抢占增长表示高优先级请求替换了同一池中的较低优先级声音。这项请求计时只存在于 Debug 构建。

Scene 页面用状态卡显示当前场景、节点数量、切换状态和进度，详情表显示正在加载和最近切换的资源键及结果。切换期间“当前耗时”从请求开始持续增长，成功、失败或取消后恢复为 `—`；“最近耗时”保留最近一次结果的总耗时。节点数只在停留于该页面时每秒重算一次；SceneService 未注册或自定义实现不支持 Debug 快照时，会显示明确的降级状态。这些计时字段只存在于 Debug 构建。

Resources 页面用统计卡显示活动加载、同步/异步请求、同键合并和成功/失败数量。活动请求表按资源 key 稳定排序，最多显示前 32 条，并显示从唯一底层加载操作首次请求开始的存活时间；同 Key、同类型的后续合并不会重置计时。最近请求在内存中保留 32 条，页面按最新优先显示 8 条。这里显示的是 ResourceHub 加载操作和有限历史，不代表 Godot 全局缓存、Resource 引用寿命或最终持有者，也不是永久资源日志。这些计时与历史只存在于 Debug 构建。

Pool 页面显示当前仍存活的 NodePool 类型、空闲数、活动数和空闲容量，以及所有已登记池的合计。活动租借表最多显示 64 个节点的实例身份、当前父节点、状态和租借时长，Tooltip 提供 PackedScene 与父节点路径；`Release()` 后对应节点立即移除。它只在 Debug 构建中以弱引用观察 Pool，不会替你创建、关闭或回收节点；`Dispose()` 后对应 Pool 会立刻从页面消失。活动数量持续不回落时，优先查看存活时间较长、已脱离或等待删除的条目，再检查归还路径和场景退出顺序。

安装并编译 Friflo ECS 可选集成后，**运行时 / ECS** 页面会显示 World 总数、运行中宿主、Entity 和 Archetype 汇总，宿主表列出阶段、状态与容量，System 树列出启用状态和 Query 匹配数量。页面最多显示 32 个 World 和 128 个 System，不遍历单个 Entity。性能列只读取业务已经显式调用 `host.Systems.SetMonitorPerf(true)` 后产生的数据；Debugger 不会自动开启监控，也不能暂停宿主或修改 ECS 数据。

DataTable 页面显示已发布数据集、缓存表、当前加载和累计失败数量。数据集树可以展开查看表 ID 与实际缓存类型，加载中数据集在原有详情列显示表级进度、运行时目录和从加载开始计算的存活时间；成功、失败或取消后存活文本立即消失。最近结果记录加载成功、取消、失败与卸载。页面最多显示 32 个数据集和 64 张表，最近结果保留 16 条并显示最新 8 条。状态版本未变化时，页面只原地更新已显示顶层加载行，不重新采集快照、不重建树，也不遍历表子项。这些诊断只存在于 Debug 构建，不会让 Release 持有额外起点、Tree 元数据或历史。

UI 页面显示 Scene 与 Overlay 界面数量、View 和 Modal 的栈深度，以及当前显示层级最高的界面。列表按栈顶优先显示每个受管理节点、打开时的资源 Key 和显示/隐藏状态；未完成异步打开请求逐条显示层、UiId 或 Direct、资源、阶段、`configure` 来源类型和存活时间。实例委托显示目标类型，静态委托标为静态，未提供 `configure` 时显示未知；Tooltip 提供完整来源。请求明细最多 64 条但状态保留真实总数，成功、失败或取消后立即消失，不记录调用栈和请求历史。UiService 未注册、自定义实现不支持快照或业务绕过服务直接释放节点时，页面会给出明确状态。这些诊断只存在于 Debug 构建。

Procedure 页面显示当前流程、进入或退出阶段、待处理请求及被首请求仲裁拒绝的目标，详情保留上一个流程、最近成功和最近一次失败。进入或退出期间“当前耗时”从本次切换开始持续增长，并发拒绝不会重置它；切换结束后恢复为 `—`，“最近耗时”保留本次总耗时。独立顶层“运行链路”把 Procedure、Scene 与 UI 的关键状态放在同一视图，适合排查“流程已切换但场景或界面没有到位”。它是 Debugger 自身的只读联合视图，不是 Runtime Service。失败摘要包含结构化阶段，只保存有限文本且不持有异常对象；这些诊断状态不会进入 Release。

控制台把 Debug、Info、Warning、Error 和 Fatal 按时间顺序显示为一条连续日志流，不添加“最近警告 / 错误”等分区标题。顶部使用带数量的 All、Debug、Info、Warning 和 Error 标签。默认显示 All；点击某个等级可立即只看该等级，继续点击其他等级可组合筛选，点击 All 恢复全部。Warning 日志整行显示为黄色，Error/Fatal 整行显示为红色。搜索会扫描完整内存历史；结果超过一页时，使用“上一页 / 下一页”翻页，或点击右侧独立的“最新日志”直接返回最后一页并滚到底部。位于最新页且未暂停时，新日志会自动跟随到底部；手动向上滚动会停止跟随并启用“最新日志”，手动滚到底部或点击该按钮后恢复跟随。暂停后停止自动刷新和滚动。“复制”仅复制当前筛选、搜索和分页下正在显示的纯文本。搜索框只在点击后占用输入焦点，提交搜索或离开控制台后会释放焦点。分页状态旁的日志文件名可以点击，Windows 会在资源管理器中定位并选中文件；文件按钮与翻页按钮保持相同高度，悬停文件名可查看完整路径、写入状态、已刷新大小、累计丢弃数和失败原因。

控制台页面只保留有限的最近记录：LogHub 使用 1000 条环形历史，ErrorHub 摘要容量为 16；错误摘要包含上下文和有界根因，两者都可搜索，但不持有原始异常或完整堆栈。筛选和搜索扫描两类历史，按时间合并后每页最多显示 100 条匹配记录。连续相同日志会聚合为带首次/最后时间的 `×次数` 条目；Godot 输出窗口每秒最多接收 100 条 LogHub 文本，被抑制的文本仍保留在 Debugger 历史中。它是快速观察工具，不是完整日志存档或性能分析器。

## 查看跨会话滚动日志

GoDoRuntime 会优先把日志写到 `user://logs/godo_framework.log`，并在每次进程启动时先按 UTC 归档时间保存上次运行的主文件。如果该文件已被另一个运行实例占用，新实例会自动改写到 `godo_framework.<进程号>.log`，Debugger 中的文件按钮也会指向这个实际文件。单个文件达到 2 MiB 后滚动，最多保留四个历史文件；归档文件使用 `godo_framework.20260910T143012.1234567Z.log` 形式，进程专属日志的历史文件会保留相同进程号。Debug 构建还记录开发期 Debug 和 Info。两种构建均保留 Warning、Error、Fatal 和已启用模块的 ReleaseInfo。带异常的记录会保存根因摘要和完整异常链，便于离线排障；文件可能包含本机路径等技术信息，上传前应执行隐私审查。

磁盘写入在有界后台队列中完成，不阻塞错误分发。空闲后约 0.25 秒刷新；持续产生日志时，最迟约 1 秒或累计 64 条刷新一次。队列满时会丢弃并汇总提示；目录不可创建或磁盘不可写时，本次运行会停用文件日志并在控制台提示一次。其他工具可以在游戏运行时只读打开日志文件。当前完成的是 Windows 基线，移动端应用沙盒和退出刷新仍需真机验证。

## 后台线程与错误风暴

LogHub 的 Debug / Info 仅允许主线程。LogHub 的 Warn / Error / Fatal 与直接调用 ErrorHub 一样可以从后台线程调用，但报告会先进入最多 1024 条的有界队列，再由 GoDoRuntime 每帧最多分发 256 条；监听者与 Reporter 仍在主线程运行。

游戏退出时，ErrorHub 会先停止接收新报告，再分发已进入队列的记录，最后释放 Reporter。退出前仍要确保留存的业务诊断，应在停止 Runtime 前上报。关闭后到下次启动期间，迟到的 Fatal 仍写入标准错误流，其他报告会丢弃。等新的 Runtime 启动后再添加 Reporter。

这个后台队列只在 GoDoRuntime 已进入场景树并记录主线程后生效。初始化之前调用 ErrorHub 会在调用线程同步分发，不提供启动前的后台线程安全保证；启动任务应等 Runtime 就绪后再上报，或先保存失败结果并回到主线程处理。

队列满时报告会被丢弃，并在主线程汇总为 Warning。后台 Fatal 还会同步写入降级控制台。遇到大量重复错误时，应修复或限流源头，不能把 ErrorHub 当作无限队列。

## 常见错误

- 发布版需要正常流程信息时，启用对应模块的 `ReleaseInfo` 并查看本地滚动文件。失败使用 Warn、Error、Fatal 或 ErrorHub。
- 玩家提示暴露技术细节：不要直接展示异常消息，改为本地化的业务提示。
- 同一异常出现多次：检查是否在多个调用层先上报再抛出。
- 切换场景后回调仍触发：短生命周期对象忘记解绑 `OnError`。
- 上报错误时游戏卡顿：Reporter 在同步写文件、等待锁或请求网络。
- `Fatal` 后游戏仍运行：Fatal 不负责退出，业务边界必须显式采取行动。
- Debugger 在导出版本消失：Release 默认不创建它，这是设计行为。
- 页面显示“未注册”或“不支持 Debug 快照”：前者检查服务是否完成注册，后者确认是否替换成了自定义实现；这不是同一种故障。
- 单个页面显示读取失败：根据提示中的异常类型和消息修复该模块或快照读取；无需重启 Debugger，下一次读取成功后会自动恢复。

精确接口可查询 <xref:GoDo.LogHub>、<xref:GoDo.LogChannel>、<xref:GoDo.ErrorHub>、<xref:GoDo.ErrorReport>、<xref:GoDo.ErrorLevel> 和 <xref:GoDo.IErrorReporter>。

## 能力全景图

<div class="godo-capability-list">
<section><h4>按通道记录日志</h4><p>可绑定稳定通道，或直接选择 Debug/Info/Warn/Error/Fatal。</p><pre class="godo-capability-call"><code>LogChannel log = LogHub.For("Game.Combat");
LogHub.Info("Battle started", "Game.Combat");
LogHub.Error(exception, "Game.Combat", context);</code></pre></section>
<section><h4>报告可处理错误与致命错误</h4><p>Fatal 只表达等级，不替业务退出游戏。</p><pre class="godo-capability-call"><code>ErrorHub.Warn(message, source, context);
ErrorHub.Report(exception, source, context);
ErrorHub.Fatal(exception, source, context);</code></pre></section>
<section><h4>订阅错误与扩展 Reporter</h4><p>短生命周期监听要对称解绑；Reporter 不阻塞主线程。</p><pre class="godo-capability-call"><code>ErrorHub.OnError += OnError;
ErrorHub.AddReporter(reporter);
ErrorHub.RemoveReporter(reporter);</code></pre></section>
<section><h4>过滤最低错误等级</h4><p>调整全局派发门槛，不替代模块日志等级。</p><pre class="godo-capability-call"><code>ErrorHub.MinLevel = ErrorLevel.Warning;</code></pre></section>
</div>
