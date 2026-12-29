# FuFramework Core

## 1. 简介

Core 不是业务模块，而是整个热更框架的**基座**，提供：

- 模块生命周期管理：`ModuleBase` + `ModuleManager`
- Unity 帧驱动与游戏控制中枢：`GameDriven`
- 可取消异步基础设施：`ICancelAsync` / `CancellationBarrier` / `CancellationTokenIssuer`
- 通用数据结构、扩展方法、工具集、单例、引用池、任务池、序列化器

Core 位于 `Unity/Assets/Scripts/Hotfix/Framework/Core/`，属于 `HotFix.Framework` 程序集。它不得反向引用任何业务模块（见 `architecture/module-boundary.md`）。

> **R1 变更（提交 b4554fad）**：`GlobalModule` 与各模块的 `static Instance` 已删除。模块的**唯一访问入口**是 `ModuleManager.GetModule<T>()`。禁止新增 `GlobalModule` 或模块级 `static Instance`。

## 2. 架构与帧驱动

```
Unity 引擎帧回调
      │
      ▼
┌──────────────────────────────────────────────┐
│ GameDriven（MonoSingleton<GameDriven>）       │
│  Update / LateUpdate / FixedUpdate            │
│  持有委托：                                   │
│    m_OnUpdate / m_OnLateUpdate                │
│    m_OnFixedUpdate / m_OnPerSecondUpdate      │
│    m_DisposeModules                           │
│    m_OnApplicationPause / m_OnApplicationFocus│
└───────────────┬──────────────────────────────┘
                │ 启动完成后由 HotfixLauncher.HookGameDriven 挂接
                ▼
┌──────────────────────────────────────────────┐
│ ModuleManager（静态）                         │
│  Update / LateUpdate / FixedUpdate            │
│  PerSecondUpdate / Dispose / CancelAllAsync   │
│  逐模块 IsAlive 判定 + try/catch               │
└───────────────┬──────────────────────────────┘
                ▼
   ModuleBase 子类（Config / Fsm / UI / ...）
```

要点：

- **模块不自己起 MonoBehaviour、不写 Update**。帧回调统一经 `GameDriven` 委托进入 `ModuleManager`，再由 `ModuleManager` 分发到各模块；应用暂停/焦点回调（`OnApplicationPause` / `OnApplicationFocus`）同样经这条链路转发。
- `GameDriven : MonoSingleton<GameDriven>`，首次访问 `GameDriven.Instance` 时自动创建 `DontDestroyOnLoad` 的 GameObject。实际创建点是热更侧 `HotfixLauncher.HookGameDriven()`。
- **AOT / Hotfix 边界**：AOT 的 `LaunchProcess` 按序加载 `HotFix.Framework`、`HotFix.Game` 后，在 `HotFix.Game` 中反射查找 `Hotfix.HotfixLauncher.MainAsync` 并调用；AOT 绝不直接引用 `GameDriven` 或任何热更类型。`GameDriven` 属于 `HotFix.Framework` 程序集。

## 3. 模块生命周期（ModuleBase）

`ModuleBase` 是纯 C# 抽象类（不依赖 MonoBehaviour），由 `ModuleManager` 驱动。真实签名与可见性如下：

```csharp
public abstract class ModuleBase
{
    /// 存活标记：由 ModuleManager 在注册成功时置 true、释放后置 false。
    public bool IsAlive { get; internal set; }

    protected internal virtual void OnInit() { }

    protected internal virtual void OnUpdate(float deltaTime, float unscaledDeltaTime) { }

    protected internal virtual void OnLateUpdate(float deltaTime, float unscaledDeltaTime) { }

    protected internal virtual void OnFixedUpdate() { }

    protected internal virtual void OnSecondUpdate() { }

    protected internal virtual void OnApplicationPause(bool pauseStatus) { }

    protected internal virtual void OnApplicationFocus(bool focusStatus) { }

    protected internal virtual void OnDispose() { }
}
```

驱动节奏：

| 模块方法 | 驱动来源（ModuleManager） | 时间源 |
|---|---|---|
| `OnUpdate(deltaTime, unscaledDeltaTime)` | `ModuleManager.Update` | `Time.deltaTime` / `Time.unscaledDeltaTime` |
| `OnLateUpdate(...)` | `ModuleManager.LateUpdate` | 同上 |
| `OnFixedUpdate()` | `ModuleManager.FixedUpdate` | 固定帧 |
| `OnSecondUpdate()` | `ModuleManager.PerSecondUpdate` | 无缩放时间累计器 |
| `OnApplicationPause(bool)` | `ModuleManager.OnApplicationPause` | Unity 应用暂停/恢复回调 |
| `OnApplicationFocus(bool)` | `ModuleManager.OnApplicationFocus` | Unity 应用焦点回调 |
| `OnDispose()` | `ModuleManager.Dispose` | — |

> 命名注意：模块方法是 **`OnSecondUpdate`**，管理器的驱动方法是 **`PerSecondUpdate`**，`GameDriven` 的委托字段是 **`m_OnPerSecondUpdate`**。三者不同名，勿混用。
>
> 每秒驱动用 `Time.unscaledDeltaTime` 累加，并用 `while` 补齐卡顿跨过的整数秒——暂停（`timeScale = 0`）时心跳/超时类逻辑仍需触发。

## 4. 注册与访问（ModuleManager）

`ModuleManager` 为静态类，实际公开 API 只有以下这些：

```csharp
// 注册（无参，内部 new T() / 复用已有实例重新初始化）
public static void RegisterModule<T>() where T : ModuleBase, new();

// 获取（唯一访问入口）
public static T GetModule<T>() where T : ModuleBase;

// 帧驱动
public static void Update(float deltaTime, float unscaledDeltaTime);
public static void LateUpdate(float deltaTime, float unscaledDeltaTime);
public static void FixedUpdate();
public static void PerSecondUpdate();

// 释放（逆序、幂等）
public static void Dispose();

// 取消所有 ICancelAsync 模块并等待清理完成
public static async UniTask CancelAllAsync();
```

### 4.1 RegisterModule<T>()

- 签名是**无参泛型** `RegisterModule<T>() where T : ModuleBase, new()`，由管理器内部 `new T()`。
- **首次启动**：`new T()` → 先加入 `ModuleList` → `OnInit()` → 置 `IsAlive = true`。先入列是为了让 `OnInit` 内的 `GetModule<T>()` 自取可用。
- **重启复用**：若 `GetModule<T>()` 已能取到实例，则直接对该实例再次 `OnInit()` 并置 `IsAlive = true`（见 6.3）。
- **失败处理**：`OnInit` 抛异常时不向调用方泄漏。
  - 首次分支：`IsAlive = false` 并**从 `ModuleList` 移除**（不留半初始化实例）。
  - 重启分支：`IsAlive = false`（实例保留，供下次重启再尝试）。
  - 两种情况都不会被帧驱动。

### 4.2 GetModule<T>()

- 线性遍历 `ModuleList`，按 `is T` 返回首个匹配实例，未找到返回 `null`。
- **重启排水窗口**（`Dispose` 之后、重新初始化之前）仍可能返回已释放实例，此时 `IsAlive == false`。调用方若在此窗口内使用，必须自行判断 `IsAlive`。
- 这是模块的**唯一访问入口**；Editor 工具通过 `HotfixReflection.GetModuleInstance(moduleType)` 间接走同一个 `GetModule<T>()`。

### 4.3 Dispose()

- 遍历顺序：**从后往前逆序释放**（后注册的先关闭）。
- 幂等：`IsAlive == false` 的模块直接跳过，重复调用不会二次 `OnDispose`。
- 单个模块 `OnDispose` 抛异常只记日志（`LogWarning`），并在 `finally` 中无条件置 `IsAlive = false`，避免脏实例继续被帧驱动。
- **模块实例保留在 `ModuleList` 中**，供重启时 `RegisterModule<T>()` 复用并重新初始化。

### 4.4 注册位置与顺序

全部注册集中在 `Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs`（`HotFix.Game` 程序集），由 `MainAsync` 依次调用：

1. `InitFGUI()`——注册 FairyGUI 自定义加载器与自定义组件绑定。
2. `HookGameDriven()`——把 `ModuleManager` 方法挂到 `GameDriven` 委托。
3. `RegisterBaseModules()`——基础模块（不依赖配置数据）：
   `Config → Fsm → Procedure → Event → ActionScheduler → ObjectPool → Timer → Asset → Rendering → UI → Save → Localization`（随后注入 `LanguagePersistence`）。
4. `InitDependenciesAsync(launchView)`——加载配置表与公共 UI 资源包，注入 UI/本地化配置提供者（`SetUIConfigProvider`/`SetLocalizationTable`）与多语言取词依赖。
5. `RegisterFeatureModules()`——功能模块（可能依赖配置数据）：
   `RedDot → Guide → Model → Scene → Sound → Entity → Download → Web → Network`（各模块注册后经 `SetConfigProvider` 注入配置提供者、经 `SetPersistence` 注入持久化；`NetworkModule.SetRegistryProvider` 注入生成的 `MessageRegistry`）。
6. 编辑器 / Development 构建下启动 `DeviceProbeServer`，随后 `EnterGame()` 进入游戏。

**注册顺序不可随意改**：依赖关系只靠注册顺序保证。新增模块需评估落在基础组还是功能组，以及相对相邻模块的先后。配置表必须在依赖它的模块（Sound、Entity 等）初始化前加载。

## 5. 生命周期契约

来自 `.claude/rules/framework/module-system.md` 与 `ModuleBase` 代码注释，模块实现必须满足：

1. **`OnInit` 必须可重复调用**：每次进入新生命周期都要清空本模块的静态缓存、注册表、订阅与在途状态，不得假定是首次调用。重启（`RestartGame`）会复用同一实例再次 `OnInit`。
2. **`OnDispose` 必须释放资源并把静态状态置为可重建态**：下一次 `OnInit` 能从零重建，不残留上次运行的委托、集合条目或单例。
3. **存活判定只认 `IsAlive`**：不得用 `static Instance` 是否为 null 判断生命周期（该模式已删除）。排水窗口内 `GetModule<T>()` 仍可能返回已释放实例。
4. **模块内发起的异步链必须在 `OnDispose` 中取消**：持有令牌并在销毁时 `Cancel()`（见第 7 节）。

## 6. 异常隔离

框架保证**单个模块故障不拖垮整体**：

### 6.1 帧回调逐模块隔离

`Update` / `LateUpdate` / `FixedUpdate` / `PerSecondUpdate` 都是逐模块 `try/catch`。某模块抛异常只记录日志，其余模块照常驱动。

### 6.2 异常日志限频

同一模块的帧驱动异常日志在 `1` 秒内最多打印一条（`ERROR_LOG_INTERVAL_SEC = 1f`，以模块类型为键，仅异常路径查询，热路径不分配）。避免每帧抛异常时刷屏。

### 6.3 注册失败隔离

见 4.1：`OnInit` 失败不向调用方泄漏异常，模块被标记为不存活（首次分支还会回滚出列）。

### 6.4 CancelAllAsync 逐模块隔离

见 7.3：某模块 `CancelAsync` 失败只记日志，不阻断其余模块的取消与等待。

## 7. 取消与异步

Core 提供两套职责独立的取消工具。`ICancelAsync` 接口与其默认实现 `CancellationBarrier` 同处 `Async/CancellationBarrier.cs`。

### 7.1 ICancelAsync（可等待排水的取消）

```csharp
public interface ICancelAsync
{
    /// 对象销毁（OnDispose/Dispose）时触发，在途操作观察它并中止。
    CancellationToken Token { get; }

    /// 触发取消并等待所有在途操作收尾完成后才返回。可重入、幂等。
    UniTask CancelAsync();
}
```

**`CancellationBarrier : ICancelAsync`**——模块/装载器助手：

- 内部持有 `CancellationTokenSource` + 在途计数 + 「全部完成」信号。
- `Register()` 返回 `struct InFlightTicket`：在途操作入口调用，`using` 包住即「开始 +1、结束 -1」，零装箱零分配（勿经 `IDisposable` 接口使用，否则装箱）。
- `Cancel()` 同步触发取消（供 `OnDispose` 等同步钩子）；`CancelAsync()` 触发取消并等待在途计数归零。
- 生命周期重建用「新建实例」表达（旧实例的 Token 已取消 = 旧生命周期）。

### 7.2 CancellationTokenIssuer（纯令牌提供者）

- **不实现 `ICancelAsync`**，没有在途登记与排水能力。
- `Token` 当前生命周期令牌；`Recreate()` 取消并释放旧源、创建新源；`Cancel()` 只触发取消；`Dispose()` 永久释放。
- 释放后 `Token` 返回一个「已取消」的令牌，而非 `default(CancellationToken)`（default 永不取消，会让在途操作静默跑完）。
- 适用场景：窗口反复开关这类「取消就走、不需要等谁收尾」的对象。

**如何选择**：需要被 `await` 等待清理完毕的对象（模块、装载器）用 `ICancelAsync` / `CancellationBarrier`；只需中止自身在途请求、无需排水的对象（如 UI 窗口）用 `CancellationTokenIssuer`。

### 7.3 CancelAllAsync

```csharp
public static async UniTask CancelAllAsync()
```

- 先对 `ModuleList` **做快照**再遍历（`CancelAsync` 是用户代码，可能重入注册/注销）。
- 对每个实现了 `ICancelAsync` 的模块 `await CancelAsync()`。
- **逐模块 try/catch**：单个模块失败只记 `LogError`，继续处理其余模块。

### 7.4 GameDriven 重启流程

`RestartGame()` 是「排水式重启」的典型使用者：

```
RestartGame()
  → m_isDisposed / m_isRestarting 守卫
  → RestartGameAsync().Forget()
        DisposeModulesOnce()           // 同步释放所有模块（幂等）
        await ModuleManager.CancelAllAsync()   // 等旧生命周期在途任务全部收尾
        token.ThrowIfCancellationRequested()   // 期间 GameDriven 可能已销毁
        ReferencePool.ClearAll()       // 释放引用池闲置对象
        await LaunchProcess.RunAsync(token)    // 重跑完整启动流程
```

- **生命周期所有者**：`GameDriven` 持有 `m_restartIssuer`（`CancellationTokenIssuer`），`OnDispose` 时 `Cancel()` + `Dispose()`，使停在排水等待中的重启链中止（`OperationCanceledException` 属预期路径，不算错误）。
- `m_isRestarting` 为重入守卫（重启可跨帧，期间重复请求直接忽略）。
- `m_isDisposed` 为幂等哨兵（`QuitGame` 与 `OnDispose` 都可能触发模块释放，保证只释放一次）；仅在重启完整成功后复位。

### 7.5 取消契约硬性要求

- 模块内发起的异步链必须有一个生命周期所有者，通常是模块自身持 `CancellationTokenIssuer`，在 `OnDispose` 中 `Cancel()`。
- 网络/资源类异步 API 的 `CancellationToken` **必传且无默认值**；helper 透传调用方 Token，不自持、不自建 CTS。
- 详见 `.claude/rules/framework/uni-task-async.md`。

## 8. 使用示例

### 8.1 定义一个模块

```csharp
using Hotfix.Framework.Core;

public sealed class MyModule : ModuleBase
{
    protected internal override void OnInit()
    {
        // 必须可重复调用：先清理本模块静态状态与订阅，再重建
    }

    protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
    {
        // 每帧逻辑
    }

    protected internal override void OnDispose()
    {
        // 释放资源，并把静态状态置为可重建态
    }
}
```

### 8.2 注册（在 HotfixLauncher 的注册方法中）

```csharp
ModuleManager.RegisterModule<MyModule>();
```

### 8.3 访问（唯一入口）

```csharp
var myModule = ModuleManager.GetModule<MyModule>();
if (myModule != null && myModule.IsAlive)
{
    // 使用
}
```

### 8.4 模块持有取消工具

```csharp
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;

public sealed class MyModule : ModuleBase
{
    private readonly CancellationTokenIssuer m_issuer = new();

    protected internal override void OnInit()
    {
        m_issuer.Recreate();       // 每次进入生命周期领新令牌
    }

    protected internal override void OnDispose()
    {
        m_issuer.Cancel();
        m_issuer.Dispose();
    }

    private async UniTask LoadAsync()
    {
        await DoSomethingAsync(m_issuer.Token);
    }
}
```

需要「等待在途操作全部收尾」时改用 `CancellationBarrier`：在异步操作入口 `using (m_barrier.Register())`，销毁时 `await m_barrier.CancelAsync()`。

## 9. 其他基础设施

以下为 Core 内与模块系统并列的基础能力（目录结构见第 10 节）：

### 9.1 数据结构（DataStruct/）

| 类 | 说明 |
|---|---|
| `FuBidirectionalDictionary<TKey, TValue>` | 支持键值互查。`TryAdd` 遇到重复键或重复值返回 `false`。空键或新键对应空值时抛出 `ArgumentNullException`，映射和计数不变。已有键传入空值仍返回 `false` |
| `FuLinkedList<T>` / `FuLinkedListRange<T>` | `FuLinkedList<T>` 为带节点缓存的优化链表；`FuLinkedListRange<T>` 为 readonly struct 链表区间视图（`IEnumerable<T>`） |
| `FuLRUCache<TKey, TValue>` | 满容量时淘汰最久未访问的项。新增淘汰、覆盖、删除和清空均先更新缓存，再同步通知旧项。清空只通知本次快照内的项。单项回调异常交给 `FuLogger.LogError`，不向外传播、不自动重试，也不中断后续通知 |
| `FuMultiDictionary<TKey, TValue>` | 多值字典，一键对应多个值 |
| `TypeNamePair` | 类型 + 名称的组合值结构体 |

### 9.2 扩展方法（Extension/）

- `Extension/Common/`：`CollectionEx`、`FuGuardEx`、`ObjectEx`、`StringEx`、`BinaryEx`、`BufferEx`（按 `Convert` / `Read` / `Write` 拆分部）。
- `Extension/UnityEngine/`：`GameObjectEx`、`TransformEx`、`CameraEx`、`Vector2Ex`、`Vector3Ex`。

扩展方法命名一律 `XxxEx`，必须无状态。

### 9.3 工具集（Utility/，partial class）

| 分类 | 文件/能力 |
|---|---|
| 加密 | `Utility.Encryption.Aes / Rsa / Dsa / Xor` |
| 哈希 | `Utility.Hash.Md5 / Sha1 / Sha256 / XxHash / Hash3` |
| 压缩 | `Utility.Zip` |
| 校验 | `Utility.Verifier` / `Utility.Verifier.Crc32` |
| 随机 | `Utility.Random` |
| 数学 | `Utility.Math` |
| 网络 | `Utility.Net` |
| 时间 | `Utility.Time` / `Utility.Time.AntiCheating` |
| FGUI | `Utility.Fui` |
| 其他 | `Utility.IdGenerator`、`Utility.BitConverter`、`Utility.Object` |

在已加载对应包的界面中，可以直接给 `GLoader` 设置图标。以下示例使用 `Hotfix.Framework.Core` 命名空间。

```csharp
loader.url = Utility.Fui.GetIconUrl("item_10008");
loader.url = Utility.Fui.GetIconUrl("Main|avatar");
```

只填资源名时默认使用 `Icon` 包。`item_10008` 和 `Icon|item_10008` 都会得到 `ui://Icon/item_10008`。需要同时取得包名和地址时，调用 `Utility.Fui.ParseIcon(value)`，读取结果的 `Package` 和 `Url`。两个方法只解析地址，空值或分隔格式错误时返回的地址为 `null`。

### 9.4 其他

| 类 | 说明 |
|---|---|
| `Singleton<T>` | 纯 C# 单例基类（`Instance => s_instance ??= new T()`） |
| `MonoSingleton<T>` | MonoBehaviour 单例基类，首次访问 `Instance` 自动创建并 `DontDestroyOnLoad` |
| `BindableProperty<T>` | 可绑定属性，值变化自动回调 |
| `FuSerializer<T>` | 序列化器基类（泛型），支持版本化序列化/反序列化回调 |
| `ReferencePool` | 引用池（`Acquire<T>()` / `Recycle()` / `ClearAll()`） |
| `TaskPool<T>` | 任务池，基于 `Update` 轮询调度任务代理（下载、资源加载、Web 请求等） |

## 10. 目录结构

```text
Core/
├── ModuleBase.cs                 # 模块抽象基类
├── ModuleManager.cs              # 模块管理器（注册/获取/驱动/释放/取消）
├── GameDriven.cs                 # 帧驱动 + 游戏控制中枢（MonoSingleton）
├── Async/
│   ├── CancellationBarrier.cs    # ICancelAsync 接口 + 取消栅栏（在途计数 + 排水等待）
│   └── CancellationTokenIssuer.cs# 令牌签发器（重建/取消/令牌）
├── DataStruct/                   # 双向字典、优化链表、LRU、多值字典、TypeNamePair
├── Extension/
│   ├── Common/                   # C# 通用扩展
│   └── UnityEngine/              # Unity 引擎扩展
├── Property/
│   └── BindableProperty.cs
├── ReferencePool/                # 引用池（IReference / ReferencePool.API 等）
├── Serializer/
│   └── FuSerializer.cs
├── Singleton/
│   ├── MonoSingleton.cs
│   └── Singleton.cs
├── TaskPool/                     # 任务池与任务代理接口
├── Utility/                      # 工具集（partial class）
└── README.md                     # 本文档
```

## 11. 依赖

- **Unity**：2022.3.33f1c1（项目实际版本）
- **UniTask**：异步与取消
- **SharpZipLib**（外部）：压缩功能
