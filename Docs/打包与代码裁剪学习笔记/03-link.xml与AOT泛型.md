# 03 · link.xml 与 AOT 泛型（两种保命名单）

> 本篇范围：`link.xml` 与 `AOTGenericReferences.cs` 这两份名单各对抗**哪种**崩溃、写的内容为什么长得不一样、
> `AOTGenericReferences` 三个区块各是什么状态才正常、本项目手补名单的由来与维护动作。
> 结论经本仓库 14 包对照实验实证。

---

## 一、What：四个配置对象一张图

记忆口诀：

```
生产单（AOT）管"做哪些泛型"，
保留单（link.xml）管"别删哪些"，
剥离等级（Strip）管"删多狠"（02 篇），
编译配置（Compiler）管"跑多快"（02 篇）。
```

| 配置对象 | 管什么 | 落在哪 |
|---|---|---|
| `Managed Stripping Level` | 裁剪器删多狠 | Player Settings > Other Settings > Optimization |
| `IL2CPP Compiler Configuration` | C++ 编译优化多狠 | Player Settings > Other Settings > Configuration |
| `link.xml` | 保留清单：哪些不许删 | `HybridCLRData/Generated/link.xml`（自动）+ `Assets/link.xml`（手补） |
| `AOTGenericReferences.cs` | 生产单：登记热更用到的 AOT 泛型 | `HybridCLRData/Generated/AOTGenericReferences.cs` |

本篇只讲后两个（名单），前两个见 02 篇。

---

## 二、Why：两种名单对抗两种崩溃

两者缺一不可：

| | link.xml | AOTGenericReferences.cs |
|---|---|---|
| 管什么 | 别删我的代码（保住模板） | 这些泛型提前生成（具体组合） |
| 对抗的故障 | 裁剪误删 → `MissingMethodException` / `TypeLoadException` | 泛型缺 AOT 代码 → `ExecutionEngineException` |
| 写的是什么 | 开放泛型定义（`List\`1`、`Dictionary\`2`） | 闭合泛型实例（`List<int>`、`UniTask<object>`） |
| 谁消费 | UnityLinker（构建期） | 启动代码（运行期，见 `LaunchProcess.cs`） |

链路：裁剪阶段保住模板 → 翻译阶段按登记生成组合 → 运行时两者都在才不崩。
只有 link.xml：模板在但组合没生成，运行时缺 AOT 代码；只有 AOTGenericReferences：组合登记了但模板被裁，无东西可生成。

### 2.1 保留边界（为什么名单"写了就一定保住"）

link.xml 声明的内容在四个 Strip 等级下**都作为根保留**，不存在"某等级删名单里写了的"；
高等级危险在"删名单里**没写的**"。唯一例外：High 下 `features` 属性（remoting/sre/com）在不支持平台上被忽略——
本项目全是标准 `<type preserve="all" />` 写法，不受影响。

### 2.2 命名语法速记

- `List\`1` 的反引号数字（U+0060）是 ECMA-335 泛型元数（填几个类型参数）；`/` 表示嵌套类型。
- `<>c__0`、`<RunOnThreadPool>d__102` 是编译器为 lambda/闭包/状态机生成的编号，无业务含义。

---

## 三、How：AOTGenericReferences 三区块 + 手补名单

### 3.1 `PatchedAOTAssemblyList` —— 真生效

运行时补充元数据的 AOT DLL 清单。本项目消费点 `LaunchProcess.cs`：

```csharp
foreach (var aotDll in AOTGenericReferences.PatchedAOTAssemblyList)
{
    var bytes = await LaunchAssetHelper.LoadDllBytesAsync(UtilityAOT.AssetPath.GetAOTCodePath(aotDll));
    RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
}
```

清单宁多勿漏，全量加载最省事；想省内存可只加载 `mscorlib.dll` 等最常用的，报错再补。
DLL 来源 `HybridCLRData/AssembliesPostIl2CppStrip/<平台>/`（裁剪池，机制见 01 篇；
项目用 `CopyAOTCode()` 复制进 Bundles——池与列表**不需要一一对应**，01 篇 2.3 节）。

### 3.2 `constraint implement type` —— 为空是正常

记录泛型约束实现类型。为空 = 分析后未发现约束导致的不可共享泛型。
**唯一的手补位**：编译期分析不到的反射泛型实例。

### 3.3 `AOT generic types` / `RefMethods` —— 全注释是设计

泛型实例全部以注释列出，是提示不是生效代码。原因：HybridCLR 解决泛型缺失有两条路——
运行时补元数据（兜底，解释执行慢些）与 AOT 侧显式引用（性能好，需自己写代码）。
全注释防止误以为已生效。功能正常可不管这两个区块，靠 3.1 兜底。

### 3.4 本项目手补 link.xml 的由来（重要）

`Generate/All` 生成的名单**只覆盖热更程序集 TypeRef 表里的直接引用面**，两类类型是它的盲区，
必须手补进 `Assets/link.xml`（UnityLinker 自动合并 Assets 下所有 link.xml；Generate/All 只写自己的输出路径，
不清手补文件）：

```xml
<linker>
	<assembly fullname="YooAsset">
		<!-- internal class，工厂以 typeof(x).FullName 字符串 + Activator.CreateInstance 反射创建，
		     热更 TypeRef 无此类型；裁剪下构造函数被删，启动即崩 -->
		<type fullname="YooAsset.BuiltinFileSystem" preserve="all" />
		<type fullname="YooAsset.EditorFileSystem" preserve="all" />
		<type fullname="YooAsset.SandboxFileSystem" preserve="all" />
		<type fullname="YooAsset.WebNetworkFileSystem" preserve="all" />
		<type fullname="YooAsset.WebServerFileSystem" preserve="all" />
	</assembly>
	<assembly fullname="UniTask">
		<!-- 方法全部 [Conditional("UNITY_EDITOR")]，Player 编译时调用点被删；
		     UniTask.dll 内部仍有类型级引用，裁剪后一碰即 TypeLoadException -->
		<type fullname="Cysharp.Threading.Tasks.TaskTracker" preserve="all" />
	</assembly>
	<assembly fullname="Kurisu.AkiBT" preserve="all">
		<!-- 行为树节点经 [SerializeReference] 存于 .asset；Root/Sequence 等内置节点只出现在资产数据、
		     代码不直接引用，裁剪后真机资产加载报 Unknown managed type referenced -->
	</assembly>
</linker>
```

维护动作：真机报 `MissingMethodException` / `TypeLoadException`（反射/隐式构造被删）或 `Unknown managed type referenced`（`[SerializeReference]` 资产节点类型被删）时，把报错类型/程序集补进来，再跑 `HybridCLR/Generate/All` + 打包验证。

### 3.5 遗留核查项（名单之外的潜在缺口）

- 生成物含 `SortedSet<...>` / `TreeSet<...>` 实例，但 `Generated/link.xml` 未保留 `SortedSet\`1`——运行时真用到则需补；
- 名单只有 `ValueTuple\`2`——热更用到 3 元及以上元组需补 `ValueTuple\`3` ~ \`8`。

---

## 四、自测（随学随考）

### 题目

1. link.xml 和 AOTGenericReferences.cs 各对抗什么异常？写的内容有什么本质区别？
2. 只有 link.xml、没有 AOTGenericReferences，运行时会怎样？反过来呢？
3. `constraint implement type` 区块为空正常吗？什么情况下需要手动填？
4. `AOT generic types` 区块为什么全是注释？
5. `Generate/All` 生成的保留名单覆盖不到哪两类类型？各举本项目一个实例。
6. `List\`1` 的反引号和数字 1 是什么含义？

### 答案

1. link.xml 对抗裁剪误删（`MissingMethodException`/`TypeLoadException`），写**开放泛型定义**；
   AOTGenericReferences 对抗 AOT 泛型代码缺失（`ExecutionEngineException`），写**闭合泛型实例**。
2. 只有 link.xml：模板保住了但具体组合没生成，运行热更泛型时缺 AOT 代码；
   只有 AOTGenericReferences：组合登记了但模板被裁剪掉，无东西可生成——两者缺一不可。
3. 正常。为空 = 分析未发现约束导致的不可共享泛型。只有编译期分析不到的**反射泛型实例**才需要手补。
4. 它是"提示清单"不是"生效代码"：HybridCLR 有运行时补元数据（兜底）和 AOT 侧显式引用（性能）两条路，
   全注释防止误以为显式引用已自动生效。功能正常靠 3.1 的运行时兜底即可。
5. 其一：反射创建的类型（`typeof(x).FullName` + `Activator.CreateInstance`，热更 TypeRef 表无此引用）——
   如 `YooAsset.BuiltinFileSystem` 五兄弟；其二：内部仍有类型级引用但调用点被删的
   `[Conditional("UNITY_EDITOR")]` 类——如 UniTask 的 `TaskTracker`。
6. U+0060 反引号后接泛型元数：`List\`1` 表示 List 是带 1 个类型参数的开放泛型定义（ECMA-335 记法）。

---

## 结语

两份名单的本质是**在两个不同的时间点、用两种不同的粒度保命**：link.xml 在构建期对裁剪器喊"这些模板别删"，
AOTGenericReferences 在运行期对解释器说"这些组合的代码从元数据里现做"。前者防"删过头"，后者防"生成不足"；
一个面向构建工具，一个面向运行时。排障时先看异常类型：`Missing/TypeLoad` 查保留单，
`ExecutionEngineException` 查生产单——查错名单等于白查。
