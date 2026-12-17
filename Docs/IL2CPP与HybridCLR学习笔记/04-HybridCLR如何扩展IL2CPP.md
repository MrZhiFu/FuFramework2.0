# 04 · HybridCLR 如何把 IL2CPP 变成 AOT + 解释器

> 本篇范围：HybridCLR 改了 il2cpp 的哪些位置；为什么这样就能“AOT + 解释器”；
> 为什么 `Assembly.Load(byte[])` 能加载热更 DLL。
> 事实来源：本地 `HybridCLRData/il2cpp_plus_repo/libil2cpp/`（HybridCLR 8.12.0 源码）、
> HybridCLR 官方 Introduction。

---

## 一、What：原版卡点与四处关键改动

原版 IL2CPP 的限制：所有类型/方法信息在**主包构建时**写死在 `global-metadata.dat`，
每个方法的 `methodPointer` 指向编译好的机器码；运行时没有“新程序集”的注册入口，
`Assembly.Load(byte[])` 原版不支持（通常抛 `NotSupportedException`）。

HybridCLR 没有外挂虚拟机，而是直接改 libil2cpp 源码，在四个位置开门：

| 改动点 | 本地证据 | 大白话 |
|---|---|---|
| 启动时多初始化一段 | `vm/Runtime.cpp:394` 调 `hybridclr::Runtime::Initialize()`；`hybridclr/Runtime.cpp:20-26` 注册 internal call、初始化元数据/解释器/转换模块 | 游戏一启动，HybridCLR 的“后台部门”就上岗 |
| 给 `MethodInfo` 加字段 | `il2cpp-class-internals.h:356-362`：`isInterpterImpl`、`interpData`、`methodPointerCallByInterp` 等 | 方法上多贴几个标签：这个方法由解释器实现、解释后的指令缓存放哪、解释器可调的指针是谁 |
| 接管 `Assembly.Load(byte[])` | `icalls/mscorlib/System/AppDomain.cpp:189` → `vm/MetadataCache.cpp:1015-1018` → `hybridclr/metadata/Assembly.cpp:100-177` | 原本没人接的电话，现在转给 HybridCLR 的加载器 |
| 给解释方法设定入口 | `vm/Class.cpp:1179` 设置 `isInterpterImpl`；`interpreter/InterpreterModule.cpp:419-436` 的 `InterpreterInvoke` 打包参数后进解释器 | 没有机器码的方法，调用时走“解释执行”这条通道 |

---

## 二、Why：为什么这样就能“AOT + 解释器”

### 2.1 两条执行路径共存

- **主包方法**：仍然有 IL2CPP 编译出的 `methodPointer`，CPU 直接跑机器码；
- **热更方法**：没有 AOT 机器码，`isInterpterImpl=true`，`invoker_method=InterpreterInvoke`，
  调用时进入解释器。

两条路径在**同一个 il2cpp 运行时**里，不是两套对象模型。

### 2.2 为什么 `Assembly.Load` 能“原生”工作

因为新程序集被塞进了 il2cpp 自己的元数据体系：

- 解析出的类型/方法挂到同一套 `Il2CppClass` / `MethodInfo`；
- 对象布局、GC、类型判断、接口转换都是同一套；
- 因此热更代码与 AOT 代码可以共享对象、互相调用。

官方说的“统一类型系统”“同一运行时”就是这个意思；与“外挂一个独立 VM + 适配器”的方案本质不同。

### 2.3 具体能力边界（先打个预防针）

“同一类型系统”是**运行时能力**，不等于 AOT 源码可以静态引用热更类型。
AOT 编译时 Hotfix DLL 还不存在，AOT 源码写 `new HotfixType()` 会直接编译失败。
AOT→热更的调用方式见 06 篇（反射 / 接口 / 委托 / AddComponent / Prefab）。

---

## 三、How：`Assembly.Load` 的完整重放

### 3.1 加载链

```
C#：Assembly.Load(hotfixBytes)
  → il2cpp 的 icall：AppDomain.cpp:189
  → MetadataCache::LoadAssemblyFromBytes（MetadataCache.cpp:1015）
  → HybridCLR：Assembly::LoadFromBytes（Assembly.cpp:100）
  → InterpreterImage 解析 DLL 的 PE/CLI 元数据（Assembly.cpp:116-124）
  → 建出 Il2CppAssembly / Il2CppImage / Il2CppClass / MethodInfo
  → InitRuntimeMetadatas（Assembly.cpp:174）
  → MetadataCache::RegisterInterpreterAssembly（Assembly.cpp:176）
```

关键源码片段（`Assembly.cpp`）：

```cpp
Il2CppAssembly* Assembly::Create(const byte* assemblyData, uint64_t length, ...)
{
    il2cpp::os::FastAutoLock lock(&il2cpp::vm::g_MetadataLock);
    uint32_t imageId = InterpreterImage::AllocImageIndex((uint32_t)length);
    InterpreterImage* image = new InterpreterImage(imageId);
    assemblyData = (const byte*)CopyBytes(assemblyData, length);
    LoadImageErrorCode err = image->Load(assemblyData, (size_t)length);
    ...
    image->InitBasic(image2);
    image->BuildIl2CppAssembly(ass);
    image->BuildIl2CppImage(image2);
    image->InitRuntimeMetadatas();
    il2cpp::vm::MetadataCache::RegisterInterpreterAssembly(ass);
    return ass;
}
```

### 3.2 首次调用的执行链

```
调用热更方法
  → MethodInfo.isInterpterImpl == true
  → InterpreterInvoke（InterpreterModule.cpp:419-436）把参数装进 StackObject 栈
  → Interpreter::Execute（Interpreter_Execute.cpp:1668）开始跑 HiOpcode
       ├─ 调 AOT 方法：CallNative* 指令 + MethodBridge 桥接
       └─ 调另一个解释方法：压新建 InterpFrame，继续解释
```

首次调用时，`GetInterpMethodInfo` 才把 IL 翻译成 HiOpcode，并缓存在
`methodInfo->interpData`（`InterpreterModule.cpp:635-650`），避免每次调用重复翻译。

### 3.3 一个具体案例

```csharp
// AOT 侧（LaunchProcess.cs:272-292 按序加载 HotFix.Framework.dll、HotFix.Game.dll；303-323 反射找入口）
System.Reflection.Assembly.Load(dllBytes);
var entryType  = hotfixAssembly.GetType("Hotfix.HotfixLauncher");   // hotfixAssembly = FindLoadedAssembly("HotFix.Game")
var mainMethod = entryType.GetMethod("MainAsync", BindingFlags.Public | BindingFlags.Static);
await (UniTask)mainMethod.Invoke(null, new object[] { s_launchView });
```

- `Assembly.Load` 之后，热更 DLL（`HotFix.Framework` / `HotFix.Game`）里的类型/方法进入 il2cpp 元数据体系；
- `GetType`/`GetMethod` 能查到它们，是因为动态注册已经完成；
- `Invoke` 进入的是解释器，而不是 AOT 机器码。

---

## 四、ELI5 一图流：只出不进的图书馆，加了登记处和临时阅览室

```
原版 IL2CPP：
  ┌─────────────── 图书馆 ───────────────┐
  │ 书架、目录在开业前焊死                │
  │ 新书？没有登记窗口，也进不了门        │
  │ Assembly.Load → ❌ NotSupported       │
  └──────────────────────────────────────┘

HybridCLR：
  ┌─────────────── 图书馆 ───────────────┐
  │ 📝 登记处：动态注册类型/方法（元数据） │
  │ 🪑 临时阅览室：解释器现场读新书        │
  │ 🪪 借书证：Assembly.Load 有门可进      │
  │ 📚 同一套书架、同一套目录（统一类型系统）│
  └──────────────────────────────────────┘
```

**你可以这样记**：

> HybridCLR 不是另盖一座图书馆，而是给原图书馆加了**登记处**（动态元数据注册）和
> **临时阅览室**（解释器），再把 `Assembly.Load` 的门打开。
> 新书（热更 DLL）登记后和旧书（AOT 代码）放在同一套书架上，所以能互相借阅。

---

## 五、自测（随学随考）

### 题目

1. 原版 IL2CPP 为什么不能 `Assembly.Load(byte[])`？
2. HybridCLR 改了哪四处关键位置？各起什么作用？
3. 为什么说它是“AOT + 解释器”，而不是“外挂一个虚拟机”？
4. `Assembly.Load` 之后，热更类型/方法被放到了哪里？
5. 热更方法第一次被调用时，IL 是在什么时候变成解释器指令的？

### 答案

1. 所有元数据在构建期固定，运行时没有动态注册入口；`Assembly.Load(byte[])` 不受支持。
2. 启动初始化（`Runtime.cpp`）、`MethodInfo` 加解释器字段（`il2cpp-class-internals.h`）、
   接管 `Assembly.Load` 的 icall（`AppDomain.cpp` → `MetadataCache.cpp` → `Assembly.cpp`）、
   给解释方法设 invoker 与 `isInterpterImpl`（`Class.cpp` / `InterpreterModule.cpp`）。
3. 主包方法仍是 AOT 机器码；热更方法在同一 il2cpp 运行时里走解释器；
   两者共享对象模型/GC/类型系统，不是两套 VM。
4. 注册进 il2cpp 自己的元数据体系：同一套 `Il2CppClass` / `MethodInfo`，
   并由 `MetadataCache::RegisterInterpreterAssembly` 登记。
5. 首次调用时由 `GetInterpMethodInfo` 懒转换（`HiTransform::Transform`），
   结果缓存在 `methodInfo->interpData`。

---

## 结语

HybridCLR 的关键是**打开 il2cpp 的“注册”与“调用”两个口子**：新程序集能登记进同一套元数据，
没有机器码的方法能走同一个运行时的解释器。理解这一点，后面的“五件套”和“AOT/热更边界”
都是这条主线上的自然结果。
