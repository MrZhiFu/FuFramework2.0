# 05 · APK 里的原生世界（IL2CPP 产物与执行模型）

> 本篇范围：安装包里那几个最大的文件各是什么、IL2CPP 算不算"虚拟机"、热更代码到底在哪里执行、
> 为什么 Development 包会明显变大。承接 01 篇（三份编译产物）与 03 篇（link.xml 与补充元数据）。
> 实测数据来自本项目 2026-12-03 真机验收的两个 APK（MuMu 模拟器，ARM64）。

---

## 一、What：APK 里装的是什么

以本项目 Development 包（`code_16`，83.5MB）为例，压缩后的体积构成：

| 条目 | 压缩后大小 | 是什么 |
|---|---|---|
| `lib/arm64-v8a/libil2cpp.so` | **54.9 MB** | IL2CPP 运行时 + 你的 AOT 代码（翻译后的原生机器码）+ HybridCLR 解释器 |
| `lib/arm64-v8a/libunity.so` | **11.7 MB** | Unity 引擎本体（C++ 原生库）：场景、渲染、输入、资源系统等 |
| `assets/yoo/...`（各 bundle） | 约 20 MB | YooAsset 资源包（音效包 9.2MB 为最大单项，**未压缩存储**） |
| `assets/bin/Data/Managed/Metadata/global-metadata.dat` | **2.7 MB** | IL2CPP 全局元数据：所有类型/方法/字段名字、布局、字符串字面量 |
| 其余（dex、manifest、图标等） | 约 1 MB | Android 外壳 |

三个核心文件的分工：

| 文件 | 谁产生 | 里面是什么 |
|---|---|---|
| `libunity.so` | Unity 引擎构建 | 引擎 C++ 代码编译出的原生库；游戏对象、渲染管线、生命周期调度都跑在这里 |
| `libil2cpp.so` | IL2CPP 编译流水线 | 你的 C#（AOT 部分）→ IL → C++ → 原生码；外加 IL2CPP 运行时（GC/类型系统/反射支撑）与 HybridCLR 解释器 |
| `global-metadata.dat` | IL2CPP 编译流水线 | 编译后无法从机器码恢复的类型信息系统：类名、方法名、字段布局、反射所需数据 |

注意：IL2CPP 构建里**没有** `assets/bin/Data/Managed/*.dll`——程序集不以 DLL 形式留在安装包，
只有元数据文件；运行时的程序集形态是"原生代码 + 元数据"。

---

## 二、Why：IL2CPP 不是传统 CLR 虚拟机

### 2.1 两条路线的根本差异

| | 传统 CLR（.NET / 编辑器里的 Mono） | 本项目（IL2CPP + HybridCLR） |
|---|---|---|
| 代码形态 | IL 字节码 + **运行时 JIT 编译执行** | IL → C++ → **AOT 编译成原生机器码** |
| 是否有 VM 解释 IL | 是，CLR 虚拟机逐条执行 IL | **AOT 代码没有**；解释器只为热更代码存在 |
| GC / 反射 | CLR VM 提供 | IL2CPP 运行时提供（在 `libil2cpp.so` 内） |
| 类型信息 | 程序集内嵌元数据 | `global-metadata.dat` + 运行时补充的元数据 |

所以准确表述是：**IL2CPP 是 AOT 编译路线 + 一个运行时库，不是 CLR 虚拟机**。
"虚拟机"这个词在本项目只贴切于一个局部：HybridCLR 在 il2cpp 里加装的**解释器**——它解释执行热更 DLL 的 IL。

### 2.2 谁在什么时候执行——两个真实案例

- **AOT 代码 = 原生执行**：`LaunchProcess.RunAsync()` 编译进 `libil2cpp.so` 的机器码，CPU 直接跑，
  和 C++ 程序没有本质区别。
- **热更代码 = 解释执行**：`HotFix.Framework.dll`、`HotFix.Game.dll` 经 `Assembly.Load` 按序加载后，`HotfixLauncher.MainAsync()` 与全部框架/业务代码
  由 HybridCLR 解释器逐条执行 IL。性能低于原生，换来"不发版即可更新"。

### 2.3 为什么需要 global-metadata.dat

C# 编译成机器码后，类名、方法名、字段列表这些**结构性信息在机器码里不存在**。
而游戏运行时随时需要它们：反射（`Type.GetType`、`GetMethod`）、序列化、日志堆栈、调试面板。
IL2CPP 于是把所有元数据集中导出到 `global-metadata.dat`，运行时按需查。

### 2.4 与"补充元数据"的闭环（连接 01 篇、03 篇）

裁剪器为了减小 `global-metadata.dat`，会删掉未被 AOT 使用的**泛型函数 IL 函数体**。
热更代码一旦用到新泛型实例（如 `List<float>`），运行时找不到函数体就会抛
`ExecutionEngineException: no ahead of time (AOT) code`。

解决办法就是本项目 `LaunchProcess.cs:242` 那段逻辑：

```csharp
foreach (var aotDll in AOTGenericReferences.PatchedAOTAssemblyList)
{
    var bytes = await LaunchAssetHelper.LoadDllBytesAsync(UtilityAOT.AssetPath.GetAOTCodePath(aotDll));
    RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
}
```

把 `AOTCode/*.bytes`（裁剪池里的原始 AOT DLL 元数据）补进运行时的元数据体系，
IL2CPP 运行时才能现场生成缺失的泛型实例。`global-metadata.dat` 是"随包的高频部分"，
`LoadMetadataForAOTAssembly` 是"按需补充的完整部分"——两者合起来才是完整的类型世界。

---

## 三、How：一次启动的执行路径与 Development 膨胀实测

### 3.1 启动路径（每一段在哪个世界里跑）

```
Launcher（AOT，原生）→ 初始化 YooAsset（AOT 原生）
  → 逐条 LoadMetadataForAOTAssembly（11 个 AOT 元数据补进运行时）
  → 按序 Assembly.Load(HotFix.Framework.dll、HotFix.Game.dll)（字节码进解释器）
  → HotfixLauncher.MainAsync()（HybridCLR 解释执行）
     → 创建 FairyGUI 界面、加载 UI bundle、业务逻辑……全部解释执行
```

### 3.2 Development 包比 Release 包大多少——实测

同一次真机验收打出的两个包对比（压缩后）：

| 条目 | 非 Development（72.3MB） | Development（83.5MB） | 差值 |
|---|---|---|---|
| `libil2cpp.so` | 47.9 MB | 54.9 MB | **+7.0 MB** |
| `libunity.so` | 7.8 MB | 11.7 MB | **+3.9 MB** |
| `global-metadata.dat` | 2.4 MB | 2.7 MB | +0.3 MB |
| 游戏资源（yoo） | 基本一致 | 基本一致 | 约 −0.1MB（AOT 包还小了 63KB） |
| **APK 合计** | **72.3 MB** | **83.5 MB** | **+11.3 MB** |

结论：**开发包膨胀几乎全部来自原生库与调试元数据，游戏资源与业务改造无关**。
原因：Development 构建按 `DEVELOPMENT_BUILD` 编译，引擎与 il2cpp 保留断言、检查、调试支撑代码，
元数据附带调试信息。这是 Unity 的固有行为，任何项目都成立。

### 3.3 与出包菜单的对应关系

`BuildProductHelper` 会把 `EditorUserBuildSettings.development/allowDebugging` 自动转成
`BuildOptions.Development/AllowDebugging`（API 构建不会自动转换）。所以：

- 要验证热更/探针 → 构建窗口 `FuFramework/Build` 选 `Android / 开发版(Dev)`（Debug 包，IL2CPP Debug 编译，体积明显更大，带 Development 水印）；
- 要发布/看体积 → 构建窗口选 `Android / 正式版(Release)`（Release 模式，约 72MB）。

---

## 四、自测（随学随考）

### 题目

1. `libil2cpp.so`、`libunity.so`、`global-metadata.dat` 各是什么？分别由谁产生？
2. IL2CPP 是 CLR 虚拟机吗？本项目中"解释执行"发生在哪里？
3. 为什么反射/日志堆栈依赖 `global-metadata.dat`？
4. 补充元数据补的是什么？不补会抛什么异常？
5. Development 包比非 Development 包大 11MB，变大的是哪几项？游戏资源有没有变大？

### 答案

1. `libunity.so`：Unity 引擎本体的原生库（场景/渲染/输入等）；`libil2cpp.so`：IL2CPP 运行时 + AOT 代码翻译后的
   原生码 + HybridCLR 解释器；`global-metadata.dat`：类型/方法/字段/字符串等全局元数据。三者都由 IL2CPP 构建流水线产出。
2. 不是。IL2CPP 是 IL→C++→原生码的 AOT 路线加一个运行时库；本项目只有热更 DLL（`HotFix.Framework.dll`、`HotFix.Game.dll`）由
   HybridCLR 解释器解释执行，AOT 代码是原生机器码。
3. 编译成机器码后类名/方法名/字段布局不再保留，反射、序列化、堆栈打印都依赖集中导出的元数据文件。
4. 补的是被裁剪掉的**泛型函数 IL 函数体元数据**（原始 AOT DLL 元数据，按 `PatchedAOTAssemblyList` 清单从 `AOTCode/` 加载）；
   不补时使用新泛型实参会抛 `ExecutionEngineException: no ahead of time (AOT) code`。
5. 变大的是 `libil2cpp.so`（+7.0MB）、`libunity.so`（+3.9MB）、`global-metadata.dat`（+0.3MB）——
   Development 编译保留的检查/调试支撑代码；游戏资源基本不变（AOT 资源包因清单驱动复制还小了 63KB）。

---

## 结语

安装包里体积最大的几个文件，对应的是"编译世界的三层地基"：引擎（`libunity.so`）、
运行时与你的原生代码（`libil2cpp.so`）、类型信息（`global-metadata.dat`）。
理解这三者，就能同时回答两类问题——"热更代码为什么能跑"（解释器）与"包为什么大"（原生库 + 元数据），
也不会再把 Development 包 11MB 的膨胀误判成业务资源或改造引入的问题。
