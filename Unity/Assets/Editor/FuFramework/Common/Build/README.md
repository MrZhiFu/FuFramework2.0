# 构建打包工具（Common/Build）

本目录是 **Unity.Editor 程序集**内的构建工具，只在编辑器可用，不参与运行时构建。
负责：构建数据、构建订单、菜单出包管线、渠道身份/渠道 SDK、热更产物复制、启动环境配置烘焙。

## 目录结构

```
Build/
├── Catalog/            # 构建数据定义与编辑窗口
│   ├── BuildCatalog.cs / .Definitions.cs / .Signing.cs
│   └── BuildCatalogWindow.cs
├── Orders/             # 构建订单、执行器、状态、产物清单、CLI/菜单入口
│   ├── BuildRequest.cs
│   ├── BuildRunner.cs / .Scope.cs / .ChannelSdk.cs
│   ├── BuildEntry.cs
│   ├── BuildState.cs / BuildStateStore.cs
│   └── BuildManifest.cs
├── ProductHelper/      # 菜单出包管线（partial class）
│   ├── BuildProductHelper.cs
│   └── .Player / .Resource / .Menus / .MiniGame / .Pending / .Requests / .Symbols
├── Channel/            # 渠道身份、渠道 SDK 注入、SDK 数据模型
│   ├── BuildChannelIdentity.cs
│   ├── BuildChannelSdk.cs
│   └── ChannelSdkModels.cs
├── Config/             # 构建设置与启动环境配置
│   ├── BuildProfile.cs
│   ├── BuildSettingsWindow.cs
│   └── BuildEnvironmentConfigWriter.cs
├── Hotfix/             # 热更 DLL / AOT 元数据复制
│   └── BuildHotfixHelper.cs
├── Data/               # 构建数据资产（路径被代码常量引用）
│   ├── BuildCatalog.asset
│   ├── BuildProfile.asset
│   └── ChannelIcons/
└── FuMenuPriority.Build.cs   # Build 菜单 priority 常量
```

> `Data/` 下资产路径写死在代码常量里：`BuildCatalog.ASSET_PATH`、`BuildProfile.ASSET_PATH`、`ChannelIcons` 图标路径。移动资产时必须同步改这些常量与 `BuildCatalog.asset` 的 `m_iconPath`。

## 入口一览

| 入口 | 位置 | 用途 |
|---|---|---|
| `FuFramework/Build/构建设置…` | `Config/BuildSettingsWindow.cs` | 编辑 `BuildProfile`：Debug/Release 宏、IL2CPP、裁剪、Android APK/AAB |
| `FuFramework/Build/渠道与签名…` | `Catalog/BuildCatalogWindow.cs` | 编辑渠道、环境、签名档案 |
| `FuFramework/Build/<平台>/{Debug,Release}` | `ProductHelper/BuildProductHelper.cs` | 菜单一键出包（应用模式设置 → 热更链 → 资源包 → Player） |
| `FuFramework/Build/构建订单（JSON）…` | `Orders/BuildEntry.cs` | 从 JSON 订单构建；CI 推荐入口 |
| `Compile And Copy Hotfix` / `Copy Hotfix Code` / `Copy AOT Code` | `Hotfix/BuildHotfixHelper.cs`、`ProductHelper/BuildProductHelper.cs` | 热更 DLL 与 AOT 元数据复制 |

## 两条出包路径

### 1. 构建订单（推荐）

`BuildEntry` 读取 `BuildRequest`，交给 `BuildRunner` 执行六步：

```
prepare → channelSdk → hotfix → resource → player → manifest
```

- 范围：`PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg`；不适用步骤标 `skipped`。
- Player 产物形态：`outputKind` 显式指定 `Apk` / `Aab` / `Exe` / `Directory`；为空时 Android 跟随 `BuildProfile.AndroidBuildAab`，其余平台用默认。
- `buildNumber > 0` 锁定 versionCode；`buildNumber = 0` 不自增并恢复构建前值（发版/CI 要显式给号）。
- 状态：`Logs/{buildId}/state.json`；产物旁写 `manifest.json`。
- batchmode：`-executeMethod …BuildFromCommandLine -buildRequest <json>`，**不能带 `-quit`**；域重载后由 Pending 续跑并写退出码。

### 2. 菜单出包（兼容路径）

`BuildProductHelper.BuildPlatform` 按 Debug/Release 应用模式设置并出包。菜单路径没有构建订单：

- **Debug → `test` 分类，Release → `production` 分类**；
- 与订单路径一样，在 Player 步骤内烘焙启动环境配置。

新需求优先接入构建订单；菜单路径保持可用，但不要新增第三条出包流程。

## 构建数据与环境

- `BuildCatalog`：平台、渠道、签名档案、环境（环境 ID / 显示名 / CDN / 选服策略）。**服务器列表不在这里**，由 Luban `TbServer` 表维护。
- `BuildProfile`：Debug/Release 模式设置与平台通用选项。
- B1 启动环境配置：
  - `BuildEnvironmentConfigWriter` 在 Player 步骤前生成 `Resources/EnvironmentConfig/EnvironmentConfig.asset`（CDN + 当前分类 + 策略），`BuildPlayer` 后删除；`[InitializeOnLoadMethod]` 在非构建域重载时清理中断残留。
  - 编辑器 Play 不生成该资产，分类由 GameSetting 面板写入 EditorPrefs；真机分类由构建订单 `environmentId` 烘焙。
  - `TryValidateEmptyPkgRuntimeConfig` 按构建环境校验 CDN；EmptyPkg 必须能从 CDN 拉包。
- 服务器表：`Config/Excels/Tables/S-Server-c-服务器表.xlsx` → `TbServer`（客户端专表，`Category` 为 `EServerCategory`）。改表后必须重跑 `Config/gen-client-bin.bat`。

## 渠道

- `BuildChannelIdentity`：包名/应用名/Android+iOS 图标/Android 签名，player 前应用、构建结束恢复 default 渠道。签名密码只存环境变量名（`FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`）。
- `BuildChannelSdk`：把渠道 `m_sdkPackages` 的 zip 解压到 `Assets/Plugins/Android/ChannelSDK/`；构建结束、编辑器退出、编辑器启动三道回滚；`m_sdkPackageHashes` 锁定 zip 内容（与 `m_sdkPackages` 同序）。
- 渠道宏在 `BuildProductHelper.Symbols.cs` 合并；渠道数据在 `Data/BuildCatalog.asset`。

## 热更产物

- 热更 DLL 取源：`HybridCLRData/HotUpdateDlls/{平台}` → `Assets/Bundles/Code/*.bytes`。
- AOT 补充元数据：按 `AOTGenericReferences.PatchedAOTAssemblyList` 从 `HybridCLRData/AssembliesPostIl2CppStrip/{平台}` → `Assets/Bundles/AOTCode/*.bytes`。
- 构建顺序：DLL → 资源包 → Player；反了会出现“热更行为与代码不符”。

## 约定与陷阱

- **不手写 `.meta`**：新增/移动 `.cs`、`.asset` 后让 Unity 导入生成；移动时 `.cs.meta`/`.asset.meta` 必须随文件移动以保留 GUID。
- **菜单 priority**：新增/调整菜单一律用 `FuMenuPriority.Build.cs` 的常量，禁止数字字面量。
- **partial 文件按职责命名**：`BuildProductHelper.Player.cs`、`BuildRunner.Scope.cs` 等；同类的 partial 保持在同一个子目录。
- **batchmode 不能带 `-quit`**：方法返回即被杀掉，Pending 续跑不会发生。
- **versionCode**：订单默认锁定；菜单直出包路径仍会自增，构建结束恢复。
- **渠道 SDK 残留**：强杀进程后下次启动自动清理；`Assets/Plugins/Android/ChannelSDK/` 与 `Unity/Logs/channel-sdk-active.json` 不应提交。
- **启动环境配置残留**：`Resources/EnvironmentConfig/` 是构建产物（gitignore）；编辑器启动会自动清理，构建中跳过。
- **EmptyPkg 哨兵 tag**：`__EMPTY_PKG__` 只用于“命中零 bundle”，任何资源收集组都不得使用。
- **B1 已知边界**：客户端表包含全部分类，release 包会带上 test/pre 服务器地址；如需隐藏，需构建期按分类裁剪表。服务端暂无可用网关，服务器列表更新依赖 Config 资源热更。

## 验证

```bash
bash .claude/fu-unity-compile.sh          # .cs 改动后 0 错误
```

构建订单验证：用 `BuildEntry` 跑 `PkgOnly`/`EmptyPkg`，检查 `Logs/{buildId}/state.json` 六步与 `manifest.json`；真机用 `.claude/skills/fu-device-build` 的流程安装并看日志。

## 相关文档

- `Unity/Assets/Editor/README.md`：Editor 目录总览。
- `.claude/memory/feature-map/build.md`：功能 → 路径索引。
- `Docs/打包与代码裁剪学习笔记/`：裁剪、清单、APK 结构。
- `.claude/skills/fu-device-build/SKILL.md`：真机/模拟器出包验证。
- `.claude/plans/2026-12-06-build-roadmap.md`、`2026-12-06-runtime-server-selection-design.md`：构建里程碑与 B1 设计记录。
