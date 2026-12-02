# 功能地图 · 打包与热更产物

只做「功能 → 路径」索引；机制与排障见 `Docs/打包与代码裁剪学习笔记/`。

| 功能 | 路径 |
|---|---|
| 各平台出包（统一构建核心、平台守卫、签名自动填入、版本号自增） | `Unity/Assets/Editor/FuFramework/Common/BuildProduct/BuildProductHelper.cs` |
| 一键热更链（编译热更DLL→复制产物→重建资源包→APK） | `BuildProductHelper.CompileAndCopyHotfix` / `BuildProductHelper.BuildAndroidDevFull` |
| 资源包重建（YooAsset ScriptableBuildPipeline，复用窗口设置） | `BuildProductHelper.BuildResourceBundle` |
| 热更 DLL / AOT 补充元数据复制（清单驱动） | `Unity/Assets/Editor/FuFramework/Common/BuildHotfix/BuildHotfixHelper.cs` |
| HotFix.asmdef 编辑器兼容标记（打包/编译前置） | `Unity/Assets/Editor/FuFramework/Common/BuildProduct/HotFixAssemblyDefinitionHelper.cs`、`HotFixEditorCompilerHelper.cs` |
| 编辑器启动强制 PlayerSettings（含 Active Input Handling=Old） | `Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs` |
| 菜单优先级常量 | `Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs` |
| 热更编译产物（取源） | `Unity/HybridCLRData/HotUpdateDlls/{平台}` |
| 裁剪后 AOT 程序集池（AOTCode 取源） | `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{平台}` |
| 进包产物 | `Unity/Assets/Bundles/Code/`（热更 DLL）、`Unity/Assets/Bundles/AOTCode/`（AOT 元数据） |
| 出包与裁剪知识文档 | `Docs/打包与代码裁剪学习笔记/` |
| 真机/模拟器出包验证流程 | `.claude/skills/fu-device-build/SKILL.md` |
| 设备探针（进程内跑 C# 探针） | `.claude/fu-device-probe.sh`、`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/` |
