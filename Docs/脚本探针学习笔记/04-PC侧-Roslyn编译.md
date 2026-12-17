# 04 · PC 侧：Roslyn 编译（源码变 DLL）

> 本篇范围：一段 `probe.cs` 的字符串，怎么变成一段可以 `Assembly.Load` 的字节。注入的 using 从哪来、引用了哪些程序集、编译参数怎么定、编译失败时怎么把错误说清楚。

---

## 一、What：编译就是在内存里跑一次 C# 编译器

Roslyn 是 .NET 官方的 C# 编译器，它本身就是一组库。意味着你可以**在程序里调用它**，把一个字符串编译成程序集——不需要开 `csc.exe`，也不落地任何文件。

核心就四句（`Editor/Handlers/DeviceScriptExecutionHandler.cs` 的 `CompileProbe`）：

```csharp
SyntaxTree tree = CSharpSyntaxTree.ParseText(fullSource);            // ① 解析成语法树
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
    .WithOptimizationLevel(OptimizationLevel.Debug);                  // ② 编译选项
var compilation = CSharpCompilation.Create(assemblyName, new[]{ tree },
    ScriptExecutionHandler.GetReferences(), options);                // ③ 组装
EmitResult result = compilation.Emit(dllStream, pdbStream, options: emitOptions);  // ④ 发射
```

- `OutputKind.DynamicallyLinkedLibrary` = 生成的是 **DLL**（不是可执行文件）
- `OptimizationLevel.Debug` = 不优化，方便出错时定位到行号
- `assemblyName = "DeviceProbe_" + GUID` = 每次编译一个**唯一名字**，避免与已加载的程序集重名

---

## 二、Why：为什么在 PC 编译，而不是把源码发给设备

### 2.1 设备上没有编译器

HybridCLR 负责的是**加载**热更程序集，它不做编译。设备里没有任何组件能把 C# 文本变成 IL。

所以"在设备上执行任意 C#"这个需求，只有两条路：

| 方案 | 做法 | 代价 |
|---|---|---|
| 把编译器也塞进包里 | 打包 Roslyn 到设备 | 包体 +几 MB，解释执行下编译极慢，几乎不可用 |
| **在 PC 编译好送过去**（采用） | PC 用 Roslyn 编成 DLL，只传 DLL | 传输几十 KB，设备只做"加载 + 调用" |

### 2.2 这是整个设计里最关键的一刀

把"编译"留在 PC，设备侧的工作就退化成一个非常小的任务：**收到字节 → 加载 → 调用**。第 5 篇你会发现设备侧只有 3 个文件、约 850 行，其中核心逻辑不到 200 行。

### 2.3 代价：两端必须"说同一种类型"

编译在 PC 上进行，用的是 **PC 上加载的程序集**作为引用。如果探针里写了一个设备上没有的类型，PC 编译能过，设备加载会失败。

这就是第 5 篇要讲的 `PROBE_LOAD_FAILED` 的来源。

---

## 三、How：编译前要补的三样东西

### 3.1 补 using

用户写的 `probe.cs` 通常很短，不会写一长串 using。PC 侧会在源码前面**注入**一批默认 using（`Editor/Handlers/ScriptExecutionHandler.Injection.cs` 的 `AutoUsings`）：

```csharp
"using System;",
"using System.Collections.Generic;",
"using UnityEngine;",
"using UnityEditor;",              // 注意：真机版会被剥掉
"using FairyGUI;",
"using Cysharp.Threading.Tasks;",
"using AOT;",
"using Hotfix;",
"using Hotfix.Framework.Core;",    // ModuleManager
"using Hotfix.Game.Config;",       // 配置表
"using Hotfix.Game.Proto;",        // 协议消息
"using Hotfix.Game.UI;",
"using UnityCliBridge.Models;",    // IScriptTask 所在命名空间
```

**真机版会剥掉 `using UnityEditor;`**——设备上没有这个程序集。剥掉之后，探针里一旦写了 `UnityEditor.xxx`，PC 编译阶段就会报 `CS0246`，而不是等到运行时才炸。这是**把错误提前到了编译期**。

### 3.2 补引用（references）

`ScriptExecutionHandler.GetReferences()` 收集三类 DLL 作为编译引用：

```csharp
AddDllsFromDirectory(refs, seen, Path.Combine(dataPath, "Managed"));
AddDllsFromDirectory(refs, seen, Path.Combine(dataPath, "NetStandard", "ref", "2.1.0"));
AddDllsFromDirectory(refs, seen, Path.Combine(dataPath, "Managed", "UnityEngine"));

// 再加上当前 AppDomain 里已经加载的所有程序集
foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
{
    if (assembly.IsDynamic) continue;
    var location = assembly.Location;              // 动态程序集没有磁盘位置，跳过
    if (!seen.Add(Path.GetFullPath(location))) continue;   // 去重
    refs.Add(MetadataReference.CreateFromFile(location));
}
```

关键点：

- **`AppDomain.CurrentDomain.GetAssemblies()`** 意味着"编辑器里加载过的程序集都能被探针引用"——包括 `HotFix.Framework`、`HotFix.Game`、`AOT`、`FairyGUI`、`UniTask`。所以探针里可以直接写 `ModuleManager` 等项目类型。
- **`HashSet<string> seen`** 去重，同时防止同一个 DLL 从两个目录被加两次（Roslyn 会因为重复引用报错）。
- 结果**缓存**在 `mCachedReferences` 里——第一次编译要扫几百个 DLL，之后复用。

### 3.3 补 Helper 代码

`ScriptExecutionHandler.HelperCode` 是一段固定追加到末尾的辅助类（提供 `Inspect` / `InspectType`，用于在探针里快速看一个对象的成员与类型）。它被拼在用户代码后面：

```csharp
string fullSource = ScriptExecutionHandler.InjectUsings(code, mDeviceUsings) + "\n" + ScriptExecutionHandler.HelperCode;
```

### 3.4 编译失败怎么处理

`Emit` 之后检查 `EmitorResult.Success`，失败时把每条 `DiagnosticSeverity.Error` 的诊断收集成 `compilationErrors` 返回给调用方：

```json
{
  "success": false,
  "error": "Compilation failed",
  "compilationErrors": [
    "(14,7): error CS0246: The type or namespace name 'Game' could not be found …"
  ]
}
```

`Diagnostics` 里还有一部分逻辑专门做**成员名建议**：遇到 `CS0117`（类型上没有这个成员）或 `CS1061`（对象上没有这个方法）时，会解析错误行，反射出目标类型的真实成员名，作为 `suggestions` 一起返回。这样"我写错了成员名"能立刻看到正确写法。

### 3.5 一次真实的编译失败案例

移植这套代码到本项目时，第一次跑 `script_execute` 得到的错误是：

```
(14,7): error CS0246: The type or namespace name 'Game' could not be found
(19,7): error CS0246: The type or namespace name 'Framework' could not be found
(20,7): error CS0246: The type or namespace name 'Table' could not be found
```

原因：`AutoUsings` 里的 using 是**参考项目**的命名空间（`Game.Runtime`、`Kurisu.AkiBT`、`Cartel.ProtobufMsg`、`Table`），本项目的对应物是 `Hotfix.*` 与 `AOT`。

**这说明了 AutoUsings 是"项目特定的"**——换一个项目，第一件要改的就是这张表。

---

## 四、自测（随学随考）

### 题目

1. 探针为什么必须编译成 DLL，而不能把 C# 源码直接发给设备？
2. `AppDomain.CurrentDomain.GetAssemblies()` 这一行，让探针能做什么在普通脚本里做不到的事？
3. 为什么真机版要特意剥掉 `using UnityEditor;`？不剥会怎样？
4. 编译引用为什么要去重？什么情况下会重复？
5. 报 `CS0246: The type or namespace name 'XXX' could not be found`，最可能的两个原因是什么？

### 答案

1. 设备上没有 C# 编译器（HybridCLR 只负责加载，不负责编译）。要么把整个 Roslyn 塞进包（体积大、解释执行下极慢），要么在 PC 编好只传 DLL——项目选择了后者。
2. 它把**当前已加载的所有程序集**都作为编译引用，所以探针里可以直接使用热更程序集（`HotFix.Framework` 框架 + `HotFix.Game` 游戏逻辑）、`AOT`、`FairyGUI`、`UniTask` 等类型，不需要额外配置引用列表。
3. 设备上没有 `UnityEditor` 程序集。不剥的话，探针在 PC 上编译能过（编辑器里有这个程序集），但设备 `Assembly.Load` 时会因缺少引用程序集而失败——错误从编译期被推迟到运行期。剥掉后，代码里写 `UnityEditor.*` 立刻在 PC 报 `CS0246`。
4. 同一个 DLL 可能同时出现在 `Managed/` 目录和 `AppDomain` 的已加载列表里，Roslyn 会因"重复引用"报错。所以要 `HashSet` 去重。
5. ①`AutoUsings` 里写的是别的项目的命名空间（换项目后没改）；②探针引用了项目里不存在的类型，或该程序集没被加载。

> 下一站：DLL 送到手机了，设备侧怎么把一个字节数组变成能调用的方法？
