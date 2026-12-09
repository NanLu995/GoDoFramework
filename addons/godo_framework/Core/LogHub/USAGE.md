# LogHub 使用指南

## 定位与边界

LogHub 是业务代码的统一日志调用入口：

- `Debug` / `Info` 记录仅供开发诊断的正常流程，例如流程进入、关键状态变化与资源命中。
- `ReleaseInfo` 为显式启用的模块保留低频正常流程记录，便于排查发布版的启动、读档或场景切换问题。
- `Warn` / `Error` / `Fatal` 直接复用 ErrorHub 的结构化报告、Reporter 和后台队列，不建立第二套错误管线。

它不是玩家提示系统；玩家可见消息仍应由业务 UI 提供。

## 上手

```csharp
private static readonly LogChannel Log = LogHub.For("Gameplay");

Log.Debug("点击次数已更新", context: "score=3");
Log.Info("进入主菜单流程");
Log.Warn("配置缺失，已使用默认值", context: "key=audio.master");
```

`LogChannel` 是只保存模块字符串引用的只读值类型。推荐在类型中创建一个 `static readonly` 通道，避免每次调用重复填写模块名；创建通道和调用日志都不会为模块复制字符串。

一次性调用可以继续使用现有静态入口：

```csharp
LogHub.Info("进入主菜单流程", "Procedure");
LogHub.Error(exception, "Save", context: "slot=slot-1");
```

控制台格式统一为：

```text
[模块] [等级] (可选上下文) 消息
```

## 等级选择

| 等级 | 用途 | Release |
|---|---|---|
| `Debug` | 详细过程、缓存命中、排障细节 | 调用点移除 |
| `Info` | 启动完成、流程切换、场景提交等低频正常里程碑 | 调用点移除 |
| `Warning` | 当前操作可继续，但发生降级或使用备用结果 | 保留 |
| `Error` | 当前操作失败 | 保留 |
| `Fatal` | 无法安全继续的最高严重等级；不会自动退出 | 保留 |

Debug 与 Info 使用相同的输出端，但保留不同等级是为了在 Debugger 中把低频正常里程碑与详细排障信息分开筛选。不要用 Info 记录每帧或高频细节。

## Public API

| API | 用途 |
|---|---|
| `For(module)` | 创建绑定固定模块名的 `LogChannel` |
| `Debug(message, module, context)` | 开发期细节诊断 |
| `Info(message, module, context)` | 开发期低频正常流程里程碑 |
| `SetReleaseInfoEnabled(module, enabled)` | 开启或关闭当前运行时的指定模块 |
| `IsReleaseInfoEnabled(module)` | 查询模块是否启用且文件写入器已接入 |
| `ReleaseInfo(message, module, context)` / `LogChannel.ReleaseInfo(message, context)` | 将指定模块的低频信息写入本地滚动文件 |
| `Warn(message, module, context)` | 委托 ErrorHub 上报 Warning |
| `Error(message/exception, module, context)` | 委托 ErrorHub 上报 Error |
| `Fatal(message/exception, module, context)` | 委托 ErrorHub 上报 Fatal |

- `For` 的 `module` 不得为空或全空白，否则抛出 `ArgumentException`；不要调用默认构造的 `LogChannel`。
- 消息与模块不得为空或全空白；异常重载的 `exception` 不得为 null。
- Debug / Info 只能在 Godot 主线程调用，并带 `Conditional("DEBUG")`；Release / ExportRelease 会在调用点移除，参数表达式不会求值。
- `ReleaseInfo` 及其设置、查询 API 只能在 Godot 主线程调用。模块名区分大小写，默认关闭，Runtime 停止时重置。Debug 和 Release 都只把这类记录送入本地文件队列。`ReleaseInfo` 的参数照常求值，准备昂贵消息前可先调用 `IsReleaseInfoEnabled`。
- Warn / Error / Fatal 遵循 ErrorHub 线程语义：主线程立即分发，后台线程进入有界队列，并在 Release 中保留。
- Debug 构建同时写入 Godot 控制台、Debugger 内存历史和本地滚动文件；不上传远程端。
- Debug 构建会用预分配的 1000 条环形缓冲保留最近日志，写满后覆盖最早条目；连续且等级、模块、上下文、消息完全相同的日志聚合为一个条目并记录重复次数、首次时间与最后时间。Release 不保留日志历史。
- Godot 控制台每秒最多输出 100 条 LogHub 记录；重复日志只在第 1、2、4、8……次输出。被抑制的控制台文本仍完整计入 Debugger 内存历史，窗口轮换或退出时输出抑制数量摘要。
- Debugger 搜索与筛选会扫描全部 1000 条聚合历史，每页最多渲染 100 条普通日志。

## 与 ErrorHub 的分工

| 场景 | 使用 |
|---|---|
| 正常流程、开发诊断 | `LogHub.Debug` / `LogHub.Info` |
| 发布版中需要追溯的低频正常流程 | `LogHub.ReleaseInfo`，先开启对应模块 |
| 业务代码上报降级、失败或 Fatal | `LogHub.Warn` / `LogHub.Error` / `LogHub.Fatal` |
| 注册 Reporter、监听结构化报告、设置最低等级 | `ErrorHub` |

LogHub 的 Warning、Error 与 Fatal 只是便捷入口，产生的仍是同一份 `ErrorReport`。不要在 LogHub 上报后再次调用 ErrorHub，否则会形成重复报告。

## 滚动文件日志

- GoDoRuntime 优先写入 `user://logs/godo_framework.log`；每次进程启动会先按归档时间保存上次运行的主文件。主文件已被另一个进程占用时，自动回退到 `godo_framework.<进程号>.log`，不会停用文件日志。
- 单个文件达到 2 MiB 后滚动，最多保留 4 个带 UTC 归档时间的历史文件；主文件使用 `godo_framework.20260910T143012.1234567Z.log` 等名称，进程专属文件使用 `godo_framework.<进程号>.20260910T143012.1234567Z.log` 等名称。
- Debug 构建记录开发期 Debug/Info。Debug 和 Release 都记录 ErrorHub 的 Warning/Error/Fatal，并写入显式启用模块的 `ReleaseInfo`。这些信息与错误共享有界队列，队列满时可能丢弃。
- 带异常的 ErrorHub 记录会写入有界 `Cause` 根因摘要和完整 `Exception` 链；即使 Release 控制台省略完整堆栈，本地文件仍可用于离线定位。日志可能包含本机路径等技术信息，上传前应执行隐私审查。
- 主线程只向最大 2048 条的有界队列非阻塞入队，实际目录创建、写入和轮转由单一后台线程完成。
- 后台线程在空闲后约 0.25 秒刷新；持续刷屏时最迟约 1 秒或累计 64 条刷新一次，使运行中的日志文件保持可读，同时避免每条日志都触发刷新。
- 队列满时丢弃并在主线程汇总 Warning；文件目录不可创建或磁盘写入失败时，本次运行停用文件日志并只提示一次。
- 退出时最多等待后台线程 2 秒刷新。单个日志文件只允许一个写入者，其他工具可以只读打开。
- 当前只完成 Windows 基线验证；其他平台需要确认 `user://` 全局路径、应用沙盒和退出刷新行为。

## 自动回归验证

GoDoRuntime 将 LogHub 输出接入 Godot 控制台。独立的 .NET 探针使用标准输出。

`Verification/Automated/LogHubRegression.tscn` 验证 Debug、Info 的统一格式、模块绑定、Warning/Error/Fatal 委托、空参数拒绝、主线程控制台输出路径、连续重复聚合、环形历史、文件异常链、文件轮转、运行中刷新、退出刷新、状态快照、队列满和目录不可写降级。

```powershell
& $env:GODOT_PATH --headless --path . Verification/Automated/LogHubRegression.tscn
```

## 验证状态

- 已通过 Debug 与 ExportRelease 的 `dotnet build`。
- 已在 Windows Godot Debug 运行时手动验证控制台输出、Debugger 最近日志展示，以及主场景切换后的持续可见性。
- `LogHubRegression` 在 Debug 通过 14 项，在 Windows 托管 ExportRelease 通过 12 项。新增用例验证成功与失败读档的本地追踪、按模块开关、停止后重置及 Release 中普通 Info 参数裁剪。队列压力用例通过新入口验证满载丢弃计数。

## 常见误用

| 应该 | 避免 |
|---|---|
| 用 Debug / Info 记录正常开发诊断 | 用 Debug / Info 记录异常或失败 |
| 用绑定稳定模块名的 LogChannel 减少重复参数 | 把所有日志都归入无意义的 General 模块 |
| 用 Warn / Error / Fatal 记录 Release 仍需可见的问题 | 依赖 Debug / Info 记录线上失败 |
| 一个失败只通过 LogHub 或 ErrorHub 上报一次 | 先 LogHub.Error 再 ErrorHub.Report |
