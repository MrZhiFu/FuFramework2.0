# HybridCLR 与 IL2CPP 打包配置指南

> 学习向文档。结论经本仓库 14 包对照实验（2026-11-30 至 12-02）实证。
> 事实基线：HybridCLR 8.12.0 · Unity 2022.3.33f1c1 · 热更程序集 Hotfix。

---

## 一、四个配置对象

记忆口诀：

```
生产单（AOT）管"做哪些泛型"，
保留单（link.xml）管"别删哪些"，
剥离等级（Strip）管"删多狠"，
编译配置（Compiler）管"跑多快"。
```

| 配置对象 | 管什么 | 落在哪 |
|---|---|---|
| `Managed Stripping Level` | 裁剪器删多狠 | Player Settings > Other Settings > Optimization |
| `IL2CPP Compiler Configuration` | C++ 编译优化多狠 | Player Settings > Other Settings > Configuration |
| `link.xml` | 保留清单：哪些不许删 | `HybridCLRData/Generated/link.xml`（自动）+ `Assets/link.xml`（手补） |
| `AOTGenericReferences.cs` | 生产单：登记热更用到的 AOT 泛型 | `HybridCLRData/Generated/AOTGenericReferences.cs` |

**本项目定案**（code_14 实证）：`Stripping = Medium` + `Compiler = Release` + `Assets/link.xml` 6 条手补名单。Low 已被官方标注即将弃用，勿选。

---

## 二、link.xml 与 AOTGenericReferences 的分工

两者对抗**两种不同的崩溃**，缺一不可：

| | link.xml | AOTGenericReferences.cs |
|---|---|---|
| 管什么 | 别删我的代码（保住模板） | 这些泛型提前生成（具体组合） |
| 对抗的故障 | 裁剪误删 → `MissingMethodException` / `TypeLoadException` | 泛型缺 AOT 代码 → `ExecutionEngineException` |
| 写的是什么 | 开放泛型定义（`List\`1`、`Dictionary\`2`） | 闭合泛型实例（`List<int>`、`UniTask<object>`） |
| 谁消费 | UnityLinker（构建期） | 启动代码（运行期，见 `LaunchProcess.cs`） |

链路：裁剪阶段保住模板 → 翻译阶段按登记生成组合 → 运行时两者都在才不崩。
只有 link.xml：模板在但组合没生成，运行时缺 AOT 代码；只有 AOTGenericReferences：组合登记了但模板被裁，无东西可生成。

**保留边界**：link.xml 声明的内容在四个 Strip 等级下**都作为根保留**，不存在"某等级删名单里写了的"；
高等级危险在"删名单里**没写的**"。唯一例外：High 下 `features` 属性（remoting/sre/com）在不支持平台上被忽略——
本项目全是标准 `<type preserve="all" />` 写法，不受影响。

**命名语法**：`List\`1` 的反引号数字（U+0060）是 ECMA-335 泛型元数（填几个类型参数）；`/` 表示嵌套类型。
`<>c__0`、`<RunOnThreadPool>d__102` 是编译器为 lambda/闭包/状态机生成的编号，无业务含义。

### 本项目手补 link.xml 的由来（重要）

`Generate/All` 生成的名单**只覆盖热更程序集 TypeRef 表里的直接引用面**，两类类型是它的盲区，
必须手补进 `Assets/link.xml`（UnityLinker 自动合并 Assets 下所有 link.xml；Generate/All 只写自己的输出路径，不清手补文件）：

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
</linker>
```

维护动作：真机启动崩 `MissingMethodException` / `TypeLoadException` 时，把报错类型补进来再打包验证。

---

## 三、AOTGenericReferences.cs 三区块

由 HybridCLR 生成，本质是「参考清单」而非开箱即用的补丁。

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
DLL 来源 `HybridCLRData/AssembliesPostIl2CppStrip/<平台>/`（裁剪后 AOT 程序集，项目用 `CopyAOTCode()` 复制进 Bundles）。

### 3.2 `constraint implement type` —— 为空是正常

记录泛型约束实现类型。为空 = 分析后未发现约束导致的不可共享泛型。
**唯一的手补位**：编译期分析不到的反射泛型实例。

### 3.3 `AOT generic types` / `RefMethods` —— 全注释是设计

泛型实例全部以注释列出，是提示不是生效代码。原因：HybridCLR 解决泛型缺失有两条路——
运行时补元数据（兜底，解释执行慢些）与 AOT 侧显式引用（性能好，需自己写代码）。
全注释防止误以为已生效。功能正常可不管这两个区块，靠 3.1 兜底。

---

## 四、HybridCLR 8.12.0 配置项

`Unity/ProjectSettings/HybridCLRSettings.asset` 关键项：

| 配置项 | 本项目值 | 说明 |
|---|---|---|
| 热更新 Assembly Definitions | HotFix.asmdef | 只有登记的 asmdef 才编译成热更 DLL |
| Hot Update Dlls | 空 | 与 asmdef 二选一，勿重复登记 |
| Hot Update Dll Compile Output Root Dir | `HybridCLRData/HotUpdateDlls` | CompileDll 输出地；顺带产出的 AOT DLL 是编译副产品，忽略 |
| Stripped AOT Dll Output Root Dir | `HybridCLRData/AssembliesPostIl2CppStrip` | 裁剪后 AOT DLL，补充元数据的**真正来源** |
| Output Link File | `HybridCLRData/Generated/link.xml` | 每次生成覆盖重写，**勿手改**；额外保留写 `Assets/link.xml` |
| Output AOT Generic Reference File | `HybridCLRData/Generated/AOTGenericReferences.cs` | 同上，勿手改 |

**`patchAOTAssemblies` 在 8.12.0 是死配置**（实测矫正）：唯一出口 `SettingsUtil.AOTAssemblyNames`
（`SettingsUtil.cs:112`）无任何消费者，无一致性检查；本项目留空且真机热更完整跑通。
"必须配置否则运行时抛异常"是旧版本行为，8.12.0 留空即可。

---

## 五、Managed Stripping Level 四档（实测口径）

| 等级 | 行为 | 对本项目 |
|---|---|---|
| Minimal | 只搜 .NET 类库，不碰包程序集与自有代码 | 未实测，比 Low 更保守 |
| Low | 有条件翻程序集（场景没引用才翻） | **官方标注即将弃用，勿选** |
| Medium | 部分搜索所有程序集 | **本项目定案值** |
| High | 全面搜索，能删就删 | 未实测；等级越高对名单完整性要求越苛刻 |

14 包对照实验结论：

- Low + 无手补名单：崩 `BuiltinFileSystem`（YooAsset 反射构造被裁）
- Low + 名单仅 YooAsset×5：Managed 层全过；Debug 编译崩 `CpuInfo::Create()`（模拟器转译层特有），Master 编译崩 `TaskTracker`（UniTask 内部引用殃及）
- Low + 名单 6 条：跑通
- **Medium + Release + 名单 6 条：跑通（定案）**

裁剪只作用于 AOT 程序集；热更 DLL 由 HybridCLR 解释器执行，完全不参与 UnityLinker。

---

## 六、IL2CPP Compiler Configuration 三档

| 选项 | 编译速度 | 运行性能 | 崩溃堆栈可读性 |
|---|---|---|---|
| Debug | 最快 | 最慢 | 最好（完整方法链） |
| Release | 中等 | 较快 | 一般（少一两个中间方法） |
| Master | 最慢 | 最快 | 较差（优化最激进） |

**本项目定案 Release**：测试包兼顾速度与堆栈可读性；正式发布回归测试充分后切 Master。

实测陷阱：`PlayerSettings.SetIl2CppCompilerConfiguration` 等 API 设置后，必须 `SaveAssets()`
且**确认 `ProjectSettings.asset` 落盘**再打包——曾出现"API 成功但未持久化、编辑器重启后回退"，
靠对比各 APK 的 `libil2cpp.so` MD5 才定位。

---

## 七、排障速查

| 症状 | 根因 | 处理 |
|---|---|---|
| 崩 `MissingMethodException: Default constructor not found for type X` | 反射创建的类型构造被裁 | X 补进 `Assets/link.xml` |
| 崩 `TypeLoadException: Could not load type X` | 类型定义被裁或内部引用殃及 | 同上；第三方 Conditional 类保留整类型 |
| 崩 `ExecutionEngineException: no ahead of time (AOT) code` | 热更泛型实例未预生成 | 靠补充元数据兜底；性能敏感则 AOT 侧显式引用，或 `[Preserve]` / `AlwaysLinkAssembly` |
| 模拟器 native 崩 `il2cpp::os::CpuInfo::Create()` | Debug 编译 + x86 转译层组合问题 | 换 Release/Master 编译；真机 arm64 无此问题 |
| 热更行为与代码不符 | 出包顺序反了 | 按 fu-device-build 顺序：DLL → 资源包 → APK |

### 遗留核查项（名单之外的潜在缺口）

- 生成物含 `SortedSet<...>` / `TreeSet<...>` 实例，但 `Generated/link.xml` 未保留 `SortedSet\`1`——运行时真用到则需补；
- 名单只有 `ValueTuple\`2`——热更用到 3 元及以上元组需补 `ValueTuple\`3` ~ \`8`。
