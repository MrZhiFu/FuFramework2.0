# 07 · DHE：差别混合执行（旗舰版）

> 本篇范围：DHE 是什么、原理、为什么当前项目用不了、旗舰版怎么用。
> 事实来源：HybridCLR 官方旗舰版手册、包 README、本地 `HybridCLRData` 源码检索、
> `com.code-philosophy.hybridclr@8.12.0`。
> 结论先行：**当前项目是社区版，不能使用 DHE。**

---

## 一、What：DHE 是什么，当前项目能不能用

### 1.1 定义

DHE（Differential Hybrid Execution，差别混合执行）是 HybridCLR 旗舰版（Ultimate/商业版）的能力：

- 主包构建时，把热更程序集**同时以 AOT 形式编译进主包**；
- 每次热更，离线比较新旧 DLL，生成**函数级差异**（哪些函数改了/新增了）；
- 运行时按函数分流：
  - **未改动**的函数：直接调用主包里的 AOT 机器码；
  - **变更/新增**的函数：走解释器。

官方澄清：“零损耗”不等于所有热更代码与 AOT 同速——**纯新增函数仍然是解释执行**，
只有未改动的已有方法保持 AOT 原生速度。

### 1.2 当前项目为什么用不了

| 证据 | 结论 |
|---|---|
| 项目安装的是 `com.code-philosophy.hybridclr` **8.12.0**（社区版） | 非旗舰版 |
| 包 `Data~` 目录只有 `ModifiedUnityAssemblies`、`NetStandard`、`Templates`，**没有 `libil2cpp`** | 未包含 DHE 所需运行时源码 |
| 本地 `HybridCLRData` 全目录检索 `Differential` / `DHE` **无结果**；`il2cpp_plus_repo` 与 `LocalIl2CppData-WindowsEditor` 里没有 DHE 实现 | 本地运行时确实没有 DHE |
| 包 `Editor` 里没有 `differentialHybridAssemblies` 等 DHE 配置项 | 编辑器集成也不含 DHE |
| 官方文档把 DHE 放在**旗舰版（Ultimate/商业版）**手册 | DHE 属商业能力 |

> 注意：包内 `README.md` 第 40 行列了 DHE，但那是整个 HybridCLR 项目的功能列表，
> 不代表社区版包和本地源码已经实现它。以本地实际源码与官方版本说明为准。

---

## 二、Why：DHE 想解决什么

一次热更通常只修改项目 **5%–20%** 的代码。纯解释执行的方案会让 100% 的热更代码都变慢；
DHE 的思路是：

- 把热更程序集也 AOT 编译进主包，作为“标准版”；
- 热更只替换“改过的函数”；
- 未改的 80%–95% 继续跑 AOT 机器码，性能基本回到原生。

代价与限制：

- 主包要同时包含 AOT 版本与原始程序集信息，包体/构建复杂度上升；
- 变更/新增函数仍是解释执行，不能期待与 AOT 同速；
- 默认会在所有函数头部注入“脏函数检查”跳转代码，代码量约增加 30%；
- 匿名类/匿名函数名不稳定，新增类型可能导致大量名字变化，需要元数据重定向。

---

## 三、How：旗舰版里的使用流程

以下步骤来自官方旗舰版手册，具体 API 名称请以你使用的旗舰版版本文档为准。

1. **安装支持 DHE 的旗舰版包**（`dhe-{version}`），把包放进项目 `Packages` 目录，
   打开 `HybridCLR/Installer` 点击 Install（v8.6.0+ 的 libil2cpp 已包含在包中）。
2. **PlayerSettings**：Scripting Backend 选 **IL2CPP**，Api Compatibility Level 选 **.NET Framework**。
3. **配置 DHE 程序集**：`HybridCLR/Settings` 里把程序集名加入 `differentialHybridAssemblies`
   （注意：同一个程序集不能同时加入 `hotUpdateAssemblies`）。
4. **link.xml 预留**：给每个 DHE 程序集加
   `<assembly fullname="你的程序集" preserve="all" />`，防止打包时被裁剪，
   否则差分时会出现大量误报变更。
5. **构建首包**：只在首次构建或 DHE 程序集列表变化时重做；
   构建后备份 `HybridCLRData/AssembliesPostIl2CppStrip/{平台}` 下的原始程序集并纳入版本管理
   （后续生成差分依赖它）。
6. **每次热更**：`CompileDll` 生成热更 DLL → 生成 dhao（或 MetaVersion 的 mv）差分文件 →
   把 DLL + dhao/mv 一起下发。
7. **运行时加载**：按程序集是否变化，选择 `LoadOriginalDifferentialHybridAssembly`（未变）
   或 `LoadDifferentialHybridAssemblyUnchecked`（变更）加载；具体 API 名以版本文档为准。

注意事项：

- **AOT Snapshot 的 Development 选项必须与编译热更 DLL 时完全一致**，
  否则差异计算会误报，大量未变函数被误判为“已改”而走解释器，性能下降；
- 不同主包版本的差异文件不能混用（DHAO 工作流下每个主包需要独立 dhao；
  MetaVersion 工作流一个 mv 可适用于多个主包，细节见官方手册）；
- 默认注入的脏函数检查会增加代码量，评估包体与性能时要把这部分算进去。

---

## 四、ELI5 一图流：标准照 + 换脸

```
主包构建（DHE）：
  ┌──────────────────────────────┐
  │  热更程序集 → AOT 编译一份     │  ← “标准照”
  │  同时保留原始 DLL 信息         │
  └──────────────────────────────┘

每次热更：
  新旧 DLL 对比
    ├─ 没改的函数 → 继续用“标准照”（AOT 机器码，原生速度）
    └─ 改过/新增的函数 → 解释器现场画一张新脸（解释执行）
```

**你可以这样记**：

> DHE 像给全班拍了一张“标准照”。热更时只给改过脸的同学重新拍照，
> 没改的同学继续用标准照。这样大部分人都保持“原生速度”，只有改过的人需要现场画。

---

## 五、自测（随学随考）

### 题目

1. DHE 的全称和核心思路是什么？
2. DHE 中“未改动函数”和“变更/新增函数”分别怎么执行？
3. 当前项目能不能用 DHE？列出至少两条证据。
4. 旗舰版配置 DHE 程序集时，`differentialHybridAssemblies` 和 `hotUpdateAssemblies` 有什么关系？
5. 为什么要求 AOT Snapshot 的 Development 选项与热更 DLL 编译一致？

### 答案

1. Differential Hybrid Execution，差别混合执行；热更程序集同时 AOT 编译进主包，
   热更时按函数级差异让未改函数跑 AOT、变更/新增函数走解释器。
2. 未改函数直接调用主包的 AOT 机器码；变更/新增函数走解释器（纯新增不会自动变成 AOT）。
3. 不能。证据：安装的是社区版 8.12.0；`Data~` 无 `libil2cpp`；本地源码全目录检索
   `Differential/DHE` 无结果；包 Editor 无 DHE 配置项；官方 DHE 文档在旗舰版手册。
4. 同一个程序集不能同时加入两个列表；DHE 程序集走“AOT + 差分”，普通热更程序集走纯解释。
5. 否则编译器生成的代码形态/调试信息不同，差异计算会误报，大量未变函数被误判为已改而走解释器，
   导致性能下降。

---

## 结语

DHE 是“让大部分热更代码继续跑 AOT”的旗舰版方案：主包留一份标准照，热更只换改过的脸。
但它不是社区版能力——当前项目 8.12.0 的本地源码与编辑器集成都查不到 DHE 实现，
要用必须先升级旗舰版并重新安装对应运行时。
