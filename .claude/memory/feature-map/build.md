# 功能地图 · 打包与热更产物

只做「功能 → 路径」索引；机制与排障见 `Docs/打包与代码裁剪学习笔记/`。

| 功能 | 路径 |
|---|---|
| 平台×模式（Debug/Release）统一出包 | `Unity/Assets/Editor/FuFramework/Common/Build/BuildProductHelper.cs`（核心）、`.Menus.cs`（菜单）、`.Player.cs`（Player 构建）、`.Resource.cs`（资源包）、`.Pending.cs`（跨域重载续跑）、`.Requests.cs`（订单接入的 internal 包装） |
| 构建订单（BuildRequest）与执行器 | `Build/BuildRequest.cs`、`Build/BuildRunner.cs`（+ `Build/BuildRunner.Scope.cs` 范围逻辑）；支持范围 `PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg`（六步中不适用步骤标 `skipped`）、`buildNumber` 锁定 versionCode（未给号默认不自增，沿用构建前值）、`outputKind` 指定 Apk/Aab（为空时 Android 跟随 `BuildProfile.AndroidBuildAab`，其余平台用默认）；CLI/菜单入口 `Build/BuildEntry.cs`（`FuFramework/Build/构建订单（JSON）…`）；batchmode：`-executeMethod …BuildFromCommandLine -buildRequest <json>`，域重载由 Pending 续跑并写退出码（**不能带 -quit**） |
| 构建状态与产物清单 | `Build/BuildState.cs`、`Build/BuildStateStore.cs`（`Logs/{buildId}/state.json`）、`Build/BuildManifest.cs`（产物旁 `manifest.json`，新增 `resourcePath/resourceSize/resourceFileCount`；ResOnly 时 `artifactPath` 指向资源目录） |
| 渠道/环境/服务器数据表 | `Build/BuildCatalog.cs`、`Build/BuildCatalog.Definitions.cs` + `BuildCatalog.asset` |
| 构建配置源（模式开关/宏/编译器/裁剪/Android 产物形态） | `Build/BuildProfile.cs` + `BuildProfile.asset`；窗口 `Build/BuildSettingsWindow.cs`（菜单 `FuFramework/Build/构建设置…`） |
| 小游戏骨架（依赖检查 + 转换待接入） | `Build/BuildProductHelper.MiniGame.cs` |
| 一键热更链（编译热更DLL→复制产物→重建资源包→Player） | `BuildProductHelper.CompileAndCopyHotfix` / `BuildProductHelper.BuildPlatform` |
| 资源包重建（YooAsset ScriptableBuildPipeline） | 菜单路径 `BuildProductHelper.BuildResourceBundle`（`FuFramework/Build/<平台>/构建资源包`，沿用窗口持久化设置）；Runner 路径显式传 `EBundledCopyOption`（PkgOnly/PkgAndRes=ClearAndCopyAll、ResOnly=None），并同时显式 `ClearBuildCacheFiles=false`（保留历史版本目录与 `OutputCache`），PkgOnly 构建后删除 CDN 版本目录（保留 OutputCache）；EmptyPkg=ClearAndCopyByTags + BundledCopyParams="__EMPTY_PKG__"（哨兵 tag，任何收集组不得使用），保留 CDN 目录并写 resourcePath |
| EmptyPkg 空包（内置无 bundle，强制 HostPlay） | `Build/BuildRunner.Scope.cs`（CopyByTags+哨兵 tag）、`Build/BuildProductHelper.Resource.cs`（BundledCopyParams 重载）、`Assets/Scripts/AOT/GameSetting.cs`（BUILD_SCOPE_EMPTY_PKG → HostPlay）、`Tools/HttpCDN/stage-empty-pkg.ps1`（`-NoUpdateTips` 供自动化）；验收 `.claude/fu-empty-pkg-accept.sh`（取最新产物 → stage → 装包/清数据/启动 → 断言 Hotfix 加载）；AOT 远端配置 DTO 由 `Assets/link.xml` 对 `AOT.Launch.UpdateConfig.RemoteUpdateConfig` 做 `preserve="all"`（IL2CPP 裁剪会删反射 setter） |
| 运行时环境配置（环境/服务器/TCP/CDN） | `Unity/Assets/Scripts/AOT/GameSettingConfig.cs` + `Assets/Resources/GameSetting/GameSettingConfig_{Local|Test|Release}.asset`；TCP 地址经 `GameSetting.TryGetServerTcpUri` 供登录/重连使用 |
| 热更 DLL / AOT 补充元数据复制（清单驱动） | `Unity/Assets/Editor/FuFramework/Common/Build/BuildHotfixHelper.cs` |
| 编辑器启动强制 PlayerSettings（含 Active Input Handling=Old） | `Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs` |
| 菜单优先级常量 | `Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs` |
| 热更编译产物（取源） | `Unity/HybridCLRData/HotUpdateDlls/{平台}` |
| 裁剪后 AOT 程序集池（AOTCode 取源） | `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}` |
| 进包产物 | `Unity/Assets/Bundles/Code/`（热更 DLL）、`Unity/Assets/Bundles/AOTCode/`（AOT 元数据） |
| 出包与裁剪知识文档 | `Docs/打包与代码裁剪学习笔记/` |
| 构建系统设计与学习文档 | `Docs/构建打包工具链学习笔记/` |
| 真机/模拟器出包验证流程 | `.claude/skills/fu-device-build/SKILL.md` |
| 设备探针（进程内跑 C# 探针） | `.claude/fu-device-probe.sh`、`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/` |
| 渠道身份（包名/应用名/Android+iOS 图标/Android 签名）应用与恢复 | `Build/BuildChannelIdentity.cs`；启动与构建结束恢复 default 渠道 |
| 渠道/签名档案编辑窗口 | `Build/BuildCatalogWindow.cs`（菜单 `FuFramework/Build/渠道与签名…`） |
| 渠道图标占位素材 | `Build/ChannelIcons/default.png`、`huawei.png` |
| Android 签名档案（密码只存环境变量名） | `Build/BuildCatalog.Signing.cs` + `BuildCatalog.asset` 的 `m_signingProfiles` |
| 脚本宏合并（受管宏 + 变体宏 + 渠道宏） | `Build/BuildProductHelper.Symbols.cs`、`BuildProductHelper.Requests.cs` |
| 渠道 SDK 注入与回滚（AAR/JAR/Manifest） | `Build/BuildChannelSdk.cs`（注入 / 回滚 / 启动与退出清理 / 哈希锁定）；`Build/BuildRunner.cs` 的 `channelSdk` 步骤；锁定值在 `BuildCatalog.asset` 的 `m_sdkPackageHashes`（与 `m_sdkPackages` 同序，空=不锁定） |
| 渠道 SDK 测试素材与说明 | `Tools/ChannelSdk/README.md`、`Tools/ChannelSdk/TestSdk/`（huawei-test.aar / .zip） |
