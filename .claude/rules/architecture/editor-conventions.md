---
paths:
  - "Unity/Assets/Editor/**"
---

# Editor 代码约定

编辑器扩展代码集中在 `Unity/Assets/Editor/`（`Unity.Editor` 程序集），四条硬惯例。目录地图与菜单分组见 `Unity/Assets/Editor/README.md`。

## 菜单 priority 用 FuMenuPriority 常量

新增/调整 Editor 菜单，priority 一律引用 `FuMenuPriority.cs`（`Editor/FuFramework/Common/`）的常量，**禁止数字字面量**。按组分段管理（组基准间隔 ≥ 11，Unity 自动加分隔线），整组调序只改分组基准值。

## 跨命名空间引用用 using 别名

引用 `FuFramework.Core.Editor` 命名空间的类型时用 using 别名，**不写裸 `using FuFramework.Core.Editor;`**——既有惯例，避免该命名空间后续新增类型时产生二义性：

```csharp
using FuMenuPriority  = FuFramework.Core.Editor.FuMenuPriority;
using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;
using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;
```

## ProjectSettingEditor 启动强制重置

`ProjectSettingEditor.cs`（`[InitializeOnLoadMethod]`）每次编辑器启动强制覆盖包名、Splash、屏幕方向、脚本后端、Active Input Handling（强制 Input Manager (Old)，避免 Android 构建弹 Both 警告框阻塞自动化）等关键 PlayerSettings 并创建 Bundle 目录。**手动修改这些设置会被下次启动重置——这是有意的安全网，不是 bug**。要改这些值改该文件，不要改 PlayerSettings 界面。**注意**：Splash 在 **Unity Personal** 许可证下由引擎强制显示，关闭写入会被静默忽略（Pro 才有效），此时仓库中出现 Splash 开关 0↔1 的 diff 属许可证行为，不是代码问题。

## 新调试面板继承 DebugWindowBase + 登记 HotfixReflection

调试面板（仅 Play 模式）经反射访问 Hotfix 程序集。新增面板：

1. 继承 `DebugWindowBase`（`Common/Debug/`）。
2. 使用的 Hotfix 类型全名一律登记到 `Common/Debug/HotfixReflection.cs` 的属性清单，**禁止在窗口内写字面量 `"XXX, Hotfix"`**——改热更类型名/命名空间时只需同步 `HotfixReflection` 一处。
