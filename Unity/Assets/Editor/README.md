# Editor — Unity 编辑器扩展

FuFramework 的编辑器专用代码：构建出包、热更管线、脚本宏、调试面板、资源导入规则等。
由 `Unity.Editor.asmdef` 统一编译为**仅 Editor 平台**生效的程序集，不参与运行时构建。

## 目录结构

```
Editor/
├── Unity.Editor.asmdef             # 程序集定义（引用 YooAsset.Editor / HybridCLR.Editor / HybridCLRData / YooAsset / AOT / UniTask，仅 Editor）
└── FuFramework/                    # 框架编辑器工具
    ├── Common/
    │   ├── Build/                  # 构建工具统一目录（详细说明见 Build/README.md）
    │   │   ├── Catalog/            # 构建数据（平台/渠道/环境/签名）与编辑窗口
    │   │   ├── Orders/             # 构建请求、Runner、状态、产物清单、CLI 入口
    │   │   ├── ProductHelper/      # 构建管线（Player/Resource/Pending/Requests/Symbols；MiniGame 为待接入骨架）
    │   │   ├── Window/             # 单窗口构建入口（BuildWindow 参数、摘要、持久化）
    │   │   ├── Channel/            # 渠道身份、渠道 SDK 注入、SDK 数据模型
    │   │   ├── Config/             # BuildModeConfig、构建模式配置窗口、启动环境配置烘焙
    │   │   ├── Hotfix/             # 热更 DLL 与 AOT 元数据复制
    │   │   ├── Data/               # BuildBaseConfig.asset、BuildModeConfig.asset、ChannelIcons
    │   │   └── FuMenuPriority.Build.cs   # 构建段仅 BUILD_WINDOW
    │   ├── Cropping/               # 代码防裁剪工具窗口
    │   ├── MiniGame/               # 微信 / 抖音小游戏宏定义开关
    │   ├── Misc/                   # 杂项：打开目录、删除本地数据、启动 HttpCDN、批处理 / 可执行文件执行
    │   ├── Rendering/              # 收集界面着色器变体、构建前校验变体集合
    │   ├── Symbol/                 # 脚本宏定义：日志级别、网络日志、网络类型、SRDebugger
    │   ├── Toolbar/                # 编辑器顶部工具栏扩展（快速切场景、打开 C# 工程）
    │   ├── Debug/                  # 调试面板基础设施：DebugWindowBase 基类（工具栏/Play 守卫/自动刷新骨架；`SupportsNonPlayMode` 默认 false，覆写 true 可非 Play 使用；反射调用走 InvokeOrLog，EnsureReflection 配 IsReflectionReady 判定）、HotfixReflection（Hotfix 类型全名按静态属性集中登记，含按约定解析存档 DTO 的 ResolveSaveDto）
    │   ├── OpenAdminMenu.cs        # 调用研发服桌面启动器
    │   ├── FuMenuPriority.cs       # 所有菜单项 priority 集中定义（新增菜单必须在此登记）
    │   ├── ProjectSettingEditor.cs         # 编辑器启动时自动统一 PlayerSettings 关键项，并创建 Bundle 所需目录
    │   └── UITextureAssetPostprocessor.cs  # UI 纹理导入自动设置（平台压缩格式、关 Mipmap、关可读）
    ├── Config/                     # 配置表导出（bin/.bytes 唯一数据变体）、配置调试面板
    ├── Network/                    # 网络编辑器工具：ProtoImporter（Proto 导出 + 推送注册表重生成/校验菜单）、NotifyRegistryGuard（推送注册表编译期过期守卫）
    ├── Localization/               # 多语言 key 清理（生成报告 / 查看报告 / 清理表）
    ├── ModuleSetting/              # GameSetting 资源 Inspector
    ├── Timer/                      # 计时器调试面板（partial 拆分：窗口主体 + Reflection 反射访问）
    ├── Save/                       # 存档调试面板（partial 拆分：窗口主体 + Reflection 反射初始化 + Snapshot 快照读取 + Actions 操作处理 + Offline 非运行时离线模式）
    └── ObjectPool|RedDot|ReferencePool|Web|Event/  # 各模块调试面板
```

## 菜单入口

编辑器顶部菜单 `FuFramework`，分组与顺序由 `FuMenuPriority` 统一管理：

| 分组 | 内容 |
| --- | --- |
| MiniGame | 微信 / 抖音小游戏宏开关 |
| Build | 唯一入口 `FuFramework/Build` 打开单窗口：参数、摘要、导入/导出请求、「构建模式配置（BuildModeConfig.asset）」「打开构建基础配置（BuildBaseConfig.asset）」、最底部的「热更工具（排障）」均收在窗口内 |
| 打开文件夹 | Data / Persistent / StreamingAssets / TempCache / ConsoleLog |
| 日志设置 | 日志总开关、级别宏开关、网络请求 / 响应日志 |
| SRDebugger工具 | SRDebugger 开关 |
| 配置表 | 导出配置表（bin/.bytes 唯一数据变体） |
| 多语言检查 | 报告生成 / 查看 / 清理 |
| 网络 | 导出 Proto（客户端 / 服务端 / 全部）、重新生成推送注册表 / 校验推送注册表一致性、网络类型设置（WebSocket 强制开关） |
| 服务器 | 打开管理后台。调用 `Tools/ServerOps/OpenAdmin.ps1`，在独立 Edge 窗口打开已绑定的研发后台，首次设置管理员密码，之后一键登录 |
| 工具类（顶级菜单项） | 代码防裁剪工具、删除本地游戏数据、启动 HttpCDN 服务器 |
| 渲染 | 收集界面着色器变体 |
| 调试 | 配置 / 对象池 / 红点 / 引用池 / 事件 / 计时器 / Web / 网络 / 本地化 / 存档 调试面板（默认仅 Play 模式；存档调试面板支持非 Play 离线模式，直接读写磁盘存档） |

## 界面着色器变体

调整 FairyGUI 着色器关键字或模糊着色器通道后，核对 [UIShaderVariants.GetVariants](FuFramework/Common/Rendering/UIShaderVariants.cs)，执行 `FuFramework/渲染/收集界面着色器变体`。该菜单重建 [UI.shadervariants](../Rendering/UI.shadervariants)，供启动器分帧预热。

构建 Player 时，`OnPreprocessBuild` 逐项检查集合。着色器加载或编译失败、集合不存在、所需变体缺失都会中止构建。校验不会自动重建集合。

## 构建数据保存时机

「构建基础配置（BuildBaseConfig.asset）」与「构建模式配置（BuildModeConfig.asset）」两个窗口采用**手动保存**：

| 操作 | 行为 |
|---|---|
| 编辑字段 / 增删条目 | 只改窗口内的内存副本，真实资产不动，不写盘 |
| 顶部右侧「保存」按钮 | `CopySerialized(副本, 真实资产)` 后 `SaveAssets`；与打开/上次保存状态一致时按钮禁用 |
| 未保存提示 | 有差异时显示琥珀色「● 未保存」；改回旧值或撤销回旧值会自动消失 |
| 关闭窗口 | 有未保存改动时弹 Yes/No：Yes 保存后关闭；No 直接丢弃副本，磁盘不变 |
| 域重载 / 资源导入 | 不弹提示，副本丢弃，磁盘不变 |
| 资产创建或修复 | `EnsureBaseConfig` / `EnsureModeConfig` 在文件缺失/读不到且脚本已就绪时 `CreateAsset` + `SaveAssets` |
| 外部标记 dirty | Debug Inspector、手改 YAML、外部 `SetDirty` 由下一次全局 `SaveAssets`、Ctrl+S 或退出 Unity 写盘 |

注意：未保存的修改只存在于窗口副本；构建和其他窗口读取的是**上次保存的值**，即使设置窗口仍开着也不会用到未保存内容。

## 注意事项

- **新增 / 调整菜单**：priority 一律引用 `FuMenuPriority` 常量，禁止写字面量；整组调序只改分组基准值。
- **跨命名空间引用常量 / 基类**：使用 using 别名（`using FuMenuPriority = FuFramework.Core.Editor.FuMenuPriority;`、`using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;`、`using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;`），不写裸 `using FuFramework.Core.Editor;`——既有惯例，避免 `FuFramework.Core.Editor` 命名空间后续新增类型时产生二义性。
- **ProjectSettingEditor**：每次编辑器启动强制覆盖包名、屏幕方向、Active Input Handling（强制 Input Manager (Old)，避免 Android 构建弹 Both 警告框阻塞自动化）等关键设置，手动修改会被重置（有意为之的安全网）。渠道身份与 Active Input Handling 延后到资源库就绪后应用，避免启动早期重建 `BuildBaseConfig` 资产。**Splash 不做强制**：Unity Personal 许可证下无法关闭（引擎强制并反复改写序列化值），Pro 环境如需关闭需手动设置或在该文件恢复设置。
- **调试面板**（配置 / 对象池 / 红点 / 引用池 / 事件 / 计时器 / Web / 网络 / 本地化 / 存档）默认仅在 Play 模式下可用，通过反射访问热更程序集（`HotFix.Framework` / `HotFix.Game`）中的模块实例。基类 `DebugWindowBase.SupportsNonPlayMode` 默认 false；覆写为 true 的面板（目前只有存档调试面板）在非 Play 时继续走完整绘制流程——存档面板此时为离线模式：不连接运行中的 `SaveModule`，经反射构造 `SaveFileStore`/`SaveService` 直接读写 `LocalData` 磁盘文件（键→DTO 类型按约定 `Hotfix.Game.LocalData.{Key}Save` 经 `HotfixReflection.ResolveSaveDto` 解析）。新增调试面板继承 `DebugWindowBase`；`EnsureReflection` 必须配 `private bool IsReflectionReady()` 判定就绪，面板内反射 `Invoke` 一律走基类 `InvokeOrLog`；Hotfix 类型全名一律登记到 `Common/Debug/HotfixReflection.cs` 的类型属性（如 `HotfixReflection.ModuleManager`），禁止在窗口内写字面量带程序集名的类型字符串（`HotfixReflection.Resolve` 按 `HotFix.Framework` → `HotFix.Game` 顺序解析，改热更类型名 / 命名空间时只需同步 `HotfixReflection` 一处）。
