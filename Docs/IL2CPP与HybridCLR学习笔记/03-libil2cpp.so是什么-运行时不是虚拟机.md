# 03 · libil2cpp.so 是什么：运行时，不是虚拟机

> 本篇范围：`libil2cpp.so` 里是什么、IL2CPP 运行时算不算虚拟机、换平台后产物叫什么、
> “平台无关的线程/文件访问”指什么。
> 事实来源：Unity 官方博客《An introduction to IL2CPP internals》、Unity 手册、
> 本次 APK 实测、`il2cpp-class-internals.h` 等。

---

## 一、What：IL2CPP 后端的四件套与一个成品

“IL2CPP 后端”不是一个单一程序，而是构建阶段/工具链，主要四块：

| 组成 | 语言 | 跑在哪 | 作用 |
|---|---|---|---|
| `il2cpp.exe` | C# | 构建机/编辑器 | IL → C++ 的转换器 |
| `libil2cpp` | C++ | 随目标平台编译 | 运行时库：GC、元数据/类型系统、反射、internal call 等 |
| 生成物 | C++ / 数据 | 构建目录 | 每个程序集的 `.c/.cpp`、`global-metadata.dat`、方法指针表/类型表等 |
| 原生 C++ 编译器 | clang++ / cl.exe / Apple clang | 构建机 | 把生成的 C++ 和 `libil2cpp` 编成目标平台机器码 |

最终产物：

- **Android**：`lib/<abi>/libil2cpp.so`（生成代码 + IL2CPP 运行时）+ `libunity.so`（引擎）；
- **Windows**：`GameAssembly.dll`（生成代码 + 运行时）+ `UnityPlayer.dll`（引擎）；
- **macOS**：`GameAssembly.dylib`（+ `UnityPlayer.dylib`）；
- **Linux**：`GameAssembly.so`；
- **iOS**：静态库（`libGameAssembly.a`、`il2cpp.a` 等）链接进 Xcode 工程，最终在 App 可执行文件 /
  `UnityFramework.framework` 里，**没有 `.so`**；
- **WebGL**：WebAssembly（`.wasm` + `.js`）；
- **主机平台**：平台特定的库/可执行文件。

### 一个常见名字误会

没有 `cpp.exe`。Unity 用的是 **`il2cpp.exe`**；真正的 C++ 编译器是平台工具：
Android 的 NDK `clang++`、Windows 的 MSVC `cl.exe`、iOS/macOS 的 Apple clang。

---

## 二、Why：为什么它“不是虚拟机”

### 2.1 Mono 才是虚拟机路线

| | Mono 后端（虚拟机） | IL2CPP 后端（本项目） |
|---|---|---|
| 编译时机 | 运行时 JIT | 构建时 AOT |
| 包里带什么 | IL 字节码 + Mono 运行时 | 机器码 + `libil2cpp` 运行时 |
| 手机怎么跑 | 边读 IL 边编译再执行 | CPU 直接执行机器码 |
| 包体积 | 小 | 大（官方明确说 AOT 增大体积） |
| 启动/运行 | 有 JIT 预热与开销 | 启动更快、性能更接近原生 |

“虚拟机”对应的是 Mono：包里带 IL + 运行时，运行时用 JIT 把 IL 编译成机器码。
IL2CPP 把这一步整体提前到了构建期，APK 里没有可执行的托管 IL。

### 2.2 运行时里有什么

`libil2cpp` 是运行时支撑层，不是 IL 解释器（HybridCLR 的解释器是后来加装的，见 04/05 篇）。
它提供：

- 垃圾回收（GC）；
- 类型系统与元数据；
- 反射支撑；
- 泛型共享；
- 异常处理；
- 线程同步；
- internal call（文件/线程/网络等系统能力）；
- P/Invoke 封送；
- 平台抽象。

### 2.3 “平台无关的线程/文件访问”是什么

指运行时把碰操作系统的 .NET API 统一封装了一层，让同一份 C# 代码在各平台行为一致。
机制叫 **internal call**：C# 里 `File`、`Thread` 这类底层方法，生成代码调用时会进入运行时里
对应的 C++ 实现，而这层实现内部按平台分别处理。

具体例子：

- `File.ReadAllText("a.txt")`：Android/Linux 内部走 POSIX 的 `open/read`；
  Windows 走 `CreateFileW/ReadFile`。C# 调用写法完全一样。
- `new Thread(...).Start()`：Android/iOS/Linux 内部用 pthread；Windows 用 Win32 线程；
  WebGL 没有真正的 OS 线程，运行时用受限方案处理。
- 路径分隔符、文件权限、时区、环境变量等差异，也由这一层抹平。

所以“平台无关”不是代码里没有平台差异，而是差异被收进了运行时；你的游戏代码和生成的 C++
不需要写 `#if UNITY_ANDROID` 去读文件或开线程。

---

## 三、How：用本次 APK 验证

- `assets/bin/Data/Managed/` 里只有 `Metadata/global-metadata.dat`（2.41MB 压缩 / 7.60MB 解压）
  和几个 `*-resources.dat`，**没有带 IL 的 DLL**——如果是虚拟机路线，包里应该能看到
  `Assembly-CSharp.dll` 之类的字节码文件。
- 真正的代码在 `lib/arm64-v8a/libil2cpp.so`（78.41MB 压缩 / 242.18MB 解压）里，
  已经是 ARM64 机器码。
- `global-metadata.dat` 是配套的“目录”：类型/方法/字段/字符串表，反射和堆栈要靠它。
- 本项目配置：`scriptingBackend Android: 1`（IL2CPP）、`il2cppCompilerConfiguration Android: 0`（Debug）；
  dev 包还带调试器支持，所以 `libil2cpp.so` 比 Release 更厚。

---

## 四、ELI5 一图流：成品书 + 管理员 + 转接头

```
┌──────────────────────── libil2cpp.so ────────────────────────┐
│                                                              │
│  📘 成品书（约 90%）                                           │
│     你的代码 + Unity 托管代码 → ARM64 机器码                   │
│                                                              │
│  👩‍💼 管理员（运行时服务）                                       │
│     GC 打扫内存、反射查目录、异常处理……                         │
│                                                              │
│  🔌 转接头（internal call）                                    │
│     文件/线程/网络：Android 用 POSIX，Windows 用 Win32          │
│     游戏代码只插同一个“插座”                                    │
└──────────────────────────────────────────────────────────────┘
```

**你可以这样记**：

> 它不是“站在手机里现场翻译 C# 的虚拟机”，而是**提前印好的书 + 几个管理员 + 一排转接头**。
> 手机 CPU 直接读印刷版；只有热更代码（后来才下发的稿子）才需要现场翻译（见 04/05 篇）。

---

## 五、自测（随学随考）

### 题目

1. `il2cpp.exe`、`libil2cpp`、`global-metadata.dat` 各是什么？
2. IL2CPP 是虚拟机吗？本项目中“解释执行”发生在哪里？
3. 换到 Windows / iOS / WebGL，IL2CPP 的产物分别叫什么？
4. “平台无关的线程/文件访问”靠什么机制实现？举一个例子。
5. 为什么 APK 的 `Managed/` 目录里没有 DLL？

### 答案

1. `il2cpp.exe`：构建机上的 IL→C++ 转换器（C# 写成）；`libil2cpp`：C++ 运行时库
   （GC/元数据/反射/internal call 等）；`global-metadata.dat`：类型/方法/字段/字符串元数据。
2. 不是。IL2CPP 是 AOT 编译路线 + 运行时库；本项目只有热更 DLL 由 HybridCLR 解释器执行。
3. Windows：`GameAssembly.dll`（+ `UnityPlayer.dll`）；iOS：静态库（`libGameAssembly.a`、`il2cpp.a` 等）
   链接进 Xcode 工程，最终在 App/`UnityFramework.framework`；WebGL：`.wasm` + `.js`。
4. internal call：C# 的 `File`/`Thread` 等底层方法进入运行时 C++ 实现，内部按平台分别处理。
   例：`File.ReadAllText` 在 Android 走 POSIX `open/read`，Windows 走 `CreateFileW/ReadFile`。
5. IL2CPP 把所有托管程序集转成 C++ 再编成机器码；包里不再保留可执行 IL DLL，只留元数据文件。

---

## 结语

`libil2cpp.so` 是“编译世界的成品”：生成代码的机器码 + IL2CPP 运行时服务。
把它叫“虚拟机”会误导后续所有判断（包体积、热更、性能）。准确说法是：
**IL2CPP = AOT 编译 + 运行时库；HybridCLR 的解释器只是后来加装的“现场翻译”模块。**
