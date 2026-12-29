# AOT 启动链

| 功能 | 路径 |
|---|---|
| 入口 MonoBehaviour | `Unity/Assets/Scripts/AOT/Launcher.cs` |
| 常驻相机栈与界面着色器预热 | `Unity/Assets/Scenes/Launcher.unity`、`Unity/Assets/Scripts/AOT/Launcher.cs`、`Unity/Assets/Rendering/UI.shadervariants` |
| 启动流程编排 | `AOT/Launch/LaunchProcess.cs`（有界重试 + 失败重试/退出） |
| 客户端启动配置与流程图 | `Docs/Client/架构设计/客户端启动配置架构与启动流程.md` |
| 启动界面 | `AOT/Launch/LaunchView.cs`、`ILaunchView.cs`（含启动失败对话框） |
| 启动资源加载 | `AOT/Launch/LaunchAssetHelper.cs` |
| 更新配置 | `AOT/Launch/UpdateConfig/` |
| AOT 本地化（进度条文本） | `AOT/Launch/Localization/LaunchLocalization.cs` |
| 全局设置 | `AOT/GameSetting.cs` |
| 环境/CDN 启动配置 | `AOT/EnvironmentConfig.cs` + 构建期生成 `Resources/EnvironmentConfig/EnvironmentConfig.asset`（环境编号、网关根地址、CDN） |
| 网关与运行期选服 | `AOT/EnvironmentConfig.cs`、`GameSetting` → Hotfix `Game/Network/GatewaySession.cs` 与 `ServerSelection.cs`，登录窗请求 `/directory` |
| AOT 日志 / 扩展 / 工具 | `AOT/Framework/{Log,Extension,Utility}/` |
| 热更入口（模块注册） | `Hotfix/HotfixLauncher.cs` |
| 热更程序集定义 | `Hotfix/Framework/HotFix.Framework.asmdef`（`HotFix.Framework`）、`Hotfix/HotFix.Game.asmdef`（`HotFix.Game`，覆盖根入口与 `Game/`） |
| 热更配置 Provider / 注册表注入 | Game 适配器 `Hotfix/Game/Config/`、`Game/AutoGen/Network/MessageRegistry.gen.cs`；`HotfixLauncher` 经 `SetConfigProvider` 等注入 |
| AOT 程序集定义 | `AOT/AOT.asmdef` |
| 热更 DLL 产物 | `Unity/Assets/Bundles/Code/`（`HotFix.Framework.dll.bytes`、`HotFix.Game.dll.bytes`；构建窗口底部「热更工具（排障）」→ 仅复制HotfixDLL -> Bundle目录） |
| AOT DLL 产物 | `Unity/Assets/Bundles/AOTCode/`（构建窗口底部「热更工具（排障）」→ 仅复制补充元数据AotDLL -> Bundle目录） |
| HybridCLR 配置 | `Unity/HybridCLRData/` |
| 服务端启动器 | `Server/FuFramework.Launcher/`（`quick_start-game.bat`） |
| 服务端发布入口 | `Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj`、`Server/docker-entrypoint.sh` |
| 服务端测试宿主 | `Server/FuFramework.Tests/ServerTests.cs`、`Docs/Server/测试与验收/服务器自动化测试说明.md` |

相关规则：`rules/architecture/project-structure.md`
