# Launch（启动流程）

## 1. 简介

Launch 是 AOT 入口之后的第一阶段，负责**线性异步启动流程**：显示加载界面 → 初始化 YooAsset 资源包 → 检查远端更新 → 下载资源 → 加载热更程序集（`HotFix.Framework`、`HotFix.Game`）→ 反射进入热更。

采用极简的**静态类 + async/await** 模式（非 Procedure 状态机），仅一个 `LaunchProcess` 编排全部步骤。
资源链路的每一步都有**最大尝试次数**；耗尽后弹出启动失败对话框（重试/退出），不再无限重试。

## 2. 目录结构

```
Launch/
├── LaunchProcess.cs         # 启动流程编排（线性 async，完成后反射进入热更）
├── LaunchProcess.Retry.cs   # 失败重试与启动错误弹窗（partial）
├── LaunchAssetHelper.cs     # YooAsset 资源初始化助手 + AOT/Hotfix 共享状态
├── LaunchView.cs            # 加载界面 View（实现 ILaunchView）—— 自包含 FairyGUI 包
├── ILaunchView.cs           # 加载界面接口（定义在 AOT，供 HotfixLauncher 消费）
├── Localization/               # AOT 本地化（门面 + AutoGen 生成代码）
│   ├── LaunchLocalization.cs
│   └── AutoGen/                # LaunchL10nKey / ELanguage / LaunchLanguageRegistry
├── UI/                         # FairyGUI 自动生成代码
│   └── WinLauncher.Gen.cs
└── UpdateConfig/
    └── RemoteUpdateConfig.cs   # 远端更新配置（CDN JSON 映射）
```

## 3. 启动流程

```
Launcher.Start()
    │
    └── LaunchProcess.RunAsync()
            │
            ├── LaunchView.CreateAsync()           // 显示加载界面
            ├── ReqRemoteUpdateConfigAsync()       // 联机/Web：获取远端 RemoteUpdateConfig.json（最多 3 次）
            │     ├─ 强更 → 弹窗打开 App 下载链接 → 中止
            │     └─ 非强更 → 继续
            ├── LaunchAssetHelper.InitPackageAsync() // 初始化 YooAsset 资源包（失败即中止）
            ├── RequestVersionWithRetryAsync()       // 获取资源版本号（最多 3 次，单次 15 秒）
            ├── UpdateManifestWithRetryAsync()       // 更新资源清单（最多 3 次，单次 15 秒）
            ├── CreateAndDownloadAsync()             // 联机模式：下载资源（最多 3 次）
            └── LoadHotfixAndHandoffAsync()          // 加载 AOT 元数据 + 热更 DLL（HotFix.Framework / HotFix.Game）→ 反射进入热更
                    │
                    └── 任一步失败 → ShowStartupErrorAsync（重试 / 退出）
```

## 4. 核心类说明

### 4.1 LaunchProcess

启动流程编排类，所有方法均为 `static`，以 `async UniTask` 方式顺序执行。

| 方法 | 说明 |
|------|------|
| `RunAsync(cancellationToken)` | 总入口：创建加载界面后循环执行 `RunStartupOnceAsync`，失败时弹窗等待重试/退出 |
| `RunStartupOnceAsync(cancellationToken)` | 执行一次完整资源链路；成功移交热更返回 null，失败返回错误详情 |
| `ReqRemoteUpdateConfigAsync(cancellationToken)` | 向 CDN 获取 `RemoteUpdateConfig.json`，最多 3 次 |
| `RequestVersionWithRetryAsync(cancellationToken)` / `UpdateManifestWithRetryAsync(packageVersion, cancellationToken)` | 版本/清单请求，各最多 3 次、单次 15 秒超时 |
| `CreateAndDownloadAsync(updateConfig, cancellationToken)` | 创建 YooAsset 下载器并下载，最多 3 次 |
| `LoadHotfixAndHandoffAsync(cancellationToken)` | 加载 AOT 元数据 + 热更 DLL（`HotFix.Framework`、`HotFix.Game`），返回是否成功移交 |
| `EnterHotfixAsync()` | 反射查找 `HotFix.Game` 程序集并调用 `HotfixLauncher.MainAsync()` |
| `ShowStartupErrorAsync(detail, cancellationToken)` | 弹启动失败对话框，返回 true=重试、false=退出 |

强更判断逻辑在 `RunStartupOnceAsync` 中：若 `RemoteUpdateConfig.ForceUpdate == true`，弹出更新对话框并中止后续流程。

### 4.2 LaunchAssetHelper

封装 YooAsset 底层 API，供 `LaunchProcess` 调用。

| 方法 | 说明 |
|------|------|
| `InitPackageAsync(url, backupUrl, cancellationToken)` | 初始化资源包（编辑器/离线传 `null, null`，联机传 CDN 地址），返回是否成功 |
| `RequestVersionAsync(timeoutSeconds, cancellationToken)` | 请求资源包最新版本号；失败返回 null |
| `UpdateManifestAsync(version, timeoutSeconds, cancellationToken)` | 更新资源清单；失败返回 false |
| `CreateDownloader()` | 创建资源下载器 |
| `LoadDllBytesAsync(path, cancellationToken)` | 加载原始文件（用于 AOT 元数据和热更 DLL） |
| `LastError` | 最近一次失败原因，供启动流程展示 |

初始化成功后 AOT 内部置位 `s_yooAssetInitialized`，防止重复调用 `YooAssets.Initialize()`；热更侧 `AssetModule` 直接复用 AOT 已创建的默认包，不再次初始化。

### 4.3 LaunchView

自包含的 FairyGUI 加载界面，实现 `ILaunchView` 接口。

| 方法 | 说明 |
|------|------|
| `SetTip(text)` | 设置提示文本 |
| `SetProgress(progress, text)` | 更新进度条 |
| `ShowUpdateDialog(msg, onConfirm)` | 弹出更新确认/强更对话框 |
| `ShowStartupError(message, onRetry, onQuit)` | 启动失败对话框：按钮=重试，正文链接=退出 |
| `SetNeedUpgrade(need)` | 设置是否需要升级 |
| `SetDownloading(downloading)` | 设置是否正在下载 |
| `Close()` | 关闭加载界面 |

### 4.4 ILaunchView

加载界面接口，定义在 AOT，供 HotfixLauncher 通过接口类型消费（`SetTip`/`Close`），保证 AOT → Hotfix 的契约解耦。

## 5. RemoteUpdateConfig

位于 CDN 服务器的 `RemoteUpdateConfig.json`，由 `LaunchProcess` 拉取并解析：

| 字段 | 类型 | 说明 |
|------|------|------|
| `ForceUpdate` | `bool` | 是否强制更新 App |
| `ShowUpdateTips` | `bool` | 是否显示更新提示框 |
| `UpdateAnnouncement` | `string` | 更新公告内容 |
| `AppDownloadUrl` | `string` | App 下载地址 |
| `ResDownloadUrl` | `string` | 资源下载地址，支持 `{0}` 版本号占位符 |
| `ResDownloadBackupUrl` | `string` | 资源下载备用地址 |
| `GrayResVersion` | `string` | 灰度资源版本号；为空不开启灰度 |
| `GrayRatio` | `int` | 灰度比例 0-100；0 表示停止灰度 |
| `GraySalt` | `string` | 灰度分桶盐值；灰度周期内不变 |
| `GrayWhitelist` | `string[]` | 灰度白名单（设备 ID）；命中后无视比例 |

## 6. Launch 与 Hotfix 的桥接

```
AOT 侧                          Hotfix 侧
────────                        ─────────
LaunchAssetHelper ──创建────→  AssetModule 复用已初始化的默认包（不重复初始化）
ILaunchView       ──接口────→  HotfixLauncher.MainAsync(ILaunchView)
GameSetting.Instance  ──引用────→  Hotfix 所有模块通过实例访问
```
