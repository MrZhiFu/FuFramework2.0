---
paths:
  - "Unity/Assets/Editor/**"
---

# Editor 代码约定

编辑器扩展代码集中在 `Unity/Assets/Editor/`（`Unity.Editor` 程序集），以下硬惯例。目录地图与菜单分组见 `Unity/Assets/Editor/README.md`。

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

`ProjectSettingEditor.cs`（`[InitializeOnLoadMethod]`）每次编辑器启动强制覆盖包名、屏幕方向、脚本后端、Active Input Handling（强制 Input Manager (Old)，避免 Android 构建弹 Both 警告框阻塞自动化）等关键 PlayerSettings 并创建 Bundle 目录。**手动修改这些设置会被下次启动重置——这是有意的安全网，不是 bug**。要改这些值改该文件，不要改 PlayerSettings 界面。**渠道身份（包名/应用名/图标/签名）延后到资源库就绪后再应用**，避免启动早期读不到 `BuildBaseConfig` 资产而重建出 `m_Script: 0` 的坏资产；Active Input Handling 同样延后（变更会触发脚本重编译）。**Splash 不在强制列表内**：Unity Personal 许可证下无法关闭（写入被静默忽略并反复改写序列化值），Pro 环境如需关闭再由该文件恢复设置或手动关闭。

## SO 编辑窗口：字段覆盖检查 + 截图验证

改动或新增编辑 SO 的 `EditorWindow` 时，按 `rules/tooling/unity-cli.md`「界面截图验收」执行。本文件只强调 SO 专属要求：

- **全部可编辑成员**：`[SerializeField]`、public 字段、`[SerializeReference]` 都要核对窗口的 `FindProperty` / 绘制入口；新增 SO 字段必须同步窗口，缺失要么补绘制，要么注释说明「有意隐藏/只读」。
- **截图**：窗口截图 + 逐区块核对；可编辑字段不能变灰，只读 / 调试窗口按设计核对并在报告说明。
- **证据入报告**：截图路径与状态说明。

## 编辑窗口的保存与脏状态

- **内存副本编辑**：编辑窗口直接改真实 SO 时，任何全局 `AssetDatabase.SaveAssets()`（构建、启动、Ctrl+S）都会把未保存修改一并落盘。必须 `Instantiate` 内存副本编辑，保存时 `CopySerialized(副本, 真实资产)`；副本设 `name = asset.name`，否则会把 `(Clone)` 写进资产名。
- **脏状态用快照比较**：不用一次性 `m_dirty = true`；每次变化后用 `EditorJsonUtility.ToJson` 与打开/保存时的快照比较，并监听 `Undo.undoRedoPerformed`，撤销回旧值也要刷新脏状态。
- **关闭弹框先判编译状态**：`OnDestroy` 里弹模态框前必须判断 `EditorApplication.isCompiling || EditorApplication.isUpdating` 并直接返回；这类模态框会阻塞主循环与 CLI，无法自动化点击。

## 新调试面板继承 DebugWindowBase + 登记 HotfixReflection

调试面板默认仅 Play 模式，经反射访问两个热更程序集（`HotFix.Framework` / `HotFix.Game`，`HotfixReflection.Resolve` 按此顺序解析）。新增面板：

1. 继承 `DebugWindowBase`（`Common/Debug/`）。
2. 使用的 Hotfix 类型全名一律登记到 `Common/Debug/HotfixReflection.cs` 的属性清单，**禁止在窗口内写字面量带程序集名的字符串**——改热更类型名/命名空间时只需同步 `HotfixReflection` 一处。
3. `EnsureReflection` 必须配一个 `private bool IsReflectionReady()`（纯字段判空），**短路与最终判定共用它**：`if (IsReflectionReady()) return true;` … `return IsReflectionReady();`。关键成员（主视图必需）缺一即返回 false；**禁止只校验实例/类型**——否则「部分成功」会被下次调用的短路误判为成功，成员缺失被静默吞没。
4. OnGUI 路径（`OnRefresh` / 绘制 / 按钮回调）里的反射 `Invoke` 一律走基类 `InvokeOrLog`（自动捕获并转发 `[CallerFilePath]`，日志标签仍指向真实窗口文件）。可选操作与可选成员单独兜底，不计入就绪判定。
5. **非 Play 可用面板**（如存档调试面板离线模式）：覆写 `SupportsNonPlayMode => true`；`EnsureReflection` 按 `Application.isPlaying` 区分运行时/离线两套就绪判定（离线不得依赖模块实例，另配 `IsOfflineReflectionReady`）；动作方法开头的运行时实例早退守卫（`if (m_serviceInstance == null) return;` 之类）必须限定 `Application.isPlaying &&`，否则离线分支不可达；离线新增的反射缓存与实例由 `ResetReflection` 一并复位。
