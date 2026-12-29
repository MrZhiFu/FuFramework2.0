# 功能地图 · 构建与热更产物

编辑器构建目录相对 `Unity/Assets/Editor/FuFramework/Common/Build/`，运行时相对 `Unity/Assets/Scripts/`，其他路径相对仓库根。排障见 `.claude/memory/traps-build.md`。

## 编辑器构建

| 功能 | 路径 |
|---|---|
| 构建窗口 | `Window/BuildWindow.cs`、`Window/BuildWindow.Settings.cs`、`Window/BuildWindow.Persist.cs`、`FuMenuPriority.Build.cs` |
| 请求与命令行 | `Orders/BuildRequest.cs`、`Orders/BuildEntry.cs` |
| 执行、校验与构建范围（含 EmptyPkg） | `Orders/BuildRunner.cs`、`Orders/BuildRunner.Validate.cs`、`Orders/BuildRunner.Scope.cs`、`Window/BuildWindow.Validate.cs` |
| 构建状态与清单 | `Orders/BuildState.cs`、`Orders/BuildStateStore.cs`、`Orders/BuildManifest.cs` |
| 构建公共步骤、请求与跨域续跑 | `ProductHelper/BuildProductHelper.cs`、`ProductHelper/BuildProductHelper.Requests.cs`、`ProductHelper/BuildProductHelper.Pending.cs` |
| Player、小游戏与脚本宏 | `ProductHelper/BuildProductHelper.Player.cs`、`ProductHelper/BuildProductHelper.MiniGame.cs`、`ProductHelper/BuildProductHelper.Symbols.cs` |
| 资源包、命名与加密 | `ProductHelper/BuildProductHelper.Resource.cs`、`Encryption/ResourceEncryptors.cs` |
| AOT 检查与热更复制 | `Aot/BuildAotChecker.cs`、`Hotfix/BuildHotfixHelper.cs`、`Window/BuildWindow.HotfixTools.cs` |
| 构建模式 | `Config/BuildModeConfig.cs`、`Config/BuildModeWindow.cs`、`Data/BuildModeConfig.asset` |
| 渠道、平台与环境配置 | `Catalog/BuildBaseConfig.cs`、`Catalog/BuildBaseConfig.Definitions.cs`、`Catalog/BuildBaseConfig.PlatformDefinition.cs`、`Data/BuildBaseConfig.asset`、`Config/BuildEnvironmentConfigWriter.cs` |
| 只读 Inspector | `Catalog/BuildBaseConfigInspector.cs`、`Config/BuildModeConfigInspector.cs` |
| 渠道档案、身份和图标 | `Catalog/BuildBaseConfigWindow.cs`、`Channel/BuildChannelIdentity.cs`、`Data/ChannelIcons/` |
| Android 签名 | `Catalog/BuildBaseConfig.Signing.cs` |
| 渠道 SDK 注入、校验与回滚 | `Channel/BuildChannelSdk.cs`、`Channel/BuildChannelSdk.Validate.cs`、`Orders/BuildRunner.ChannelSdk.cs` |
| 上传与回读 | `Upload/BuildUploader.cs`、`Upload/BuildUploader.Upload.cs`、`Upload/BuildUploader.Verify.cs` |
| 环境上传命令、CDN 清理配置与构建摘要 | `Catalog/BuildBaseConfigWindow.Platforms.cs`、`Catalog/BuildBaseConfigWindow.Commands.cs`、`Window/BuildWindow.Summary.cs` |
| 编辑器外部命令执行 | `Unity/Assets/Editor/FuFramework/Common/Misc/ExternalProcessRunner.cs` |
| 发布、版本与回滚 | `Upload/BuildUploader.Versions.cs`、`Upload/BuildUploader.PublishHistory.cs`、`Window/BuildWindow.Rollback.cs` |
| 灰度与远端配置 | `Upload/BuildUploader.Gray.cs`、`Upload/BuildUploader.RemoteConfig.cs` |
| 构建工具说明 | `README.md` |

## 运行时

| 功能 | 路径 |
|---|---|
| 资源包名、构建范围与环境 | `AOT/GameSetting.cs`、`AOT/EnvironmentConfig.cs` |
| 资源解密 | `AOT/Launch/Encryption/ResourceEncryption.cs`、`AOT/Launch/Encryption/ResourceDecryptors.cs`、`AOT/Launch/LaunchAssetHelper.cs` |
| 存档加密 | `Hotfix/Framework/Save/SaveModule.cs`、`Hotfix/Framework/Save/Storage/SaveFileStore.cs` |
| 启动与灰度分流 | `AOT/Launch/LaunchProcess.cs`、`AOT/Launch/UpdateConfig/GrayReleaseSelector.cs`、`AOT/Launch/UpdateConfig/LaunchStableId.cs`、`AOT/Launch/UpdateConfig/RemoteUpdateConfig.cs` |
| 运行期选服与重连 | `Hotfix/Game/Network/GatewaySession.cs`、`Hotfix/Game/Network/ServerSelection.cs`、`Hotfix/Game/Network/GameApiUrl.cs`、`Hotfix/Game/Network/ReconnectManager.cs` |
| 选服与角色列表 | `Hotfix/Game/UI/Login/WinLogin.cs`、`Hotfix/Game/UI/Login/WinPlayerList.cs` |
| 设备探针 | `Hotfix/Framework/DeviceProbe/` |

## 其他路径

| 功能 | 路径 |
|---|---|
| 编辑器启动设置 | `Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs` |
| 网关入口与编辑器环境 | `Data/BuildBaseConfig.asset`、`Config/BuildEnvironmentConfigWriter.cs`、`Unity/Assets/Editor/FuFramework/ModuleSetting/GameSettingInspector.cs` |
| 远端配置与渲染接口裁剪保护 | `Unity/Assets/link.xml` |
| 界面着色器变体收集与构建校验 | `Unity/Assets/Editor/FuFramework/Common/Rendering/UIShaderVariants*.cs`、`Unity/Assets/Rendering/UI.shadervariants` |
| 热更 DLL 与裁剪后 AOT 池 | `Unity/HybridCLRData/HotUpdateDlls/{平台}`、`Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}` |
| 进包产物 | `Unity/Assets/Bundles/Code/`、`Unity/Assets/Bundles/AOTCode/` |
| 研发服构建、导入、启动、打开后台、停服 | `Tools/ServerOps/README.md`、`Tools/ServerOps/{Build,Import,Start,OpenAdmin,Stop}.ps1` |
| 游戏服和网关容器 | `Server/docker-compose.yml`、`Server/Dockerfile.gateway`、`Tools/ServerOps/compose-gateway.example.json` |
| 研发后台部署与回归 | `Admin/Server/Deployment.cs`、`Admin/Server/smoke.py`、`Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md` |
| CI 与发布冒烟 | `Jenkinsfile`、`Tools/BuildSmoke/verify-release.ps1` |
| 空包冒烟与设备探针 | `.claude/fu-empty-pkg-smoke-test.sh`、`.claude/fu-device-probe.sh` |
| 渠道 SDK 测试 | `Tools/ChannelSdk/README.md`、`Tools/ChannelSdk/TestSdk/` |
| 出包与裁剪知识文档 | `Docs/Client/技术教程/打包与代码裁剪/`、`Docs/Client/技术教程/构建打包工具链/` |
| 开发包与装机验证 | `.claude/skills/fu-build-debug/SKILL.md`、`.claude/skills/fu-device-verify/SKILL.md` |
| 正式构建与发布 | `.claude/skills/fu-build-release/SKILL.md` |
