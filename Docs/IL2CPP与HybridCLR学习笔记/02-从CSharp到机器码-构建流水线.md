# 02 · 从 C# 到机器码：一条流水线

> 本篇范围：C# 源码到 Android 机器码的五步流水线；Roslyn 是什么；
> 托管代码剥离为什么必须在 IL2CPP 转换之前。
> 事实来源：Unity 官方手册 IL2CPP Overview / Unity linker；本项目 `ProjectSettings.asset`、
> `BuildModeConfig.cs`、构建备份 `il2cppOutput`。

---

## 一、What：官方五步流水线

Unity 官方 IL2CPP 概述给出的构建顺序：

| 步骤 | 做什么 | 产物 |
|---|---|---|
| 1 | **Roslyn** 把 C# 代码和依赖包编译成 .NET DLL（托管程序集） | 含 IL + 元数据的 DLL |
| 2 | **UnityLinker** 执行托管代码剥离（managed code stripping） | 删掉不可达代码后的 DLL |
| 3 | **IL2CPP 后端**把所有托管程序集转成标准 C++ | 一批 `.c/.cpp` + 元数据 |
| 4 | **平台原生 C++ 编译器**把生成的 C++ 连同 IL2CPP 运行时一起编译 | 目标平台机器码 |
| 5 | 生成可执行文件或库 | Android 上是 `libil2cpp.so` 等 |

### Roslyn 是什么

Roslyn 是微软开源的 **.NET 编译器平台**，C# 编译器 `csc` 就建立在它之上。
Unity 文档直接写成 “Roslyn C# compiler”。它的工作：

- 在**构建机/编辑器**里运行，不在手机上；
- 把 C# 源码编译成 **IL 字节码 + 元数据**，装进 .NET DLL；
- **不产生机器码**。机器码是后面 IL2CPP 和原生 C++ 编译器的事。

---

## 二、Why：1 和 2 的顺序为什么不能反

用户常问：“是不是先 IL2CPP 转 C++，再剥离？”——不是。官方顺序是**先剥离、再转换**。

原因很具体：

1. **UnityLinker 读的是托管程序集里的 IL 和元数据。**
   它从场景里的 MonoBehaviour、`link.xml` 的根、`[Preserve]` 标记出发，
   标记所有能到达的类型/方法，再把**够不到的方法从程序集里删掉**。
2. **一旦被 IL2CPP 转成 C++，托管程序集的结构就没了。**
   这时再想按类型/方法做可达性分析，面对的是 C++ 代码，不是 IL 元数据——工具链不是这么设计的。
3. **先剥离还能省构建时间。**
   官方 UnityLinker 文档明确：使用 IL2CPP 时，托管代码剥离“还能减少构建时间，
   因为需要转成 C++ 并编译的代码更少”。

补充区分：

- `Managed Stripping Level` 剥的是**托管代码**（UnityLinker）；
- `stripEngineCode` 剥的是**引擎原生模块**，是另一套机制；
- 两者不要混为一谈。

---

## 三、How：本项目的真实证据

### 3.1 配置

`ProjectSettings.asset:859-866`：

```yaml
scriptingBackend:
  Android: 1          # IL2CPP
il2cppCompilerConfiguration:
  Android: 0          # Debug（dev 包）
managedStrippingLevel:
  Android: 2          # Medium
stripEngineCode: 1    # 剥引擎未用模块
AndroidTargetArchitectures: 2   # 仅 arm64
```

`BuildModeConfig.cs:316-333` 的 Debug 默认：`Development=true`、`AllowDebugging=true`、
`Il2CppCompiler=Debug`、`ManagedStripping=Medium`。

### 3.2 产物

- `il2cppOutput` 备份：**604.89MB / 426 个 C++ 文件**，就是第 3 步的输出；
- 这些 C++ 文件再经过第 4 步（Android NDK 的 `clang++`）编译链接，
  最终进入 `libil2cpp.so`（压缩 78.41MB / 解压 242.18MB）；
- `global-metadata.dat`（包内 2.41MB）也是这条流水线导出的元数据。

### 3.3 一个具体案例

假设一个方法只在编辑器菜单里被调用、玩家包里永远到不了：

- Roslyn 先把它编译进 DLL；
- UnityLinker 在可达性分析里标记不到它，从 DLL 里删掉；
- IL2CPP 因此不会为它生成 C++，也不会进 `libil2cpp.so`；
- 如果反过来先转 C++，这个方法的 C++ 代码已经生成，再删就麻烦得多。

---

## 四、ELI5 一图流：一本要出国出版的书

```
📖 C# 原稿
   │ Roslyn（译者）
   ▼
📄 IL 中间稿（.NET DLL）
   │ UnityLinker（编辑：把没人看的章节删掉）
   ▼
📄 精简中间稿
   │ IL2CPP（二次翻译：IL → C++）
   ▼
📘 C++ 译稿（il2cppOutput 426 个文件）
   │ clang（印刷厂：C++ → ARM64 机器码）
   ▼
📦 libil2cpp.so（手机直接能读的“印刷版”）
```

**你可以这样记**：

> 先让编辑删掉没人看的章节（剥离），再交给翻译（IL2CPP），最后送去印刷（clang）。
> 顺序反了，编辑面对的是外文译稿，既看不懂，也很难决定删哪一章。

---

## 五、自测（随学随考）

### 题目

1. Roslyn 是什么？它运行在哪儿？产出什么？
2. 官方五步流水线的顺序是什么？
3. 为什么托管代码剥离必须在 IL2CPP 转换之前？
4. `Managed Stripping Level` 和 `stripEngineCode` 分别剥什么？
5. 本项目构建备份里的 `il2cppOutput`（604.89MB / 426 文件）是哪一步的产物？

### 答案

1. Roslyn 是 .NET 编译器平台（C# 编译器 `csc` 基于它）；运行在构建机/编辑器；
   把 C# 编译成含 IL + 元数据的 .NET DLL，不产生机器码。
2. Roslyn 编译 → UnityLinker 剥离 → IL2CPP 转 C++ → 原生 C++ 编译器编译（含 `libil2cpp` 运行时）→ 产出可执行文件/库。
3. UnityLinker 需要 IL 和元数据做可达性分析并删除不可达代码；转成 C++ 后托管程序集结构已不存在。
   另外先剥离能减少 IL2CPP 要转换和编译的代码量，降低构建时间。
4. 前者剥托管代码（UnityLinker）；后者剥引擎未使用的原生模块，是另一套机制。
5. 第 3 步 IL2CPP 后端的输出（生成的 C++ 源文件）。

---

## 结语

这条流水线的本质是**两次编译 + 一次删减**：C# → IL（Roslyn），删掉不可达代码（UnityLinker），
IL → C++（IL2CPP），C++ → 机器码（clang）。记住顺序和每一步的“输入形态”，
就能解释为什么剥离要在转换之前，也能理解为什么最终 APK 里只剩机器码和元数据、没有 IL DLL。
