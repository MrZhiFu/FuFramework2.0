---
paths:
  - "Unity/Assets/Scripts/**"
---

# 项目结构

## AOT / 热更双层（HybridCLR）

| 层 | 目录 | 内容 | 可热更 |
|---|---|---|---|
| AOT | `Unity/Assets/Scripts/AOT/` | `Launcher.cs`、`Launch/`（LaunchProcess/LaunchView/ILaunchView/LaunchAssetHelper/UpdateConfig/UI/Localization）、`Framework/`（Extension/Log/Rendering/Utility）、`GameSetting.cs`、`EnvironmentConfig.cs`（启动期 CDN/当前分类/策略，构建期生成到 `Resources/EnvironmentConfig/`） | 否，随包 |
| 热更 | `Unity/Assets/Scripts/Hotfix/` | 全部框架模块 + 全部游戏逻辑 | 是，加载 DLL |

**铁律：AOT 绝不能引用 Hotfix**；热更可引用 AOT。AOT 不含任何框架模块注册代码。

热更拆成**两个程序集**（依赖单向：`HotFix.Game → HotFix.Framework`，Framework 不得编译期引用 Game 或游戏生成表/协议类）：

| 程序集 | asmdef | 目录/范围 |
|---|---|---|
| `HotFix.Framework` | `Hotfix/Framework/HotFix.Framework.asmdef` | `Hotfix/Framework/**`（框架模块、Core、DeviceProbe 等） |
| `HotFix.Game` | `Hotfix/HotFix.Game.asmdef`（根目录，覆盖 `HotfixLauncher.cs` 与 `Hotfix/Game/**`） | 游戏逻辑、`Game/AutoGen/**`、`Game/Config/`（配置 Provider 实现） |

跨层边界：Framework 用到的配置表行/枚举通过 **Provider 接口**（`IUIConfigProvider`/`IGuideConfigProvider`/`IRedDotConfigProvider`/`ISoundConfigProvider`/`IEntityConfigProvider`/`ILocalizationTable`）由 Game 层 `Game/Config/` 适配器实现、`HotfixLauncher` 注入（模块 `SetConfigProvider`/`SetUIConfigProvider`/`SetLocalizationTable`）；协议注册表由 Game 侧生成的 `Game/AutoGen/Network/MessageRegistry.gen.cs` 实现 `IMessageRegistryProvider` 经 `NetworkModule.SetRegistryProvider` 注入。Framework 用到的配置枚举由 Luban `fw` 分组生成到 `Framework/Config/AutoGen/`（命名空间 `Hotfix.Framework.Config`），`cs-bin` 不再生成副本。

构建产物：AOT 补充元数据按 `AOTGenericReferences.PatchedAOTAssemblyList` 清单从 `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}/` 复制到 `Assets/Bundles/AOTCode/`；热更 DLL 为 `HotFix.Framework.dll` + `HotFix.Game.dll`（先 Framework 后 Game 加载），从 `Unity/HybridCLRData/HotUpdateDlls/{平台}/` 复制到 `Assets/Bundles/Code/`，均为 `.bytes` 供 YooAsset 分发。入口为构建窗口 `FuFramework/Build` 最底部的「热更工具（排障）」：更新热更代码产物 -> Bundle目录 / 仅复制HotfixDLL -> Bundle目录 / 仅复制补充元数据AotDLL -> Bundle目录（实现见 `BuildProductHelper.cs` / `BuildHotfixHelper.cs`）。

## 热更框架模块

`Unity/Assets/Scripts/Hotfix/Framework/` 下每个模块一个目录。模块清单与注册顺序以 `HotfixLauncher.cs` 的 `RegisterBaseModules()` 和 `RegisterFeatureModules()` 为准，见 [模块边界](module-boundary.md#注册位置与顺序)。场景渲染与画质切换由热更模块 `Framework/Rendering/` 管理，常驻相机与 URP 接口由 `AOT/Framework/Rendering/` 提供。

`Core/` 存放模块基座（ModuleBase/ModuleManager/GameDriven），不是业务模块。

## 引导系统（Guide）

- 配置表：`Config/Excels/Tables/G-GuideGroup-c-引导组表.xlsx`（`TbGuideGroup`、枚举 `EGuideType`/`EGuideSaveType`/`EGuideTriggerType`、bean `GuideTrigger`）、`G-GuideStep-c-引导步骤表.xlsx`（`TbGuideStep`）、`G-Dialogue-c-对话表.xlsx`（`TbDialogue`、枚举 `EDialoguePosition`）。
- 框架：`Hotfix/Framework/Guide/`（`GuideModule` 触发/排队/调度、`GuideRunner` 行为树运行时、`IGuidePersistence` 持久化接口、`Event/` 事件参数）；全局动作槽位在 `Hotfix/Framework/ActionScheduler/`（`ActionSchedulerModule`、`EActionPriority`、`ActionSlotGrantedEventArgs`）。
- Game 层：`Hotfix/Game/Guide/Data/`（`GuidanceData`/`DialogueData`）、`Hotfix/Game/Guide/GuiPathFinder.cs`、`Hotfix/Game/Guide/Nodes/`（AkiBT 节点）、`Hotfix/Game/UI/Guide/`（`WinGuidance`/`WinDialogue`/`WinWaitSecondsMask`）、`Hotfix/Game/Save/GuidePersistence.cs`、`SaveKeys.Guide`、`LocalData/Guide.proto`（`GuideSave`）。
- 行为树：`Unity/Assets/Bundles/BT/Guide_*.asset`（YooAsset 收集组 `BT`）；`HotFix.Framework` 与 `HotFix.Game` 两个 asmdef 均引用 `Kurisu.AkiBT`。

## 游戏层

`Unity/Assets/Scripts/Hotfix/Game/`：`AutoGen/`（生成代码：Tables/Proto/{Network,LocalData}/MessageIds/Network/UI）、`Config/`（框架配置 Provider 的 Game 适配器）、`Events/`（事件定义）、`Model/`（业务数据）、`Network/`（协议处理与会话流）、`Save/`（存档键与模块持久化实现）、`UI/`（界面）、`Manager_ToDelete/`（**待删除的旧实现，勿照抄其中写法**）。

## 程序集

- 用 `.asmdef` 定义。项目自有：`AOT.asmdef`、`HotFix.Framework.asmdef`、`HotFix.Game.asmdef`、`Unity.Editor.asmdef`；第三方另带 asmdef（`ProtoBuffer.Runtime.asmdef`、`FairyGUI.asmdef`、`UnityWebSocket.Runtime.asmdef`、`Kurisu.AkiBT.asmdef`、SRDebugger/NiceVibrations 等）。
- **热更拆 `HotFix.Framework` / `HotFix.Game` 两个程序集**（见上）；`Hotfix/Framework/` 不再包含跨层具体配置/协议类型。不拆 Runtime/Editor 子程序集（磁盘上残留的 `FuFramework.*.Runtime.csproj` 为历史产物，非现行结构）。
- Editor 工具集中在 `Assets/Editor/`，归 `Unity.Editor` 程序集。

## 三方与工具

- 第三方：`Unity/Assets/3rdPlugins/`（FairyGUI、SRDebugger、NiceVibrations、GoogleProtocolBuffers、WebSocket、AkiBT）。
- 配置表源：`Config/Excels/`；生成代码到 `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/`（框架共享枚举 `fw` 分组生成到 `Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/`）。
- 协议源：`Protobuf/Proto/Network/`（网络）、`Protobuf/Proto/LocalData/`（存档）；导出 `Proto2CsExport-All.bat`（必须带 `ci` 参数，另有 `Proto2CsExport-LocalData.bat`）。
- Unity 版本 2022.3.33f1c1，关键依赖包括 URP、YooAsset、HybridCLR、UniTask、FairyGUI、protobuf-net、PrimeTween、Newtonsoft.Json。包依赖版本以 `Unity/Packages/manifest.json` 为准。
- 项目**无自动化测试套件**，验证走 Unity Editor 实机 + `bash .claude/fu-unity-compile.sh`。

## 平台与宏

条件编译 `#if UNITY_EDITOR` / `#if UNITY_WEBGL` 等；自定义宏经 `FuFramework/MiniGame/{WeChat,DouYin}/{Open,Close}`、`FuFramework/日志设置/*`、`FuFramework/网络/网络类型设置/*`、`FuFramework/SRDebugger工具/*` 等菜单管理（`ENABLE_WECHAT_MINI_GAME`、`ENABLE_DOUYIN_MINI_GAME` 等）；Debug/Release 整组宏（含 `BUILD_ENV_TEST`/`BUILD_ENV_RELEASE`）由 `BuildModeConfig` 管理。日志分级宏：`ENABLE_LOG`、`ENABLE_INFO_LOG`、`ENABLE_DEBUG_AND_ABOVE_LOG`。

## 模块文档

每个模块有 `README.md`：`Unity/Assets/Scripts/Hotfix/Framework/<模块>/README.md`。改模块前先读它。

## 资源导入与 `.meta`（硬规则）

- **禁止手写 `.meta`**（含“复制模板改 GUID”）。新增/拆分 `.cs` 后不要创建 meta；运行 `bash .claude/fu-unity-compile.sh`（内部 `refresh_assets`）或让 Unity 聚焦触发导入，由 Unity 生成 GUID 与导入设置。
- 删除文件时其 `.meta` 一并删除；发现手写 meta，删除后让 Unity 重新生成即可。
- 原因：`.meta` 的 GUID 与导入设置必须由 Unity 资产管线生成；手写 GUID 可能与既有资产冲突、格式不完整，导致场景/预制体引用与导入状态失真。该问题曾一次性出现 34 个手写 meta，已全部删除并由 Unity 重生。
