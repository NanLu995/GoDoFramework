# 从 GoDoFramework 0.8 升级到 0.9

这份指南适用于已安装 0.8 的游戏项目。准备一次可回滚的升级，在同一提交中记录框架替换、生成物更新和业务代码调整。

## 替换框架和集成包

1. 提交或备份当前项目，并保留用于回归的旧存档。
2. 按[完整替换流程](install-upgrade-uninstall.md#升级到新版本)安装 0.9 的核心 ZIP。将使用中的 GUIDE Input、Phantom Camera 或 Friflo ECS 适配包一并换成 0.9 版本，并按[集成说明](../integrations/index.md)核对第三方版本。
3. 打开编辑器，等待扫描完成，然后运行 Debug 编译和 GoDo Setup 检查。每个项目使用一个 `GoDoRuntime` Autoload。旧项目原有的 `res://addons/godo_framework/Core/GoDoRuntime.tscn` 注册在完整替换后仍可使用。

本版发布门禁使用 Godot 4.7.2 .NET 和 .NET 10。Godot 兼容范围和目标平台验证范围见[安装说明](install-upgrade-uninstall.md)。

## 检查数据生成与存档

- **DataTable**：使用 0.9 的工具从同一份业务数据重新生成 C# 读取器、Manifest 与全部 `.gdtb`，并一起部署。运行时会拒绝混有不同生成批次的数据集。验证首张业务表可读，再试一次导出包中的 DataTable 加载。见[构建与发布表格](../guides/data-tables/index.md)。
- **Save 和 Settings**：用副本加载升级前的正式档和设置，验证保存后能重新读取。Windows 上确保同一业务槽位始终使用相同大小写，0.9 会拒绝命中同一文件的其他拼写。业务存档字段发生变化时，仍由游戏的 Codec 决定如何迁移。见[存档指南](../guides/save/index.md)。

## 验证业务入口和退出路径

- **启动**：首次获取长期服务前，等待 <xref:GoDo.GoDoRuntime.WaitUntilReadyAsync*>。启动失败时，在游戏入口处理异常并显示可理解的错误。已经成功完成的就绪任务记录的是启动结果，退出期间的服务访问由宿主管理。
- **退出**：如果项目有自定义退出流程，先完成业务保存和其他依赖框架的工作，再在 Godot 主线程等待 <xref:GoDo.GoDoRuntime.StopAsync*>，随后退出场景树。连续发出两次关闭请求，确认业务保存只执行一次。见[首个游戏流程](first-procedure.md)。
- **后台结果**：用 <xref:GoDo.GoDoRuntime.InvokeOnMainThreadAsync*> 执行短小的同步界面更新。如果目标视图可能在后台工作期间关闭，给请求传入业务取消令牌，并在回调内重新检查视图归属。见[服务与事件](../guides/services-and-events/index.md)。

最后在目标导出物中验证启动、一次场景切换、关键输入、读写存档和退出。本版已验证 Windows 托管导出。Native AOT 和其他目标平台需要在消费项目实际导出并运行后验收。
