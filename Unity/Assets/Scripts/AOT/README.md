# AOT 模块

## 1. 简介

AOT（Ahead-of-Time）是游戏随包体预编译的代码，负责**极简启动流程**：显示加载界面 → 初始化资源包 → 检查更新 → 下载资源 → 加载热更程序集（`HotFix.Framework`、`HotFix.Game`）→ 进入热更。

基于 HybridCLR，AOT 包含启动代码、`GameSetting` 全局配置、基础工具和 URP 渲染服务。框架模块和游戏逻辑位于两个热更程序集（`HotFix.Framework` / `HotFix.Game`）中。

## 2. 目录结构

```
AOT/
├── Launcher.cs              # AOT 入口 MonoBehaviour（挂载到首个场景 GameObject，启动流程）
├── GameSetting.cs           # 游戏全局配置（帧率、速度、资源模式、存储加密等），挂载到 Launcher 同一 GameObject
├── EnvironmentConfig.cs     # 启动期环境配置（CDN、当前分类、策略），构建期生成，运行时经 Resources 加载
├── AOT.asmdef               # AOT 程序集定义
├── Launch/                  # 启动流程
│   ├── LaunchView.cs         # AOT 加载界面（实现 ILaunchView）—— 自包含 FairyGUI 包
│   ├── LaunchAssetHelper.cs  # 资源初始化助手（封装 YooAsset 初始化/版本/清单/下载）
│   ├── LaunchProcess.cs      # 启动流程编排（线性 async）—— 完成后反射进入热更
│   ├── LaunchProcess.Retry.cs # 失败重试与启动错误弹窗（partial）
│   ├── ILaunchView.cs        # 加载界面接口（供 Hotfix 消费）
│   ├── Localization/            # AOT 本地化（门面 + AutoGen 生成代码）
│   │   ├── LaunchLocalization.cs
│   │   └── AutoGen/             # LaunchL10nKey / ELanguage / LaunchLanguageRegistry
│   ├── UI/                      # 加载界面 FairyGUI 自动生成代码
│   └── UpdateConfig/            # 远端更新配置
│       └── RemoteUpdateConfig.cs
└── Framework/               # AOT 侧基础工具与渲染服务
    ├── Log/                 # 日志系统（FuLogger）
    ├── Extension/           # C# 类型扩展方法
    ├── Rendering/           # 常驻相机、画质、舞台抓屏与离屏渲染
    └── Utility/             # 静态工具类（Application、File、Json、Path、Version）
```

## 3. GameSetting（游戏全局配置）

`GameSetting` 是挂载在 Launcher 同一 GameObject 上的 MonoBehaviour 单例，在 Inspector 中统一编辑。**随环境变化**的配置（资源 CDN、当前服务器分类、选服策略）不放在这里，而是拆分到构建期生成的 `EnvironmentConfig` 资产中；服务器列表由 Luban 的 `TbServer` 表维护。

| 配置分组 | 主要字段 |
|----------|----------|
| 游戏基本设置 | 帧率（`FrameRate`）、游戏速度（`GameSpeed`）、后台运行、禁止休眠、是否开启引导 |
| 资源系统配置 | 资源运行模式覆盖（`m_playModeOverride`，`None` 时按平台自动）、默认包名、下载并发数、失败重试 |
| 本地数据存储配置 | 自动保存开关/间隔、加密开关/密钥 |

### 3.1 环境配置（EnvironmentConfig）

`EnvironmentConfig` 是启动期环境配置（`ScriptableObject`），由构建期按 `BuildBaseConfig` 的环境定义生成到 `Assets/Resources/EnvironmentConfig/EnvironmentConfig.asset`，BuildPlayer 完成后删除；AOT 在 `Awake` 中经 `Resources.Load` 读取，此时 YooAsset 尚未初始化。

字段：

- `CdnRoot`：资源 CDN 根地址
- `ActiveCategory`：当前服务器分类（local / test / pre / production）
- `SelectionPolicy`：选服策略（Fixed / RuntimeSelectable）

服务器列表不在该资产中，由 Luban 配置表 `TbServer`（`Config/Excels/Tables/S-Server-c-服务器表.xlsx`）维护；`Category` 列为 `EServerCategory` 枚举（Local/Test/Pre/Production）。Hotfix 的 `ServerSelection` 在配置表加载后按当前分类过滤，并解析 `IsDefault` 默认服与上次选择。

编辑器 Play 不生成 EnvironmentConfig：`GameSetting` 面板的“服务器分类”下拉写入 EditorPrefs（仅编辑器生效），`ServerSelection` 按该分类过滤；真机分类由构建订单的 `environmentId` 烘焙。切换分类后需重新进入 Play 才会重建列表。

`ServerSelection` 提供 `Servers`、`SelectedServerId`、`HttpApiUrl`、`TcpSocketUrl`、`TryGetTcpUri`、`TrySelectServer`；HTTP 请求经 `GameApiUrl`、TCP 登录/重连经 `ServerSelection.TryGetTcpUri`，不再硬编码地址。

### 3.2 资源运行模式（PlayMode）

`PlayMode` 优先取 Inspector 的覆盖值（`m_playModeOverride`，`None` 表示不覆盖），未覆盖时按平台自动选择：

| 平台 | 运行模式 |
|------|----------|
| 编辑器（`UNITY_EDITOR`） | `EditorSimulateMode` |
| WebGL（`UNITY_WEBGL`） | `WebPlayMode` |
| 其余平台 | `OfflinePlayMode`（读 StreamingAssets，构建资源包时已拷入） |

通过 `GameSetting.Instance` 全局访问，AOT 和 Hotfix 均可使用。

## 4. Launcher（AOT 入口）

[Launcher.cs](Launcher.cs) 挂在 [Launcher.unity](../../Scenes/Launcher.unity) 的根对象上，与 `GameSetting` 及子节点上的 Main Camera、Stage Camera 一起跨场景存活。

- `Awake()` 调用 `DontDestroyOnLoad`，再用主相机和 [RenderConfig.asset](../../Rendering/RenderConfig.asset) 初始化 `RenderService`。启动和登录期间主相机保持启用，场景可见层为零，以便继续驱动 FairyGUI 的 Overlay 相机。
- `Start()` 分别启动 `WarmupAsync` 和 `LaunchProcess.RunAsync`，两者共用 `m_launchCts.Token`。启动流程无需等待预热结束。`WarmupAsync` 按 `RenderConfig.WarmupBudget` 分帧预热 [UI.shadervariants](../../Rendering/UI.shadervariants)。变体收集入口见 [Editor 菜单](../../Editor/README.md#菜单入口)。
- `OnDestroy()` 取消并释放启动令牌源，调用 `RenderService.Shutdown()` 恢复原有渲染比例、阴影距离和 LOD 偏移，释放常驻引用。

## 5. 启动流程

详见 [Launch README](Launch/README.md)。

## 6. 运行模式

`GameSetting.PlayMode` 决定 YooAsset 资源运行模式：

| 模式 | 说明 |
|------|------|
| `EditorSimulateMode` | 编辑器模拟模式，无需构建 AssetBundle |
| `OfflinePlayMode` | 单机离线模式，读取 StreamingAssets |
| `HostPlayMode` | 联机热更模式，支持资源热更新 |

native 构建默认走 `OfflinePlayMode`；需要联机热更时通过 `m_playModeOverride` 临时切到 `HostPlayMode`。

## 7. 跨程序集共享

- **默认包初始化**：`LaunchAssetHelper` 在 AOT 阶段创建并初始化默认包，热更侧 `AssetModule` 直接复用（不重复初始化）
- **`ILaunchView`**：定义在 AOT，供 HotfixLauncher 通过接口调用 `SetTip`/`Close`，保证契约解耦
- **`GameSetting.Instance`**：AOT 侧 MonoBehaviour 单例，Hotfix 通过 AOT 引用直接访问
- [RenderingModule](../Hotfix/Framework/Rendering/README.md) 维护业务场景的相机快照，调用 AOT 的 `RenderService` 应用画质和可见性。
- [UIModule](../Hotfix/Framework/UI/README.md#312-背景模糊background-blur) 管理窗口的模糊纹理。调用 [UICapture](Framework/Rendering/UICapture.cs) 的 `CaptureAsync`、`CaptureScreen` 和 `CaptureUI` 时，`windowOrder` 传目标窗口组的排序值 `(int)layer`。AOT 据此排除更高层的前景。
- **发包兼容性** 旧版热更程序集仍可调用不带 `windowOrder` 的重载，按 `int.MaxValue` 取整个舞台。使用新重载的 `HotFix.Framework` 必须配套包含这些重载的 AOT 包，不能单独下发给旧包。
