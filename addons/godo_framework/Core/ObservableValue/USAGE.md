# ObservableValue 使用指南

## 适用场景

使用 `ObservableValue<T>` 持有由一个关卡、面板或局部业务会话拥有的当前值。视图即使比状态晚创建，也可以在订阅时立即显示当前值。一次性的业务事实可以继续通过 EventChannel 广播。由已有服务持有的状态应优先通过服务读取，避免重复保存同一状态。

## 读取、更新和订阅

在 Godot 主线程创建或取得状态，在视图退出时释放订阅：

```csharp
var progress = new ObservableValue<int>(1);
IReadOnlyObservableValue<int> view = progress;
using IDisposable subscription = view.Subscribe(RenderProgress);

progress.Value = 2;
```

- 所有者通过 `ObservableValue<T>.Value` 更新状态。视图通过 `IReadOnlyObservableValue<T>.Value` 读取，或调用 `Subscribe(Action<T>)` 立即接收当前值和后续变化。
- 相等值用 `EqualityComparer<T>.Default` 判定。可变引用的内部变化不会经过 `Value` 写入，推荐发布不可变快照。
- 重复订阅可以独立释放。节点通常在 `_Ready()` 保存句柄，在 `_ExitTree()` 释放。退树发生在 Runtime 停止之后时，仍可在原订阅线程清理。

## 线程与失败

- 构造只记录初值。读取、写入和订阅要求 Runtime 已登记 Godot 主线程。活跃句柄只能在原订阅线程释放。
- 初次回调失败时解除该次订阅并传播原异常。后续通知发生在提交之后，单个观察者异常由 ErrorHub 报告，其余观察者继续收到通知。
- 初次及后续观察回调都禁止同步写回同一实例。将写入安排在业务操作中，UI 渲染时使用 Godot 对应控件的静默赋值入口以避免反馈。

## 性能与验证

通知由写入驱动。注册和解除可能分配托管对象，稳定订阅下的普通值类型写入通过 CoreProbe 分配检查。此证据覆盖小型状态，实际渲染成本取决于业务回调。

`Verification/.CoreProbe/ObservableValueRegression.cs` 覆盖初值、去重、异常、线程、独立销毁和分配。Demo3D 流程回归覆盖晚开 HUD、同步刷新、关闭退树以及重开关卡时的状态隔离。
