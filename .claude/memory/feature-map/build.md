# 功能地图 · 打包与热更产物

只做「功能 → 路径」索引；机制与排障见 `Docs/打包与代码裁剪学习笔记/`。

| 功能 | 路径 |
|---|---|
| 平台×模式（Debug/Release）统一出包 | `Unity/Assets/Editor/FuFramework/Common/Build/BuildProductHelper.cs`（核心）、`.Menus.cs`（菜单）、`.Player.cs`（Player 构建）、`.Resource.cs`（资源包）、`.Pending.cs`（跨域重载续跑） |
| 构建配置源（模式开关/宏/编译器/裁剪/Android 产物形态） | `Build/BuildProfile.cs` + `BuildProfile.asset`；窗口 `Build/BuildSettingsWindow.cs`（菜单 `FuFramework/Build/构建设置…`） |
| 小游戏骨架（依赖检查 + 转换待接入） | `Build/BuildProductHelper.MiniGame.cs` |
| 一键热更链（编译热更DLL→复制产物→重建资源包→Player） | `BuildProductHelper.CompileAndCopyHotfix` / `BuildProductHelper.BuildPlatform` |
| 资源包重建（YooAsset ScriptableBuildPipeline，复用窗口设置） | `BuildProductHelper.BuildResourceBundle`（菜单 `FuFramework/Build/<平台>/构建资源包`） |
| 运行时环境配置（环境/服务器/CDN） | `Unity/Assets/Scripts/AOT/GameSettingConfig.cs` + `Assets/Resources/GameSetting/GameSettingConfig_{Local|Test|Release}.asset` |
| 热更 DLL / AOT 补充元数据复制（清单驱动） | `Unity/Assets/Editor/FuFramework/Common/Build/BuildHotfixHelper.cs` |
| 编辑器启动强制 PlayerSettings（含 Active Input Handling=Old） | `Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs` |
| 菜单优先级常量 | `Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs` |
| 热更编译产物（取源） | `Unity/HybridCLRData/HotUpdateDlls/{平台}` |
| 裁剪后 AOT 程序集池（AOTCode 取源） | `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}` |
| 进包产物 | `Unity/Assets/Bundles/Code/`（热更 DLL）、`Unity/Assets/Bundles/AOTCode/`（AOT 元数据） |
| 出包与裁剪知识文档 | `Docs/打包与代码裁剪学习笔记/` |
| 真机/模拟器出包验证流程 | `.claude/skills/fu-device-build/SKILL.md` |
| 设备探针（进程内跑 C# 探针） | `.claude/fu-device-probe.sh`、`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/` |
