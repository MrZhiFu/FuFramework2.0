# 02 · PlayerSettings 裁剪与编译配置（两个开关）

> 本篇范围：Player Settings 里两个容易混淆的设置——**Managed Stripping Level** 与
> **IL2CPP Compiler Configuration**。它们都藏在 Other Settings 区域，但作用层面完全不同：
> 前者控制构建时 C# 托管代码的裁剪力度（关乎包体大小与反射安全），后者控制 IL2CPP 生成的
> C++ 代码的本地编译优化级别（关乎运行性能与构建时间）。
> 档位表综合官方说明与本仓库 14 包对照实验（2026-11-30 至 12-02）实测口径。

---

## 一、What：两个开关各管一段流水线

以打一个 Android 包为例，两个开关作用的位置：

```
C# 源码 → [UnityLinker 托管裁剪] ←←← Managed Stripping Level 管这里（删多狠）
        → IL2CPP 翻译成 C++
        → [本地 C++ 编译器] ←←← IL2CPP Compiler Configuration 管这里（优化多狠）
        → libil2cpp.so / 游戏二进制
```

一个管"**保留下哪些托管代码**"（决定后面有没有代码可翻），一个管"**翻译出来的 C++ 怎么编译**"
（决定跑多快、编译多久、堆栈好不好读）。两者互不替代，都需要按项目阶段调。

---

## 二、Why：裁剪为什么有风险；优化为什么有代价

### 2.1 Managed Stripping Level——删得越狠，反射越危险

Unity 链接器会**静态分析**程序集，移除未使用或不可达的代码以减小包体。级别越高，搜索范围越广，
删得越多，但通过**反射**动态调用的代码在静态分析中可能被判定为"不可达"而误删——运行时
`MissingMethodException` / `TypeLoadException`。这正是 03 篇 link.xml 存在的理由。

> **关键风险**：若使用 Medium 或 High，务必用 `link.xml` 或 `[Preserve]` 标注需要保留的类型/方法。

### 2.2 IL2CPP Compiler Configuration——优化与可调试性的交换

C++ 编译器的优化（内联等）会**丢失托管堆栈信息**：Release/Master 下方法可能被内联进调用方，
崩溃堆栈里少一两个中间方法，增加排障难度。Debug 关闭一切优化，堆栈最完整但运行最慢。

> **调试提示**：若需要在 Release 或 Master 下仍获得完整的托管堆栈（包含方法名甚至行号），
> 可配合开启 **IL2CPP Stacktrace Information** 为 "Method Name, File Name, and Line Number"，
> 但这会增加构建时间和最终包体大小。

---

## 三、How：档位表与本项目定案

### 3.1 Managed Stripping Level 五档

| 级别 | 行为说明（官方口径） | 对本项目（实测口径） |
|------|---------|----------|
| **Disabled** | 不删除任何代码。仅 Mono 后端可用且为默认值。 | IL2CPP 后端不可选。 |
| **Minimal** | 只搜索 UnityEngine 和 .NET 类库，**不删用户代码**。IL2CPP 后端下的默认值。 | 未实测，比 Low 更保守。 |
| **Low** | 搜索部分用户程序集，但尽量降低副作用。**已被标记为未来弃用，不推荐使用**。 | **勿选**；14 包实验里 Low 档必须靠手补名单才能跑通（见 04 篇）。 |
| **Medium** | 部分搜索所有程序集，裁剪更多代码模式，包体进一步减小，但反射相关风险上升。 | **本项目定案值**（配合 6 条手补名单）。 |
| **High** | 全面搜索所有程序集，**优先减小体积而非代码稳定性**，删得最激进，构建时间也最长。 | 未实测；等级越高对名单完整性要求越苛刻。 |

### 3.2 IL2CPP Compiler Configuration 三档

| 选项 | 编译速度 | 运行性能 | 崩溃堆栈可读性 |
|---|---|---|---|
| **Debug** | 最快 | 最慢 | 最好（完整方法链，每个方法都在调用栈中，但无 C# 行号） |
| **Release** | 中等 | 较快 | 一般（C++ 内联可能丢失部分托管方法） |
| **Master** | 最慢 | 最快 | 较差（优化最激进，含 MSVC 链接时代码生成） |

**本项目构建模式**：Debug 包用 `Debug` 编译（堆栈完整、体积大）；Release 包用 `Master`（发布优化）。二者由 `BuildModeConfig` 按模式自动应用，见 3.3。

### 3.3 本项目定案汇总

> 现行构建配置（`BuildModeConfig`，构建窗口 `FuFramework/Build` →「构建模式配置（BuildModeConfig.asset）」）：
> Debug = `Stripping Medium` + `Compiler Debug`；Release = `Stripping Medium` + `Compiler Master`；
> 两者都配 `Assets/link.xml` 6 条手补名单（名单内容见 03 篇）。
> 14 包实验的"Medium + Release"是测试包组合，正式发布改 Master；实验路径见 04 篇"14 包对照实验"。

### 3.4 实用配置建议

- **真机调试**：用构建窗口 `FuFramework/Build` 选「开发版(Dev)」（Medium + Debug），无需手改；
  优先保证堆栈完整与调试体验。
- **发布**：用 `Release`（Medium + Master，配合保留名单）；若必须用 High 裁剪，务必全面回归测试反射相关功能。
- **手工临时实验**：才直接改 PlayerSettings；验证后必须还原（构建菜单会自动还原，手改不会）。

### 3.5 两个相关陷阱（实测）

1. **裁剪只作用于 AOT 程序集**：热更 DLL 由 HybridCLR 解释器执行，完全不参与 UnityLinker——
   调裁剪等级不会改变热更 dll 的内容；改变热更 dll 内容的是编译目标环境（见 01 篇现状第 1 条）。
2. **设置 API 必须落盘**：`PlayerSettings.SetIl2CppCompilerConfiguration` 等 API 设置后，必须 `SaveAssets()`
   且确认 `ProjectSettings.asset` 落盘再打包——曾出现"API 成功但未持久化、编辑器重启后回退"，
   靠对比各 APK 的 `libil2cpp.so` MD5 才定位。

---

## 四、自测（随学随考）

### 题目

1. Managed Stripping Level 和 IL2CPP Compiler Configuration 各作用在流水线的哪一段？
2. 为什么 High/Medium 档下反射代码会崩？崩的时候该补什么（本系列哪一篇）？
3. 本项目定案的组合是什么？为什么 Low 不选？
4. 裁剪等级调高调低，会改变热更 DLL 的内容吗？为什么？
5. Debug 档堆栈最好，为什么测试包不直接全程用 Debug？

### 答案

1. Stripping 作用在 UnityLinker 托管裁剪段（决定保留哪些托管代码进 IL2CPP 翻译）；
   Compiler Configuration 作用在翻译产物 C++ 的本地编译段（决定优化级别）。
2. 静态分析把反射动态调用的代码判为"不可达"删掉了，运行时 `MissingMethodException`/`TypeLoadException`；
   把报错类型补进 `Assets/link.xml`（03 篇）。
3. `Medium + 6 条手补名单`；编译配置随模式切换（实验定案是 Release，现行 Debug 模式用 Debug、Release 模式用 Master）。
   Low 已被官方标注即将弃用，且实测中 Low 档必须靠手补名单才跑通。
4. 不变。裁剪只作用于 AOT 程序集，热更 DLL 由 HybridCLR 解释器执行、不参与 UnityLinker。
5. Debug 运行最慢、产物最大，且非 Development 编译下 async 状态机是值类型、无法泛型共享（官方文档明确
   这影响补充元数据路径的行为）。故只在调试包用 Debug，正式包用 Master；两者由构建模式自动切换。

---

## 结语

这两个开关是"**删除的力度**"与"**编译的力度**"：前者决定包体里装着什么代码（删错要靠 link.xml 救），
后者决定装着的代码跑多快（优化过头要靠堆栈信息选项救）。记住一句就够用——
**调试包用 Debug 编译（堆栈完整），发布包用 Master；裁剪统一 Medium + 名单，收紧必配名单**。
