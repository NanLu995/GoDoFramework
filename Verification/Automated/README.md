# 自动回归验证

`run_all.py` 会先执行 `dotnet build`，再依次启动全部独立 Godot Headless 回归场景。每个场景使用独立进程和退出码，单项失败后仍继续执行剩余场景，最后返回整体结果。

编辑器扩展回归会在系统临时目录创建隔离项目，只复制验证所需的框架、工程配置、回归脚本和 Fixture，不复制工作区 `.godot/` 与用户编辑器布局。隔离项目会单独执行 Debug 构建，并仅在临时 `project.godot` 中将 Phantom Camera 更新器设为关闭，避免回归依赖网络；插件本身仍保持启用。无论通过或失败，临时项目都会自动清理，工作区配置不会被修改。

`Verification/Package/verify_core_package.py` 则在系统临时目录创建干净的 Godot C# 项目，只复制 `addons/godo_framework/`，验证核心包不依赖 GUIDE、Phantom Camera 或任何 `godo_*` 适配包：

```powershell
python Verification/Package/verify_core_package.py --godot $env:GODOT_PATH
```

默认无论通过或失败都会清理临时项目；排查时添加 `--keep`，失败后会输出保留目录。

## 独立 Core 回归

只需 .NET 10 SDK 即可运行以下命令。探针直接编译整个 `Core` 目录并检查它的程序集依赖，验证 StateMachine、Resources、Scheduler、诊断、事件、Input、Settings、Save 和 Audio 的纯逻辑。失败时退出码为非零。`Core Verification` 的核心组会在下载 Godot 前运行 Debug 和 Release 探针。

```powershell
dotnet run --project Verification/.CoreProbe/CoreProbe.csproj -c Release
```

## Godot 回归

```powershell
python Verification/Automated/run_all.py --godot $env:GODOT_PATH
```

隔离项目复制规则可独立验证：

```powershell
python Verification/Automated/test_run_all.py
```

也可以设置环境变量后省略参数：

```powershell
$env:GODOT_PATH = "<Godot Mono Console 可执行文件>"
python Verification/Automated/run_all.py
```

引擎升级后先检查 csproj、CI、编辑器最低版本与文档是否一致：

```powershell
python Tools/update_godot_version.py --check
```

验证按 suite 分组：

- `--suite core`：只运行干净 Core 包验证，不需要任何可选插件。
- `--suite guide`：运行 GUIDE 集成验证，只要求 GUIDE / G.U.I.D.E-CSharp。
- `--suite phantom`：运行 Phantom 集成验证，只要求 Phantom Camera。
- `--suite friflo`：运行 Friflo ECS 宿主生命周期验证，只要求 Friflo.Engine.ECS。
- `--suite demo`：运行 Demo3D 集成验证，需要 GUIDE / G.U.I.D.E-CSharp、Phantom Camera 与 Friflo ECS。
- `--suite all`：先验证 Core 包，再构建当前工作区并运行核心回归；已安装的可选依赖追加对应验证，缺少的套件会明确标记为跳过。

`GoDoFramework.csproj` 导入随 addon 分发的 `GoDo.props`，默认根据已安装依赖编译各适配包。GUIDE 单开时可运行 Demo3D 输入 Profile 回归，Friflo 单开时可构建群体基准，Phantom 专用的播放器和相机脚本随对应集成编译。完整 Demo3D 场景仍使用三项集成。Release 与 ExportRelease 程序集剔除 `Verification` 和基准源码，场景回归使用 Debug。可用下面的参数显式验证无集成分支：

`GoDoCsprojManagerRegression.gd` 在 `user://` 临时目录验证普通单项目的精确规则补齐、非覆盖备份、幂等复查、按已安装模块生成，以及多个项目、中央包管理、非 Godot SDK 和用户自定义同名规则的只读边界；不会修改仓库根 `.csproj`。

```powershell
dotnet build GoDoFramework.csproj -c CoreVerification -p:GoDoIncludeGuideInput=false -p:GoDoIncludePhantomCamera=false -p:GoDoIncludeFrifloEcs=false
```

必须使用独立的 `CoreVerification` 配置并直接构建 `.csproj`。不要用上述强制禁用参数构建默认 Debug：它会覆盖 Godot 编辑器当前加载的 Debug 程序集，导致已安装的 GUIDE / Phantom C# 插件脚本暂时无法实例化，直到重新执行默认 Debug 构建。

GitHub Actions 的 `Core Verification` 工作流从 `GoDoFramework.csproj` 读取 Godot Mono 版本，分别验证无集成、仅 GUIDE、仅 Phantom Camera、仅 Friflo ECS、全部集成五种配置。每组独立检出并显式传入三个 `GoDoInclude*` 属性。核心组仍用 `CoreVerification` 配置和 `--suite core` 验证干净包；集成组在各自的 CI 检出中安装所需的固定版本插件，用 Debug 构建并导入资源。

单集成组使用 `--runtime-only` 直接运行具名集成套件，依赖缺失时失败。全开组运行一次完整编辑器扩展检查，并逐一运行三个集成套件及 `demo`。相关变更推送到 `master` 或提交 PR 时会触发工作流，也可以在 Actions 页面手动运行。

`SchedulerCoreRegression` 使用人工时间推进验证三种时钟、Process/Physics、重复/取消/暂停、异常隔离、DelayAsync、跨线程 Token 取消与 Shutdown，并通过真实 SceneTree 验证 Owner 入树约束、绑定清理和退出树自动取消；Debug 构建另验证只读快照。该场景不进行真实等待，也不依赖 Scheduler 已接入 GoDoRuntime。

`SchedulerRuntimeRegression` 使用 Autoload 注册的 `ISchedulerService` 验证真实 Process/Physics 采样、TimeScale、SceneTree 暂停、Owner 退出与服务退出清理。事件等待另验证载荷、同帧事件与超时的两种先后顺序、非法超时、预取消、后台取消、Owner 退树和 Runtime 关闭。Debug 额外检查结算后的监听和任务数量。该场景包含短暂真实等待，外层 runner 超时仍是最终卡死保护。

该场景通过 `ScenePauseController` 进入实际暂停，验证暂停前后游戏时钟和真实时钟的差异，以及安装幂等、Owner 退树、主线程限制、控制器退出还原原状态和旧令牌失效。`Demo3DFlowRegression` 另验证菜单和调试面板的重叠暂停、重复释放与已有暂停的恢复。

`GoDoRuntimeLifecycleRegression` 验证正常启动、装配前拒绝存档与迁移接口冲突、共享就绪与关闭、等待者单独取消、就绪前关闭、未观察任务异常诊断、关闭顺序、Procedure 取消回调失败后的清理，以及早期核心初始化、节点配置错误和服务注册后 UI 挂载失败的回滚。另验证直接退树兜底。测试会输出预期的注入异常，最终以 11/11 和进程退出码判断结果。

已经完成编译时可使用 `--skip-build` 跳过集成工作区构建。每个场景默认超时 60 秒，可通过 `--timeout` 调整。

SaveService runner 会在 `user://saves/` 创建随机 `godo-regression-*` 槽位，并在最外层 `finally` 清理；其他 runner 不写外部数据。InputService 与 InputRuntime runner 使用内存假后端；GuideInputBackend runner 使用仓库内 Fixture；Demo3DInputProfile runner 验证 Demo3D 的真实 Profile、WASD、鼠标视角缩放、跳跃与 Result Context 隔离。输入回归不读取真实设备或写入改键配置。验证目录不进入框架发布 ZIP。
