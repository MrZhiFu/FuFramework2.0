# 06 · AOT 与热更的边界：谁能引用谁

> 本篇范围：AOT 与热更代码到底谁能静态引用谁；AOT 怎么调热更；项目里的真实入口；
> 纠正“AOT 可以直接 new 热更类型”的错误说法。
> 事实来源：`LaunchProcess.cs`、`ILaunchView.cs`、`.claude/rules/architecture/project-structure.md`、
> `module-boundary.md`、HybridCLR 官方《加载和运行》。

---

## 一、What：一张表说清边界

| 操作 | 能不能 | 说明 |
|---|---|---|
| 热更代码 → AOT 代码：静态 `new` AOT 类型、调 AOT 方法、继承/实现 AOT 类型 | **能** | 热更 DLL 编译时引用了 AOT 程序集，类型在编译期就存在 |
| AOT 代码 → 热更代码：静态 `new HotfixType()`、`hotObj.hotField` | **不能** | AOT 编译时热更 DLL 还不存在，Roslyn 直接编译失败 |
| AOT 代码 → 热更代码：运行时获取 | **能** | 反射、AOT 接口/基类、委托、`AddComponent(Type)`、Prefab 实例化 |
| AOT 读热更类型自己声明的字段 | **不能静态读** | 只能通过 AOT 接口/基类契约，或 `FieldInfo.GetValue` 反射 |
| DHE（旗舰版）下 AOT 静态引用热更程序集 | 理论前提成立 | 热更程序集被同时 AOT 编进主包；当前项目无 DHE |

一句话：

> **门是单向的：热更可以静态进 AOT；AOT 不能静态进热更，只能走运行时契约。**

---

## 二、Why：编译顺序决定的，不是风格问题

1. AOT 程序集先编译、先打进主包；此时热更 DLL（`HotFix.Framework.dll`、`HotFix.Game.dll`）不存在；
2. AOT 源码里写 `new Hotfix.SomeType()`，Roslyn 在编译 AOT 时找不到这个类型，**直接编译失败**；
3. IL2CPP 也只为 AOT 程序集生成机器码，不会为“还没下发的热更类型”生成静态引用。

项目规则也写死了这个方向：

- `.claude/rules/architecture/project-structure.md`：
  **“铁律：AOT 绝不能引用 Hotfix；热更可引用 AOT。”**
- `.claude/rules/architecture/module-boundary.md`：
  依赖方向 `AOT ← Hotfix/Framework ← Hotfix/Game`，**禁止反向**。

所以“AOT 代码可以直接 new 热更类型、读热更字段”这个说法是错的。
准确说法是：**AOT 只能在运行时通过契约拿到并操作热更对象。**

---

## 三、How：本项目真实怎么做

### 3.1 AOT 入口：`Assembly.Load` + 反射

`Unity/Assets/Scripts/AOT/Launch/LaunchProcess.cs`：

```csharp
// 272-292 行：按序加载 HotFix.Framework.dll、HotFix.Game.dll
for (var i = 0; i < sr_hotfixAssemblyNames.Length; i++)
{
    var dllBytes = await LaunchAssetHelper.LoadDllBytesAsync(dllPath, cancellationToken);
    if (FindLoadedAssembly(assemblyName) == null)
        System.Reflection.Assembly.Load(dllBytes);
}

// 303-323 行：在 HotFix.Game 中反射找入口并调用
var hotfixAssembly = FindLoadedAssembly(HOTFIX_GAME_ASSEMBLY_NAME);
var entryType  = hotfixAssembly.GetType("Hotfix.HotfixLauncher");
var mainMethod = entryType?.GetMethod("MainAsync",
    BindingFlags.Public | BindingFlags.Static);
await (UniTask)mainMethod.Invoke(null, new object[] { s_launchView });
```

这里没有 `new HotfixLauncher()`，而是 `Assembly.Load` + `GetType` + `GetMethod` + `Invoke`。
原因就是 AOT 侧在编译期不知道 `Hotfix.HotfixLauncher` 这个类型。

### 3.2 契约：AOT 定义接口，热更实现/消费

`Unity/Assets/Scripts/AOT/Launch/ILaunchView.cs` 定义在 AOT，由 AOT 的 `LaunchView` 实现，
作为参数传给热更入口。`AOT/Launch/README.md:98`：

> “加载界面接口，定义在 AOT，供 HotfixLauncher 通过接口类型消费（`SetTip`/`Close`），
> 保证 AOT → Hotfix 的契约解耦。”

这类接口的价值：**契约由 AOT 定义，调用方可以按接口类型使用对象，不需要知道热更具体类型。**
如果方向反过来（AOT 要调热更实现），AOT 先用反射创建实例，再 cast 成 AOT 接口，
后续调用就没有反射开销。

### 3.3 官方列出的五种 AOT→热更方式

| 方式 | 是否用反射 | 适用场景 |
|---|---|---|
| 反射 `Invoke` | 是 | 启动入口，简单直接（本项目入口就是这种） |
| `Delegate.CreateDelegate` | 仅创建时 | 高频调用；**委托类型必须定义在 AOT** |
| AOT 接口 + 热更实现 | 仅创建实例时 | 大型项目推荐，日常调用零反射开销 |
| 动态 `AddComponent(Type)` | 仅获取 Type | 动态挂载热更 MonoBehaviour |
| 实例化挂有热更脚本的 Prefab | 否 | 官方推荐的入口初始化方式，与原生流程一致 |

### 3.4 字段与泛型的细节

- **读字段**：通过 AOT 接口/基类只能访问契约声明的成员；热更类型自己声明的字段，
  AOT 侧只能反射 `FieldInfo.GetValue`。
- **泛型**：热更代码使用未在 AOT 中实例化的泛型（如 `List<热更类型>`）时，
  需要 `LoadMetadataForAOTAssembly` 补充 AOT 元数据，让解释器取得泛型方法的 IL 体。
  这是“热更代码用 AOT 泛型”的支持，不是“AOT 源码静态引用热更类型”。
- **DHE 例外**：只有 DHE 模式下热更程序集也被 AOT 编译进主包，AOT 侧在编译期才看得见它；
  当前项目是社区版 8.12.0，没有 DHE（见 07 篇）。

---

## 四、ELI5 一图流：两个房间，一扇单向门

```
┌────────────────────┐        ┌────────────────────┐
│   AOT 房间          │        │   热更房间          │
│   （先建好、随包）    │        │   （后下发）        │
│                    │        │                    │
│  想进热更房间？      │        │  想进 AOT 房间？     │
│  ❌ 不能直接推门     │        │  ✅ 直接推门         │
│  （静态引用编译失败） │        │  （静态引用 AOT）    │
│                    │        │                    │
│  只能走：            │        │                    │
│  🛎️ 前台（反射）     │        │                    │
│  📞 对讲机（接口/委托）│        │                    │
│  🏭 装配线（Prefab）  │        │                    │
└────────────────────┘        └────────────────────┘
```

**你可以这样记**：

> 热更房间是后来才盖的，AOT 房间在建的时候就不知道它的门牌号，所以不能直接推门。
> 但热更房间一直看着 AOT 房间盖起来，所以它能直接进去。
> AOT 要找热更，只能先打前台电话（反射）或装对讲机（接口/委托）。

---

## 五、常见误区纠正

### ❌ 错误说法

> “AOT 代码可以直接 new 热更类型、读热更字段。”

### ✅ 正确说法

> **热更代码可以直接调 AOT 代码；AOT 代码不能静态 new 热更类型或直接访问热更字段，
> 只能通过反射、AOT 接口/基类、委托、AddComponent、Prefab 实例化等运行时方式操作热更对象。**
> 本项目 AOT 入口就是按序 `Assembly.Load(HotFix.Framework.dll、HotFix.Game.dll)` + 反射调用 `HotfixLauncher.MainAsync(ILaunchView)`（入口在 `HotFix.Game`）。

### 为什么“无缝互调”会让人误会

官方说的“统一类型系统 / 无缝互调”是**运行时层面**：热更类型加载后，和 AOT 类型共用同一套
`Il2CppClass`/`MethodInfo`/对象布局，所以可以做接口转换、泛型容器、反射、虚方法分派、
MonoBehaviour 挂载等。**它不是**说 AOT 源码在编译期可以引用一个还不存在的类型。

---

## 六、自测（随学随考）

### 题目

1. 热更代码能不能静态 `new` AOT 类型？AOT 代码能不能静态 `new` 热更类型？
2. 为什么 AOT 不能静态引用热更类型？用编译顺序解释。
3. 本项目 AOT 侧是怎么进入热更逻辑的？用了哪些运行时手段？
4. 官方列出的五种 AOT→热更方式是什么？哪一种最适合高频调用？
5. “AOT 泛型补充元数据”是在解决什么？它算不算 AOT 静态引用热更类型？

### 答案

1. 热更能静态 `new` AOT 类型；AOT 不能静态 `new` 热更类型。
2. AOT 先编译，编译时热更 DLL 还不存在，Roslyn 找不到类型；IL2CPP 也不会为未下发的类型生成静态引用。
3. 按序 `Assembly.Load(dllBytes)` 加载 `HotFix.Framework`、`HotFix.Game` → 在 `HotFix.Game` 里 `GetType("Hotfix.HotfixLauncher")` → `GetMethod("MainAsync")` → `Invoke`；
   通过 AOT 定义的 `ILaunchView` 接口传参。
4. 反射、`Delegate.CreateDelegate`、AOT 接口 + 热更实现、`AddComponent(Type)`、Prefab 实例化；
   高频调用适合“AOT 接口 + 热更实现”（创建时一次反射，后续零反射）。
5. 解决热更代码使用 AOT 中未实例化泛型（如 `List<热更类型>`）时缺少 IL 函数体的问题；
   它补的是 AOT 泛型方法的 IL 元数据，不是让 AOT 源码静态引用热更类型。

---

## 结语

AOT 与热更的边界不是“谁更强”，而是**编译顺序决定的物理边界**。
记住一扇单向门：热更可静态进 AOT，AOT 只能通过反射/接口/委托/Prefab 等运行时契约进热更。
把这条边界记牢，就不会再写出“AOT 里直接 new 热更类”的代码，也不会误读官方的“无缝互调”。
