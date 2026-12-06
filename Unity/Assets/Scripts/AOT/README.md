# AOT 模块

## 1. 简介

AOT（Ahead-of-Time）是游戏随包体预编译的代码，负责**极简启动流程**：显示加载界面 → 初始化资源包 → 检查更新 → 下载资源 → 加载 Hotfix 程序集 → 进入热更。

基于 HybridCLR，AOT 仅保留必需的启动代码、`GameSetting` 全局配置和少量基础工具（日志、路径、JSON 等），所有框架模块和游戏逻辑均在 Hotfix 中。

## 2. 目录结构

```
AOT/
├── Launcher.cs              # AOT 入口 MonoBehaviour（挂载到首个场景 GameObject，启动流程）
├── GameSetting.cs           # 游戏全局配置（帧率、速度、资源模式、存储加密等），挂载到 Launcher 同一 GameObject
├── GameSettingConfig.cs     # 随环境变化的配置资产（环境、服务器地址、CDN），运行时经 Resources 加载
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
└── Framework/               # AOT 侧基础工具
    ├── Log/                 # 日志系统（FuLogger）
    ├── Extension/           # C# 类型扩展方法
    └── Utility/             # 静态工具类（Application、File、Json、Path、Version）
```

## 3. GameSetting（游戏全局配置）

`GameSetting` 是挂载在 Launcher 同一 GameObject 上的 MonoBehaviour 单例，在 Inspector 中统一编辑。**随环境变化**的配置（运行环境、服务器地址、资源 CDN）不放在这里，而是拆分到独立的 `GameSettingConfig` 资产中。

| 配置分组 | 主要字段 |
|----------|----------|
| 游戏基本设置 | 帧率（`FrameRate`）、游戏速度（`GameSpeed`）、后台运行、禁止休眠、是否开启引导 |
| 资源系统配置 | 资源运行模式覆盖（`m_playModeOverride`，`None` 时按平台自动）、默认包名、下载并发数、失败重试 |
| 本地数据存储配置 | 自动保存开关/间隔、加密开关/密钥 |

### 3.1 环境配置（GameSettingConfig）

`GameSettingConfig` 是 `ScriptableObject`，一份资产对应一个环境，放在 `Assets/Resources/GameSetting/` 下：

- `GameSettingConfig_Local.asset` —— 本地/编辑器调试环境
- `GameSettingConfig_Test.asset` —— 测试环境
- `GameSettingConfig_Release.asset` —— 正式环境

每份资产含运行环境（`Environment`）、服务器根地址（`ServerUrl`）、TCP 服务器地址（`ServerTcpUrl`，形如 `tcp://host:port`）、资源 CDN 根地址（`ResCdnRootUrl`）。因 `GameSetting` 在 YooAsset 初始化之前读取，配置一律经 `Resources.Load` 加载。

`GameSetting` 在 `Awake` 中按构建宏选择变体加载：

| 构建条件 | 加载的配置 |
|----------|------------|
| 定义 `BUILD_ENV_RELEASE`（Release 包） | `GameSettingConfig_Release` |
| 定义 `BUILD_ENV_TEST`（Debug 包） | `GameSettingConfig_Test` |
| 未定义上述宏（编辑器） | `GameSettingConfig_Local` |

配置缺失时记录错误并回落到 `GameSettingConfig_Local`。`ServerUrl` / `ServerTcpUrl` 在配置地址为空时，编辑器与 Development 构建回落本地配置；正式包不回落并报错。登录与断线重连都经 `GameSetting.TryGetServerTcpUri` 取 TCP 地址（不再硬编码在 UI / 网络代码里）。

### 3.2 资源运行模式（PlayMode）

`PlayMode` 优先取 Inspector 的覆盖值（`m_playModeOverride`，`None` 表示不覆盖），未覆盖时按平台自动选择：

| 平台 | 运行模式 |
|------|----------|
| 编辑器（`UNITY_EDITOR`） | `EditorSimulateMode` |
| WebGL（`UNITY_WEBGL`） | `WebPlayMode` |
| 其余平台 | `OfflinePlayMode`（读 StreamingAssets，构建资源包时已拷入） |

通过 `GameSetting.Instance` 全局访问，AOT 和 Hotfix 均可使用。

## 4. Launcher（AOT 入口）

`Launcher` 是挂载在首个场景的 MonoBehaviour，在 `Start()` 中调用 `LaunchProcess.RunAsync(m_launchCts.Token)` 启动流程（`ILaunchView` 由 `LaunchView` 实现），`Awake` 中 `DontDestroyOnLoad` 保证 `GameSetting` 跨场景存活。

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
