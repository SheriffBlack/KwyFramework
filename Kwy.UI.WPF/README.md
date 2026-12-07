# Kwy.UI.WPF 集成说明

Kwy.UI.WPF 是一个与应用业务无关的 WPF 控件库。业务规则、本地化、导航、依赖注入注册和主题选择均由应用层负责；控件库只对外提供视觉状态和交互契约。

## 主题与状态

应加载一套 Kwy 主题（`Light` 或 `Dark`），并通过重写语义化资源键定制颜色，不要直接替换单个控件模板中的画刷。公共资源键包括 `KwyStateSuccessBrush`、`KwyStateWarningBrush`、`KwyStateErrorBrush`、`KwyStateAlarmBrush` 及其对应的 `Background` 资源键。这样可以保证报警和验证状态在各控件中具有一致的语义。

如果一个应用程序同时使用多个 UI 库，应在通用框架资源字典之后合并 Kwy 资源字典，并且只在应用程序资源字典中重写名称明确的 Kwy 资源键。避免在公共的应用程序资源字典中，为 WPF 基础控件类型定义隐式样式。

## DataGrid 性能

内置的 DataGrid 样式已启用行、列虚拟化与容器回收。对于实时数据，应对 `ItemsSource` 进行增量更新，保持数据项标识稳定，并在高频更新进入 UI 线程前进行批处理或合并。应避免在仅一个单元格变化时替换整个行集合，也应避免无限制地自动生成列、为每个单元格创建定时器，或在转换器中执行 I/O 和反射操作。

使用动态列时，列集合的生命周期应由当前界面或视图模型管理，并在 DataGrid 卸载时解除关联。验证结果应通过 `CellValidationState` 发布，不要依赖某个特定业务字段。`DataGridColumnsHelper` 会合并列集合的变更通知，但它无法消除单元格内部任意高开销操作所带来的性能成本。

## 长时间运行界面

重点检查标题栏裁剪、键盘弹窗、验证装饰器、消息提示堆叠以及 DataGrid 水平滚动路径。对于无人值守界面，应限制同时显示的消息提示数量；除非必须由操作人员确认，否则应设置有限的显示时长。每个视图都必须在卸载或释放时注销外部订阅。

## 无障碍支持

`KwyWindow`、`KwyRadioButtonGroup`、`KwyToastHost` 和 `KwyToast` 已提供 UI Automation Peer。如果需要与业务领域相关的无障碍名称，请设置 `AutomationProperties.Name`。内置的英文后备名称刻意保持通用，不包含任何业务术语。
