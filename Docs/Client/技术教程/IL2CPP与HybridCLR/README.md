# IL2CPP 与 HybridCLR

[客户端文档首页](../../README.md) · [技术教程](../../README.md#技术教程)

> 学习向文档系列。每篇按 **What（是什么）→ Why（为什么这样设计）→ How（真实链路怎么走）** 展开，
> 篇末附自测题与参考答案，方便随学随考。
> 内容基于本仓库真实文件与真实构建产物（`ProjectSettings.asset`、`LaunchProcess.cs`、
> `HybridCLRData/`、HybridCLR 插件源码 `Library/PackageCache/com.code-philosophy.hybridclr@*/`），
> 可边读边对照。
>
> 事实基线：HybridCLR 8.12.0 · Unity 2022.3.33f1c1 · Android arm64 · EmptyPkg/dev 包
> `Unity/Builds/Android/EmptyPkg/dev/com.fustudio.frameworkDemo/1.0.0/2026-12-11-015334.apk`（93.63MB）。
>
> **勘误**：口述讨论中曾把 AOT→热更说成“可以直接 new 热更类型、读热更字段”，这是错的。
> 正确边界见 06 篇：AOT 绝不能引用 Hotfix，只能走运行时契约（反射 / 接口 / 委托 / AddComponent / Prefab）。

## 篇目导航

| 篇 | 主题 | 关键词 |
|----|------|--------|
| [01 · 空包为什么 93.6M](01-空包为什么93.6M-APK体积解剖.md) | APK 体积解剖 | libil2cpp.so / libunity.so / global-metadata、空包语义、dev/Debug 膨胀 |
| [02 · 从 C# 到机器码](02-从CSharp到机器码-构建流水线.md) | 构建流水线 | Roslyn、UnityLinker、IL2CPP、clang、剥离顺序 |
| [03 · libil2cpp.so 是什么](03-libil2cpp.so是什么-运行时不是虚拟机.md) | 运行时 vs 虚拟机 | AOT/JIT、il2cpp.exe、libil2cpp、平台产物名、internal call |
| [04 · HybridCLR 如何扩展 IL2CPP](04-HybridCLR如何扩展IL2CPP.md) | AOT + 解释器 | 动态注册、Assembly.Load、统一类型系统 |
| [05 · 解释器与五件套](05-解释器与五件套.md) | 解释执行 | 元数据解析、IL→HiOpcode、寄存器解释器、intrinsic、MethodBridge |
| [06 · AOT 与热更的边界](06-AOT与热更的边界.md) | 谁能引用谁 | 静态引用禁区、反射/接口/委托、项目真实入口、勘误 |
| [07 · DHE 差别混合执行](07-DHE差别混合执行.md) | 函数级 AOT | 旗舰版、dhao/mv、当前项目为何用不了 |

## 使用建议

- **学习路线**：01（先看 93.6MB 到底装了啥）→ 02（C# 怎么变成机器码）→ 03（`libil2cpp.so` 到底是什么）→ 04（HybridCLR 在哪儿开门）→ 05（解释器怎么跑起来）→ 06（AOT 和热更的边界，重要勘误）→ 07（DHE 是什么、当前能不能用）。
- **每篇内嵌自测题**：先做题，再对答案；答错回到对应小节重读。
- **只想快速建立直觉**：直接看每篇的「ELI5 一图流」，再回头读 What/Why/How。

## ELI5 读法（每篇一个大类比）

| 篇 | 一句话类比 | 你可以这样记 |
|----|-----------|-------------|
| 01 | 搬家：空包只是没带家具，房子本身还在 | 93.6MB 里 89.5MB 是“房子”（代码），不是“家具”（资源） |
| 02 | 译书：先删减、再翻译、最后印刷 | Roslyn 出中间稿 → UnityLinker 删章节 → IL2CPP 译成 C++ → clang 印刷 |
| 03 | 成品书 + 管理员 + 转接头 | `libil2cpp.so` 不是虚拟机；手机直接读“印刷版” |
| 04 | 只出不进的图书馆，加了登记处和临时阅览室 | 动态注册 + 解释器 + `Assembly.Load` 的门 |
| 05 | 翻译车间的五件套 | 读稿、编目录、翻译、朗读、常用句小抄 |
| 06 | 两个房间的门是单向的 | 热更可进 AOT；AOT 进热更需要前台/对讲机 |
| 07 | 标准照 + 换脸 | 没改的函数继续用 AOT“标准照”，改过的才现场画 |

## 术语约定（贯穿全篇）

- **AOT**：Ahead-of-Time，提前编译。构建时把代码编译成目标平台机器码。
- **JIT**：Just-in-Time，运行时编译。Mono 后端在运行时把 IL 编译成机器码。
- **IL**：C# 编译后的中间语言（字节码 + 元数据），不是机器码。
- **IL2CPP**：IL → C++ → 目标平台机器码的 AOT 编译路线；名字是“IL to C++”。
- **IL2CPP 后端**：构建阶段/工具链，包含 `il2cpp.exe`（IL→C++ 转换器）、`libil2cpp` 运行时库、生成的 C++ 与元数据、原生编译步骤。
- **`libil2cpp.so`**：Android 上“生成代码 + IL2CPP 运行时”编译后的原生动态库；其他平台叫 `GameAssembly.dll` / `GameAssembly.dylib` / `GameAssembly.so` / 静态库 / wasm。
- **`global-metadata.dat`**：IL2CPP 导出的类型/方法/字段/字符串元数据，反射与堆栈需要它。
- **HybridCLR**：在 il2cpp 运行时里加入动态元数据注册与解释器，使热更 DLL 能在同一运行时加载和执行。
- **解释器**：HybridCLR 内执行“没有 AOT 机器码的方法”的引擎；不是独立虚拟机。
- **HiOpcode**：HybridCLR 自定义的指令集（源码 `Instruction.h` 的 `HiOpcodeEnum`），由 IL 翻译而来。
- **intrinsic（源码拼作 Instinct）**：为常见方法（构造函数、数组、Vector、Nullable 等）生成的专用快速路径。
- **DHE**：Differential Hybrid Execution，差别混合执行；按函数级差异让未改函数继续跑 AOT，改过/新增的走解释器。属 HybridCLR 旗舰版能力。
- **热更**：通过 `Assembly.Load` 加载的热更 DLL（本项目为 `HotFix.Framework.dll`、`HotFix.Game.dll`）；全部框架与游戏逻辑都在热更层。

## 事实来源

- Unity 官方手册：[IL2CPP Overview](https://docs.unity3d.com/6000.1/Documentation/Manual/scripting-backends-il2cpp.html)、[Unity linker](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/managed-code-stripping/unity-linker)、[Structure of a Unity Xcode Project](https://docs.unity3d.com/2023.2/Documentation/Manual/StructureOfXcodeProject.html)
- Unity 官方博客：[An introduction to IL2CPP internals](https://unity.com/blog/engine-platform/an-introduction-to-il2cpp-internals)
- HybridCLR 官方文档：[Introduction](https://www.hybridclr.cn/docs/8.15.0/intro)、[加载和运行](https://www.hybridclr.cn/docs/8.15.0/basic/runhotupdatecodes)、[使用泛型](https://www.hybridclr.cn/docs/8.15.0/beginner/generic)、[旗舰版手册（DHE）](https://www.hybridclr.cn/docs/business/ultimate/manual)
- 本地源码：`Unity/HybridCLRData/il2cpp_plus_repo/libil2cpp/`、`Unity/HybridCLRData/LocalIl2CppData-WindowsEditor/il2cpp/libil2cpp/`、`Unity/Library/PackageCache/com.code-philosophy.hybridclr@e4def761d6/`
- 构建产物：`Unity/Builds/Android/EmptyPkg/dev/.../2026-12-11-015334.apk` 及其 `manifest.json`、`il2cppOutput` 备份
