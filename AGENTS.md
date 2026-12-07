# AGENTS.md — Godot C# 项目协作规则

> 本文件供 AI 使用。修改后需重启 Codex 会话才会作为启动规则生效。

## 项目与文档路由

- 引擎：Godot 4.7.2，C# / .NET 10；Android 构建目标为 .NET 10。框架根命名空间：`GoDo`。
- 目标平台待定，不自行假设平台特性。
- `Docs/README.md`：内部文档总入口与权威边界；不确定读取顺序时先读。
- `Docs/00_项目/当前开发.md`、`路线图.md` 与 `模块状态.md`：当前目标、未来顺序和成熟阶段；新增模块或调整顺序前读取。
- `Docs/01_架构/架构基线.md`：当前架构事实与依赖；修改 `addons/godo_framework/` 前读取。
- 模块 `USAGE.md`：API、失败语义、生命周期、性能和验证细节；处理对应模块时读取。
- `Docs/03_工作流/游戏项目协作指南.md`、`游戏项目结构.md` 与 `操作手册/`：使用框架制作游戏或新增业务流程/UI/存档时读取。
- `Docs/03_工作流/Godot问题记录.md`：项目实际遇到的 Godot/C# 坑位，按需读取。
- `Docs/03_工作流/本地AI协作.md`：本地 AI 的只读边界、调用策略与回退流程；使用 `local_ai_worker` 前读取。
- 文档与代码冲突时，以源码和工程配置为准，同时指出并修正文档，不静默沿用旧描述。
- 常规搜索排除 `.godot/`、`bin/`、`obj/`、`*.Generated.cs` 和离线文档目录，不修改生成内容。

## 框架入口

- 新项目的唯一框架 Autoload 名为 `GoDoRuntime`，路径为 `addons/godo_framework/Bootstrap/GoDoRuntime.tscn`。旧 `Core/GoDoRuntime.tscn` 继续服务已安装项目，同一项目只注册一个入口。`GoDoRuntime.cs` 负责框架初始化、服务注册与退出清理。
- 业务场景和测试场景不得重复初始化框架；`TestScene.tscn` 仅用于验证。
- 新增长期服务前，先在 `Docs/00_项目/路线图.md` 确认优先级，并在 `Docs/01_架构/架构基线.md` 或独立设计文档中确认依赖和顺序，再接入 GoDoRuntime。
- 不自动修改其他项目的 Autoload；未来由 EditorPlugin 提供显式安装能力。

## 工作方式

- 每次只做一件具体的事。需求包含多个改动时，先列步骤，等我确认再修改；长任务先拆步骤执行，不要一次性堆完。
- 改动前先说明思路和影响，优先最小改动，不大段重写无关代码。
- 修改已有文件时，优先说明改动点并给出增量修改内容，不整份重新粘贴未改动的代码或场景内容。
- 涉及 `.tscn` 或节点树时，修改前说明场景树变化。
- 不确定 Godot API 时明确说明，不凭记忆编造名称或签名；依次检查项目现有实现、与 `GoDoFramework.csproj` 版本匹配的 Godot 官方文档，最后以编译器反馈为准。
- 工作区可能已有我的修改；必须保留并避开无关改动，无法避开时先说明。

### 本地 AI 辅助

- 本地 AI 只用于多文件扫描、较长 Diff 二次审查和长日志归纳；单文件或范围明确的简单任务由 Codex 直接处理，避免额外上下文和等待。
- Codex 只调用 `local_ai_worker` 暴露的只读工具，不把架构、兼容性、生命周期契约、实现、测试结论或交付判断委托给本地模型。
- Worker 在推理前执行无生成 Token 的本机服务预检。服务关闭、超时、模型不匹配、输出不符合 Schema 或证据无效时，Codex 不在同一任务内重复调用，立即自行完成工作。
- 本地 AI 的结论必须由 Codex 按文件和行号复核；复核时优先读取证据附近片段，不重复全量扫描。
- 本地助手不可用不得阻塞 Codex 启动或任务执行，也不要求用户直接与本地模型交互。

### 源码集中迭代模式

- 仅在我明确要求“先专注源码”“文档后补”或等价表述时启用；未明确启用时继续遵循“测试与交付”的完整文档要求。
- 模式启用期间，暂缓修改 Markdown、`USAGE.md`、`Docs/**`、`PublicDocs/coverage.json`、翻译哈希和导航，也不运行 DocFX；这些属于后置文档债务，在 API 稳定、准备发布、准备提交或我明确结束该模式时一次性复核补齐。
- public API 仍必须同步编写准确 XML 注释；源码、测试和必要资源 fixture 不因文档后置而降低契约与失败语义要求。
- 小步编辑默认只运行 Debug 编译；一个完整行为改动完成后运行对应模块的目标回归；Release 编译、全量回归、API Reference、文档站和编辑器人工验收集中到功能批次或里程碑收尾，除非风险要求提前执行。
- 只有新增或重命名 `[GlobalClass]`、Godot Resource、`.tscn`、导入器或编辑器注册信息时才启动 Godot Editor 扫描；普通 C# API 与内部实现改动不重复扫描编辑器。
- 搜索、diff 和测试只覆盖当前模块及直接依赖，避免重复全仓 `status`、全量 diff、全量测试和无差别检索；已有不相关工作区改动只保留并避开。
- 已完成的 GF/Oops 等外部对比不重复联网查询；只有本地源码和现有设计无法确认 API、引擎行为或新的设计取舍时再查官方资料。
- 中间步骤不因无行为变化的内部整理重复运行同一回归；合并相邻源码修改后统一验证，同时不得用“节省 Token”为由省略能发现本次回归的最低必要测试。

## C# 与 Godot 规则

- 类/方法 PascalCase，私有字段 `_camelCase`，常量 PascalCase；public API 必须提供面向 API 文档读者的 XML 注释，准确说明用途、参数、返回值、失败/异常与关键生命周期约束，不能只复述成员名称。
- 类名、方法名、字段名、事件名、资源键、场景名和目录名优先使用计算机/工程语义，少用口语化自然语言；命名应表达类型、职责、生命周期或数据含义，例如 `ProcedureContext`、`SaveSlot`、`ResourceKey`，避免 `DoSomething`、`HandleStuff`、`GameThing`、`Shell` 这类含义松散或需要上下文猜测的名称。
- 缩写命名遵循可读性与项目一致性原则：业界高度通用、具有独立语义且辨识度明确的短缩写保留全大写，如 `UI`、`HUD`、`AI`、`NPC`、`HP`、`MP`、`FPS`、`BGM`、`SFX`；已在 .NET/C# 生态中普遍按普通单词书写的技术术语遵循主流 C# 命名形式，如 `Http`、`Json`、`Uri`、`Guid`。同一术语在项目中必须保持唯一写法，禁止 `UI` / `Ui`、`Http` / `HTTP` 等形式混用。
- `Hub`、`Service`、`Controller`、`Adapter`、`Factory`、`Codec`、`Operation`、`Status` 等后缀只在职责与生命周期确实匹配时使用；不要为听起来像框架而套后缀。
- 重命名 public API、信号、资源键、场景名或目录名属于兼容性改动，必须先说明影响、迁移范围和验证方式，等待明确确认后再改。
- 节点引用优先使用 `[Export]`；必须查找时用 `GetNodeOrNull<T>()` 并处理缺失，不硬编码脆弱路径。
- 异步优先 Godot 信号/协程（`await ToSignal(...)`）；未明确要求时不使用 `Task.Run` 操作 Godot 对象。
- `QueueFree()` 后不要继续访问节点；不确定释放时序时先询问。

### Godot 4.x Signal

- 优先使用 C# 事件风格：`source.HealthChanged += OnHealthChanged`，触发用 `EmitSignal(SignalName.HealthChanged, value)`。
- 需要 Callable 时使用 `Connect(SignalName.X, Callable.From(...))`；禁止 Godot 3 的 `Connect("signal", this, "Method")`。
- 生命周期不同或信号源更长寿时，在 `_EnterTree()` / `_Ready()` 订阅，并在 `_ExitTree()` 对称取消；取消前确认 Godot 对象仍有效。
- 已有 `EventChannel.Bind` 等自动生命周期机制时优先使用，不重复手动解绑。
- 不用匿名 lambda 订阅需要解绑的信号；使用 `OnXxx` 具名方法。
- 内置信号名不确定时先查项目与当前版本的 Godot 官方文档。

### 高频路径

- `_Process` / `_PhysicsProcess` 中不每帧创建大数组、List 或拼接字符串，不使用 LINQ 热查询。
- 不在每帧路径调用 `GetNode` / `FindChild`，引用在初始化阶段缓存。
- 新增任何逐帧调用前，必须先说明为什么信号、事件、Godot 原生层级传播或更低频更新不能满足需求；优先选择满足行为要求的最低更新频率，不默认绑定渲染帧率。
- 逐帧能力必须有明确的工作量上限或预算，并在无活动对象时关闭对应 Process/PhysicsProcess；不得让潜在无界业务集合进入每帧遍历。
- 逐帧热路径必须验证托管分配和不同规模下的耗时，至少覆盖正常规模与配置上限；没有基准证据时不得声称性能影响可忽略，也不得把该接口标为稳定基线。
- 高频创建销毁的节点优先评估对象池；未要求对象池时先做简单版本，可提示后续优化。

## 禁止事项

- 不修改 `.csproj`、`project.godot`、`export_presets.cfg`，除非我明确要求。
- 不删除、重命名或改变现有 public API / 信号语义，除非我明确同意。
- 不引入 NuGet 包，除非先询问。
- 第三方插件目录及其源码默认只读，不直接修改；集成、兼容与修复应放在 GoDoFramework 自有适配层、配置或独立扩展中。确需修改第三方源码时，必须先说明原因、升级影响与维护成本，并获得明确确认。
- 不自动执行 git commit / push。
- 执行 git commit 时，遵循 Conventional Commits(约定式提交) 规范，类型用英文，范围都可，描述、脚注默认使用简体中文；用户指定其他语言时按其要求执行。

## 框架边界

- `GoDo.*` 只提供跨游戏机制，不包含角色、血量、子弹、关卡规则等玩法概念；业务代码不放入 `GoDo.*`。
- Core 模块不通过 Services 或直接引用横向耦合；遵循 `Docs/01_架构/架构基线.md` 使用 EventChannel。ErrorHub 是明确例外——因其承担全局错误上报职责，需被各层直接访问，不走 EventChannel 这层间接层；除 ErrorHub 外不再新增同类例外。
- Services 只供业务层访问长期服务，不是框架内部依赖捷径。
- 新增模块/API 前先检查现有事件、日志、错误、资源和对象池能力，避免重复实现。
- 设计框架功能前必须先说明性能、鲁棒性与稳定性取舍：是否处于高频路径、是否产生额外分配、失败是否可见、生命周期是否可清理、跨平台/Debug 与 Release 行为是否一致；没有验证证据时不要把接口标为稳定基线。
- Scene、Audio、UI、Config 等加载 Godot Resource 时统一使用 ResourceHub。
- ResourceHub API 使用 `ResourceKey` 与 `T : Resource`；失败抛 `ResourceLoadException`，不返回 null、不重复上报后再抛出，也不维护第二套缓存或引用计数。
- 远程下载、PCK/DLC、热更新、目录加载和高级缓存属于未来独立扩展。

### Native AOT 与 Trimming

- 所有由游戏导出物加载的框架运行时代码必须兼容 Native AOT 和 Trimming；编辑器专用模块必须与运行时模块形成明确的编译边界。
- 框架公共 API 不得迫使消费项目使用 `NoWarn`、宽泛 root 或无依据的 suppression 才能通过 AOT 发布。
- 运行时序列化必须使用源生成元数据，或由调用方显式提供 `JsonTypeInfo`/`JsonSerializerContext`；不得隐式回退到反射式序列化。
- 框架提供基于 `Type`、泛型参数或反射的 API 时，必须传播准确的 `DynamicallyAccessedMembers` 要求，不能依赖普通静态引用保留反射元数据。
- 禁止运行时代码生成、动态托管程序集加载、程序集扫描式插件发现和依赖未知运行时类型的动态泛型实例化。
- 自有运行时项目启用 `IsAotCompatible` 或等效分析器；新增或升级依赖时检查直接与传递依赖，并以目标 RID 的 Native AOT publish 作为最终证据。
- `IL2xxx`、`IL3xxx`、`RequiresDynamicCode` 和 `RequiresUnreferencedCode` 警告必须在框架内部解决，不得转嫁给消费项目。
- `TrimmerRootAssembly`、linker descriptor、`DynamicDependency` 和 `UnconditionalSuppressMessage` 只能用于有测试证明的最小边界，并记录依据。
- 每次涉及反射、序列化、泛型工厂或原生互操作的修改，都必须运行相关测试，并按当前任务实际目标平台执行对应 RID 的 Native AOT 发布验证；不为未纳入本次目标的平台强行执行交叉发布。项目当前主要面向 Windows，未明确指定其他平台时默认验证 Windows（通常为 `win-x64`）；只有任务明确涉及 iOS 时，最终结果才以 macOS/Xcode 实际导出为准。

## 测试与交付

- 每个独立模块必须有 `USAGE.md`，说明定位、适用/非适用场景、上手、public API、失败语义、生命周期/线程、性能与误用。
- public API、失败语义、生命周期或依赖变化时同步更新 `USAGE.md`，示例必须与源码一致。
- `Docs/**` 与任何 `USAGE.md` 都是内部技术资料，不直接进入公开用户文档；公开概念内容只维护在 `PublicDocs/Manual/<locale>/`。
- 用户可见功能新增或变化时，必须判断并更新教程、使用指南、概念说明或故障排查；若确认只需 API Reference，也必须在 `PublicDocs/coverage.json` 记录原因。
- 新增模块的 `USAGE.md` 必须登记到 `PublicDocs/coverage.json`。契约摘要变化后，先复核用户手册和覆盖状态，再更新 `reviewed_contract_hash`，不得只更新摘要绕过维护。
- 用户手册使用自然语言，先说明任务、操作和可观察结果，再解释原理；不把内部文档或 API 清单机械改写成正文。新增页面必须加入对应语言的 `PublicDocs/navigation.<locale>.json`。
- 新增或修改 public API 后，除编译外还必须检查生成的 API Reference，确认 XML 注释完整、链接可解析、签名展示清晰且没有文档生成警告；后续 API 文档专项校验也按此标准执行。
- 修改后默认可运行 `dotnet build` 和不依赖编辑器的测试；会修改项目数据、场景或外部状态的测试必须先询问。
- 通过 Codex 启动 Godot 编辑器、场景或自动化测试时，必须确保进程可访问 `AppData/Roaming/Godot` 与 `AppData/Local/Godot`；受限环境会导致当前 Godot 在启动阶段原生崩溃。
- 若 Godot 在场景逻辑执行前统一出现 `signal 11`，先检查 AppData 访问权限与残留 Godot 进程，再判断是否为代码回归；测试失败或卡住后应及时清理本次启动的残留进程，但不得关闭用户自行启动的编辑器。
- 输入、物理、节点生命周期、场景切换或编辑器配置仍需提醒我在 Godot 中手动验证。
- 编译通过不等于功能验证通过；未执行的测试不得声称通过。
- 完成后简报：修改文件、public API/场景树影响、已执行验证和待手动验证，用列表列出即可，不必压缩成几句话。

## Godot 官方文档

- Godot API、引擎行为和升级差异以 Godot 官方版本化文档为主要依据，并优先选择与 `GoDoFramework.csproj` 相同的版本。
- 官方文档没有精确 patch 页面时，使用相同 major/minor 的文档，并以当前项目编译和自动回归确认绑定签名与行为。
- 查询 C# API 时同时考虑官方文档中的 snake_case 名称和 C# 映射名，如 `window_set_mode` → `WindowSetMode`。
- 只读取解决当前问题所需的类 API 或教程页面，不无差别抓取整套在线文档。

## 回复与不确定性

- 默认简体中文；注释跟随项目现有语言习惯。
- 缺少节点挂载、平台或业务上下文时直接询问，不自行假设。
- 可以提出更好方案，但默认先实现我要求的最小版本。
- 不写大段客套开场；正文之外不做无关寒暄。
