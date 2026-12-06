# 打包与代码裁剪学习笔记

> 学习向文档系列。每篇按 **What（是什么）→ Why（为什么这样设计）→ How（真实链路怎么走）** 展开，
> 篇末附自测题与参考答案，方便随学随考。
> 内容基于仓库真实文件（`BuildHotfixHelper.cs`、`HybridCLRSettings.asset`、`LaunchProcess.cs`、
> HybridCLR 插件源码 `Library/PackageCache/com.code-philosophy.hybridclr@*/`），可边读边对照。
>
> 事实基线：HybridCLR 8.12.0 · Unity 2022.3.33f1c1 · 热更程序集 Hotfix ·
> 结论经本仓库 14 包对照实验（2026-11-30 至 12-02）与目录机制排查（2026-12-02）实证。

## 篇目导航

| 篇 | 主题 | 关键词 |
|----|------|--------|
| [01 · 三份编译产物目录](01-三份编译产物目录.md) | 机制全景 | ScriptAssemblies / HotUpdateDlls / AssembliesPostIl2CppStrip、裁剪池、PatchedAOTAssemblyList 子集关系、化石残留 |
| [02 · PlayerSettings 裁剪与编译配置](02-PlayerSettings裁剪与编译配置.md) | 两个开关 | Managed Stripping Level 五档、IL2CPP Compiler Configuration 三档、反射误删风险 |
| [03 · link.xml 与 AOT 泛型](03-link.xml与AOT泛型.md) | 两种保命名单 | 保留单 vs 生产单、AOTGenericReferences 三区块、手补名单由来 |
| [04 · 打包配置与排障](04-打包配置与排障.md) | 定案与速查 | HybridCLRSettings 配置项、14 包对照实验、排障表、遗留核查项 |
| [05 · APK 里的原生世界](05-IL2CPP产物与执行模型.md) | IL2CPP 产物与执行模型 | libil2cpp.so / libunity.so / global-metadata、是否虚拟机、热更解释执行、Development 包体积实测 |

## 使用建议

- **学习路线**：01（先建立"哪些目录装了什么、谁消费谁"的地图）→ 02（两个 Player Settings 开关各管什么）→ 03（两种名单各防哪种崩溃）→ 04（项目定案与排障表）→ 05（APK 里各文件是什么、包为什么大）。
- **每篇内嵌自测题**：先做题，再对答案；答错回到对应小节重读。
- **排障直接查 04 篇速查表**：真机启动崩 `MissingMethodException` / `TypeLoadException` / `ExecutionEngineException` 时，按症状对表处理。

## 操作入口速览（改完代码 / 打包前）

- 构建设置：菜单 `FuFramework/Build/构建设置…`（编辑 `BuildProfile`：Debug/Release 的宏、IL2CPP 编译配置、裁剪级别、Android APK/AAB）。
- 启动期环境配置：`Assets/Resources/EnvironmentConfig/EnvironmentConfig.asset`（构建期生成：CDN、当前分类、选服策略；AOT 在 YooAsset 初始化前读取）；服务器列表在 Luban `Config/Excels/Tables/S-Server-c-服务器表.xlsx`（生成 `TbServer`）。
- 编译热更并复制产物：菜单 `FuFramework/Build/Compile And Copy Hotfix`（CompileDll → Copy Hotfix → Copy AOT，一步到位）。
- 单独复制：菜单 `FuFramework/Build/Copy Hotfix Code`（取源 `HybridCLRData/HotUpdateDlls/{平台}`）、`Copy AOT Code`（按 `PatchedAOTAssemblyList` 清单从当前平台裁剪池复制）。
- 重建资源包：菜单 `FuFramework/Build/<平台>/构建资源包`（YooAsset ScriptableBuildPipeline，复用窗口设置）。
- 全链一键：菜单 `FuFramework/Build/<平台>/Debug|Release`（应用模式设置 → 编译热更 → 复制 → 资源包 → Player；Debug 连 Test 环境、Release 连正式环境）。
  两阶段构建：菜单先改宏触发域重载并立即返回，构建在重载后自动续跑——秒返回属正常。
  构建前会校验构建环境的 CDN 根地址非空；服务器分类与默认服由 `TbServer` 表维护，运行期 `ServerSelection` 校验。
- 完整生成：`HybridCLR/Generate/All`（编译热更 DLL → link.xml → 方法桥 → AOTGenericReferences；**只在编辑器菜单手动跑，不要经 CLI 驱动**）。
- 出包顺序：DLL → 资源包 → APK（顺序反了会"热更行为与代码不符"，见 04 篇排障表）。

## 术语约定（贯穿全篇）

- **裁剪池 = `AssembliesPostIl2CppStrip/{target}`**（打包时 Unity 裁剪后的 AOT 程序集全量快照）。
- **保留单 = link.xml**（"别删哪些"）；**生产单 = AOTGenericReferences.cs 的 PatchedAOTAssemblyList**（"补哪些元数据"）。
- **化石 = 程序集结构变更后残留在只增不删目录里的旧产物**（如 2026-04 旧结构的 `FuFramework.*.Runtime.dll`）。
- **原生三层 = `libunity.so`（引擎）+ `libil2cpp.so`（IL2CPP 运行时与 AOT 代码）+ `global-metadata.dat`（类型信息）**，见 05 篇。
