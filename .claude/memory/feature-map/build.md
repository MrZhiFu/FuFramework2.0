# 功能地图 · 构建与热更产物

只做「功能 → 路径」索引；机制与排障见 `Docs/打包与代码裁剪学习笔记/`。

> `Common/Build/` 已按职责分类：`Catalog/`、`Orders/`、`ProductHelper/`、`Window/`、`Channel/`、`Config/`、`Hotfix/`、`Data/`；下表路径已按新子目录更新。

| 功能 | 路径 |
|---|---|
| 构建公共步骤（模式设置 / 热更 / 资源 / Player） | `Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.cs`（核心）、`.Player.cs`（Player 构建）、`.Resource.cs`（资源包）、`.Pending.cs`（跨域重载续跑）、`.Requests.cs`（请求接入的 internal 包装） |
| 单窗口构建入口（阶段 2 唯一菜单） | `Build/Window/BuildWindow.cs`、`BuildWindow.Settings.cs`、`BuildWindow.Persist.cs`（菜单 `FuFramework/Build`；拼 `BuildRequest` 调 `BuildRunner`；旧菜单已移除） |
| 构建请求（BuildRequest）与执行器 | `Build/Orders/BuildRequest.cs`、`Build/Orders/BuildRunner.cs`（+ `Build/Orders/BuildRunner.Scope.cs` 范围逻辑）；支持范围 `PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg`（管线中不适用步骤标 `skipped`）、`buildNumber` 锁定 versionCode（未给号默认不自增，沿用构建前值）、`outputKind` 指定 Apk/Aab（为空时用平台定义默认，当前 Android 为 APK）、`firstPackagePartial` + `firstPackageTags`（仅 PkgAndRes：部分首包按收集组 tag 只内置命中 bundle，其余 CDN 热更；选部分必须填标签）；CLI 入口 `Build/Orders/BuildEntry.cs`（窗口内「导入/导出构建请求」）；batchmode：`-executeMethod …BuildFromCommandLine -buildRequest <json>`，域重载由 Pending 续跑并写退出码（**不能带 -quit**） |
| 构建状态与产物清单 | `Build/Orders/BuildState.cs`、`Build/Orders/BuildStateStore.cs`（`Logs/{buildId}/state.json`）、`Build/Orders/BuildManifest.cs`（产物旁 `manifest.json`，新增 `resourcePath/resourceSize/resourceFileCount`；ResOnly 时 `artifactPath` 指向资源目录） |
| 资源包名唯一来源 | `AOT/GameSetting.cs` 的 `DEFAULT_PACKAGE_NAME` 常量（原 Inspector 序列化字段已删）；`BuildProductHelper.Resource.cs` 构建包名、`BuildUploader.cs` 的目录/指针/清单匹配模式均引用它；`BuildRunner.ValidateRequest` 调 `TryValidatePackageConfiguration` 校验收集器包含该包（多包时只构建它并警告） |
| 渠道/环境数据表（服务器列表已移至 Luban `TbServer`） | `Build/Catalog/BuildBaseConfig.cs`、`Build/Catalog/BuildBaseConfig.Definitions.cs` + `Build/Data/BuildBaseConfig.asset`；`BuildPlatformDefinition` 的 `PlatformId` 由 `BuildTarget` 自动派生（窗口只读，必须与运行时 `UtilityAOT.Application.PlatformName` 一致），`Adapter` 仅 WebGL 目标显示（构建流程未读取） |
| 配置 SO 只读 Inspector 守卫 | `Build/Catalog/BuildBaseConfigInspector.cs`、`Build/Config/BuildModeConfigInspector.cs` |
| 构建配置源（内置 Debug/Release + 自定义模式；宏/编译器/裁剪） | `Build/Config/BuildModeConfig.cs` + `Build/Data/BuildModeConfig.asset`；窗口 `Build/Config/BuildModeWindow.cs`（构建窗口按钮打开） |
| 小游戏骨架（依赖检查 + 转换待接入，暂无窗口入口） | `Build/ProductHelper/BuildProductHelper.MiniGame.cs` |
| 一键热更产物（编译热更DLL→复制 Hotfix/AOT，不出包） | `BuildProductHelper.CompileAndCopyHotfix`（构建窗口最底部「热更工具（排障）」） |
| 窗口/请求完整构建（AOT 检查→热更→资源包→Player→可选上传/发布） | `Build/Orders/BuildRunner.cs`（步骤 `prepare → channelSdk → aot → hotfix → resource → player → manifest → upload → publish`，upload/publish 按请求开关） |
| 资源包上传 / 发布 / 回滚 | `Build/Upload/BuildUploader.cs`（主类，partial）+ `.Upload.cs`（本地上传/回读校验/外部命令/清理命令）+ `.Versions.cs`（按平台+环境枚举已上传版本，过滤 disabled）+ `.PublishHistory.cs`（`versions.json` 状态与回滚）+ `.Gray.cs`（gray/disabled 发布语义）+ `.RemoteConfig.cs`（RemoteUpdateConfig.json 生成/上传）+ `.Verify.cs`（上传回读校验、CDN 清理）；发布时生成并上传 `RemoteUpdateConfig.json`（含独立备用地址）；回滚面板与 CLI 都只允许当前环境「已上传且未 disabled」的版本；请求字段 `upload` / `publish` / `publishStatus`；窗口「上传与发布」区与回滚面板；CLI `BuildEntry.PublishFromCommandLine`（`-publishVersion` / `-platform` / `-environment` / `-publishStatus` / `-grayRatio` / `-graySalt` / `-grayWhitelist`） |
| 资源加密（构建期 + 运行期） | 构建：`Build/Encryption/ResourceEncryptors.cs`、`BuildProductHelper.Resource.cs`、`Build/Config/BuildEnvironmentConfigWriter.cs`；运行期：`AOT/Launch/Encryption/ResourceEncryption.cs`、`ResourceDecryptors.cs`、`LaunchAssetHelper.cs`；配置字段：`BuildPlatformDefinition.m_encryptResources`、`BuildBaseConfig.m_resourceEncryptionKeyEnv`（只存环境变量名，默认 `FU_RESOURCE_ENCRYPTION_KEY`）、`EnvironmentConfig` 的加密算法/密钥 |
| 存档加密（构建期注入） | 配置：`BuildPlatformDefinition.m_encryptSaves`、`BuildBaseConfig.m_saveEncryptionKeyEnv`（只存环境变量名，默认 `FU_SAVE_ENCRYPTION_KEY`）；构建烘焙：`BuildEnvironmentConfigWriter` → `EnvironmentConfig.SaveEncryptionKey`；运行期：`SaveModule.OnInit` 读取该密钥、`SaveFileStore` 负责 AES/头/CRC；`GameSetting`/Launcher 场景不保存存档配置 |
| 灰度发布与分流 | 发布：`BuildUploader.cs`（gray 只写配置、release 先清灰度再切指针、disabled 记录并禁止再次发布）、`BuildRequest.cs` 的 `publishStatus/grayRatio/graySalt/grayWhitelist`、`BuildWindow.Rollback.cs` 回滚面板、`BuildEntry.cs` CLI；运行期：`AOT/Launch/UpdateConfig/GrayReleaseSelector.cs`、`LaunchStableId.cs`、`LaunchProcess.cs`、`RemoteUpdateConfig.cs`；`versions.json` 记录状态供禁用/审计 |
| CI 与发布冒烟 | 仓库根 `Jenkinsfile`（参数化构建、平台名映射、归档 state/manifest）；`Tools/BuildSmoke/verify-release.ps1`（更新配置 → 版本指针 → 清单 CRC32 比对，含灰度清单） |
| AOT 补充元数据自动检查/生成 | `Build/Aot/BuildAotChecker.cs`（池缺失或比 `link.xml` / `Scripts/AOT` 源码 / HybridCLRSettings 旧时执行 `HybridCLR/Generate/All`）；BuildRunner 的 `aot` 步骤 |
| 资源包命名（内容寻址） | `BuildProductHelper.Resource.cs`：`FileNameStyle` 显式 `BundleName_HashName`（不读本机 EditorPrefs，保证多机/CI 一致） |
| 资源包重建（YooAsset ScriptableBuildPipeline） | `BuildProductHelper.BuildResourceBundle`（窗口选择 ResOnly 或代码调用；沿用窗口持久化设置）；Runner 路径显式传 `EBundledCopyOption`（PkgOnly/PkgAndRes=ClearAndCopyAll、ResOnly=None），并同时显式 `ClearBuildCacheFiles=false`（保留历史版本目录与 `OutputCache`），PkgOnly 构建后删除 CDN 版本目录（保留 OutputCache）；EmptyPkg=ClearAndCopyByTags + BundledCopyParams="__EMPTY_PKG__"（哨兵 tag，任何收集组不得使用），保留 CDN 目录并写 resourcePath |
| EmptyPkg 空包（内置无 bundle，强制 HostPlay） | `Build/Orders/BuildRunner.Scope.cs`（CopyByTags+哨兵 tag）、`Build/ProductHelper/BuildProductHelper.Resource.cs`（BundledCopyParams 重载）、`Assets/Scripts/AOT/GameSetting.cs`（BUILD_SCOPE_EMPTY_PKG → HostPlay）；CDN 由构建窗口勾「上传+发布」（或请求 `upload` / `publish`）完成，发布同时生成并上传 `RemoteUpdateConfig.json`（旧 `stage-empty-pkg.ps1` 已删除）；验收 `.claude/fu-empty-pkg-smoke-test.sh`（取最新产物 → 检查 CDN 配置 → 装包/清数据/启动 → 断言 Hotfix 加载）；AOT 远端配置 DTO 由 `Assets/link.xml` 对 `AOT.Launch.UpdateConfig.RemoteUpdateConfig` 做 `preserve="all"`（IL2CPP 裁剪会删反射 setter） |
| 构建范围脚本宏（运行模式） | `Build/Orders/BuildRunner.Scope.cs` 的 `BuildScopeDefines`：EmptyPkg→`BUILD_SCOPE_EMPTY_PKG`、PkgAndRes→`BUILD_SCOPE_PKG_AND_RES`（常量在 `BuildProductHelper`）；`Assets/Scripts/AOT/GameSetting.cs` 的 `PlayMode` 对两宏返回 `HostPlayMode`，其余 `OfflinePlayMode`。HostPlay 启动先请求 `RemoteUpdateConfig.json`，失败弹重试/退出（无离线兜底），纯离线只能用 PkgOnly |
| 运行时环境配置（CDN/当前分类/策略/下载调参） | AOT `EnvironmentConfig.cs`（含 CDN、分类、策略，以及按平台烘焙的下载并发/重试/时间切片）；构建期 `Build/Config/BuildEnvironmentConfigWriter.cs` 生成 `Resources/EnvironmentConfig/EnvironmentConfig.asset`（player 后删除，gitignore）；平台调参字段在 `BuildBaseConfig.Definitions.cs` 的 `BuildPlatformDefinition`，编辑器 Play 无烘焙时用 `GameSetting.DEFAULT_*`（10/3/30）；编辑器无烘焙时分类取 `GameSetting.EDITOR_CATEGORY_PREF_KEY` |
| 运行期选服（B1：Luban 表 + 构建期烘焙） | 表 `Config/Excels/Tables/S-Server-c-服务器表.xlsx` → `TbServer`（`Category` 为 `EServerCategory` 枚举）；Hotfix `Game/Network/ServerSelection.cs`（分类过滤/IsDefault/持久化/HTTP+TCP）；`WinLogin.cs`（选服列表）、`GameApiUrl.cs`（HTTP 根）、`WinPlayerList.cs`/`ReconnectManager.cs`（TCP）；编辑器分类下拉 `Editor/FuFramework/ModuleSetting/GameSettingInspector.cs` |
| 热更 DLL / AOT 补充元数据复制（清单驱动） | `Unity/Assets/Editor/FuFramework/Common/Build/Hotfix/BuildHotfixHelper.cs` |
| 编辑器启动强制 PlayerSettings（含 Active Input Handling=Old） | `Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs` |
| 菜单优先级常量（构建段仅 BUILD_WINDOW） | `Unity/Assets/Editor/FuFramework/Common/Build/FuMenuPriority.Build.cs` |
| 热更编译产物（取源） | `Unity/HybridCLRData/HotUpdateDlls/{平台}` |
| 裁剪后 AOT 程序集池（AOTCode 取源） | `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}` |
| 进包产物 | `Unity/Assets/Bundles/Code/`（热更 DLL）、`Unity/Assets/Bundles/AOTCode/`（AOT 元数据） |
| 出包与裁剪知识文档 | `Docs/打包与代码裁剪学习笔记/` |
| 构建系统设计与学习文档 | `Docs/构建打包工具链学习笔记/` |
| Build 工具目录说明 | `Unity/Assets/Editor/FuFramework/Common/Build/README.md` |
| Debug/开发版出包流程 | `.claude/skills/fu-build-debug/SKILL.md` |
| 真机/模拟器装机验证流程 | `.claude/skills/fu-device-verify/SKILL.md` |
| 正式包构建发布流程（窗口/CLI/Jenkins） | `.claude/skills/fu-build-release/SKILL.md` |
| 设备探针（进程内跑 C# 探针） | `.claude/fu-device-probe.sh`、`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/` |
| 渠道身份（包名/应用名/Android+iOS 图标/Android 签名）应用与恢复 | `Build/Channel/BuildChannelIdentity.cs`；启动与构建结束恢复 default 渠道 |
| 渠道/签名档案编辑窗口 | `Build/Catalog/BuildBaseConfigWindow.cs`（构建窗口按钮打开；含 SDK 哈希一键重算、平台白名单勾选） |
| 渠道图标占位素材 | `Build/Data/ChannelIcons/default.png`、`huawei.png` |
| Android 签名档案（密码只存环境变量名） | `Build/Catalog/BuildBaseConfig.Signing.cs` + `Build/Data/BuildBaseConfig.asset` 的 `m_signingProfiles` |
| 脚本宏合并（受管宏 + 变体宏 + 渠道宏） | `Build/ProductHelper/BuildProductHelper.Symbols.cs`、`Build/ProductHelper/BuildProductHelper.Requests.cs` |
| 渠道 SDK 注入与回滚（AAR/JAR/Manifest） | `Build/Channel/BuildChannelSdk.cs`（注入 / 回滚 / 启动与退出清理 / 哈希锁定）；`Build/Orders/BuildRunner.cs` 的 `channelSdk` 步骤；锁定值在 `Build/Data/BuildBaseConfig.asset` 的 `m_sdkPackageHashes`（与 `m_sdkPackages` 同序，空=不锁定） |
| 渠道 SDK 测试素材与说明 | `Tools/ChannelSdk/README.md`、`Tools/ChannelSdk/TestSdk/`（huawei-test.aar / .zip） |
