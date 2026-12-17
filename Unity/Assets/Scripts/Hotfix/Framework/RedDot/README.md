# FuFramework RedDot Module

## 1. 简介

FuFramework RedDot 模块是游戏框架的红点提示系统，用于管理 UI 中的红点（未读标记）层级结构和计数。该模块采用 **Pull 模式（Calculator）** 驱动，业务模块注册计算函数，框架通过 EventModule 事件触发 + OnUpdate 批处理自动重算，最后通过 EventModule 批量广播变更通知 UI 刷新。

## 2. 核心特性

- **Pull 模式**：业务模块通过 `Register` 注册 `Func<int>` 计算函数，框架自动管理重算时机
- **OnUpdate 批处理**：多个脏节点在同一帧内统一重算、聚合、广播，避免重复计算
- **EventModule 广播**：通过 `RedDotChangedEventArgs` 批量通知变更节点，UI 端按 Key 过滤刷新
- **树形层级**：红点节点按树形结构组织，支持 Any/Sum 两种聚合逻辑
- **静态+动态**：静态节点由 Luban 配置表 `TbRedDot` 定义（`ERedDotKey` 枚举），动态节点运行时通过 string Key 创建
- **已读持久化**：`MarkRead` 通过注入的 `IRedDotPersistence`（Game 层实现 `RedDotPersistence`，存档键 `SaveKeys.RedDot`）持久保存已读状态（仅静态键），重启后自动恢复。动态键不持久化：其生命周期随数据列表增删，下次登录由服务端重新拉取，本地缓存无意义
- **动态红点**：`SyncDynamicNode` 批量管理动态子节点（如每封邮件的独立红点）
- **两种清理策略**：`Manual`（手动清除）和 `ViewAutoClean`（界面关闭自动清除）
- **三种显示模式**：`DotOnly`（仅显示红点）、`DotNumber`（红点+数字）、`Auto`（自动）

## 3. 核心概念

### 3.1 数据流

```
[业务模块] Register(key, () => GetCount(), typeof(BagChangedEventArgs))
    ↓
[EventModule] 事件触发 → OnTriggerEvent → node.IsDirty = true
    ↓
[RedDotModule.OnUpdate] Calculator() → SetCount → UpdateTotalCount → 向上传播
    ↓ 收集变更 Key
[EventModule.Broadcast] RedDotChangedEventArgs(ChangedKeys)
    ↓
[CompRedDot] 按 key 过滤 → GetState(key) → RefreshUI(Count, DisplayMode)
```

### 3.2 计数规则

- **RawCount**：节点自身的原始计数（由 Calculator 计算）
- **TotalCount**：RawCount + 所有子节点的 TotalCount 之和
- 叶子节点重算后会自动向上冒泡更新路径上所有父节点
- 聚合逻辑受 `LogicType` 和 `IsActive` 控制

### 3.3 聚合逻辑（ERedDotLogicType）

命名空间：`Hotfix.Framework.Config`

| 逻辑 | 值 | 说明 |
|------|-----|------|
| `Sum` | 0 | 求和：父节点 TotalCount = RawCount + Σ(子节点 TotalCount) |
| `Any` | 1 | 任一：父节点 TotalCount = RawCount + (任一子节点 TotalCount > 0 ? 1 : 0) |

### 3.4 清理策略（ERedDotCleanStrategy）

命名空间：`Hotfix.Framework.Config`

| 策略 | 值 | 说明 |
|------|-----|------|
| `Manual` | 0 | 手动清除，需要业务代码显式调用 |
| `ViewAutoClean` | 1 | 界面关闭时框架自动清除（通过 `TryAutoClean` 触发） |

### 3.5 显示模式（ERedDotDisplayMode）

命名空间：`Hotfix.Framework.Config`

| 模式 | 值 | 说明 |
|------|-----|------|
| `DotOnly` | 0 | 只显示红点，不显示数字 |
| `DotNumber` | 1 | 红点+数字 |
| `Auto` | 2 | =1 显示红点，>1 显示数字 |

## 4. 核心类说明

### 4.1 RedDotModule

红点管理模块，继承自 `ModuleBase`。Game 层 `RedDotConfigProvider`（`Game/Config/`）把 `TbRedDot` 映射为 `IRedDotConfig[]`，`HotfixLauncher` 在模块注册后经 `RedDotModule.SetConfigProvider()` 注入并构建静态节点树。

```csharp
// 获取模块实例
using Hotfix.Framework.Core;
using Hotfix.Framework.RedDot;
var redDotModule = ModuleManager.GetModule<RedDotModule>();
```

**核心方法：**

```csharp
// === Calculator 注册 ===
void Register(RedDotKey key, Func<int> calculator, params Type[] triggerEvents)
void Unregister(RedDotKey key)

// === 状态查询 ===
RedDotState GetState(RedDotKey key)
bool HasNode(RedDotKey key)

// === 动态红点批量同步 ===
void SyncDynamicNode(RedDotKey parentKey, IReadOnlyList<long> ids, Func<long, int> calculator)

// === 已读持久化 ===
void SetPersistence(IRedDotPersistence persistence)
void MarkRead(RedDotKey key)
bool IsRead(RedDotKey key)
void ApplyReadState(IReadOnlyList<int> readKeys)   // 覆盖式设置静态节点已读状态（调试面板写回用）

// === 清理策略 ===
void TryAutoClean(RedDotKey key)
```

`ApplyReadState` 用给定已读枚举集合覆盖静态节点已读状态：旧已读节点恢复未读并重新入脏重算，非叶子节点跳过（与 `MarkRead` 一致），无效枚举值记日志跳过；持久化由调用方负责（本方法不写盘）。

### 4.2 RedDotNode

红点节点类，实现 `IReference` 接口（使用对象池管理）。通过 `Key` 属性和 `IsStatic` 属性区分节点来源。

命名空间：`Hotfix.Framework.RedDot`

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| `Key` | `RedDotKey` | 统一节点标识符（支持 `ERedDotKey` 或 `string` 隐式转换） |
| `RawCount` | `int` | 节点的原始计数 |
| `TotalCount` | `int` | 节点的总计数（自身 + 所有子节点） |
| `Parent` | `RedDotNode` | 父节点 |
| `DisplayMode` | `ERedDotDisplayMode` | 显示模式（来自配置表） |
| `CleanStrategy` | `ERedDotCleanStrategy` | 清理策略（来自配置表） |
| `LogicType` | `ERedDotLogicType` | 聚合逻辑（Sum / Any） |
| `IsActive` | `bool` | 是否激活（false 时 TotalCount 永远为 0） |
| `IsRead` | `bool` | 是否已读 |
| `IsDirty` | `bool` | 脏标记（本帧待重算） |
| `Calculator` | `Func<int>` | 叶子计算函数 |
| `TriggerEvents` | `Type[]` | 触发重算的事件参数类型列表（身份 = 类型 FullName，与 EventModule 类型键同源） |

### 4.3 RedDotState

命名空间：`Hotfix.Framework.RedDot`

```csharp
public struct RedDotState
{
    public int m_Count;                    // 红点数量
    public bool m_IsActive;                // 节点是否激活
    public ERedDotDisplayMode m_DisplayMode; // 显示模式
    public static readonly RedDotState sr_Empty; // 默认空状态
}
```

### 4.4 RedDotChangedEventArgs

命名空间：`Hotfix.Framework.RedDot`

```csharp
public sealed class RedDotChangedEventArgs : GameEventArgs
{
    // 事件 ID 由基类 BaseEventArgs.Id 统一派生（GetType().FullName），无 per-class EventId
    public readonly List<RedDotKey> m_ChangedKeys;   // 本帧变化的节点 Key 列表
    public static RedDotChangedEventArgs Create();
}
```

### 4.5 CompRedDot（UI 组件）

FGUI 自定义组件，放置到界面后自动解析 `customData` 中的 `red_dot:<key>` 并以类型键订阅 EventModule 变更通知（`Subscribe<RedDotChangedEventArgs>`）。

**customData 格式**：`red_dot:Bag_Item`（支持与其他插件竖线分隔，如 `i18n&key|red_dot:Bag_Item`）

**说明：** CompRedDot 通过 FGUI 编辑器放置后自动工作，无公开方法。动态红点（string Key）同样支持，只需在 customData 中配置非枚举名即可。


## 5. 使用示例

### 5.1 注册 Calculator

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.RedDot;
using Hotfix.Framework.Event;
using Hotfix.Framework.Config;
using Hotfix.Game.Events;

// 为背包红点注册计算函数，当背包数据变更事件触发时自动重算（触发事件传事件参数类型）
ModuleManager.GetModule<RedDotModule>().Register(ERedDotKey.Bag, () =>
{
    return GetBagRedDotCount();
}, typeof(BagChangedEventArgs));

// 注销 Calculator（恢复为不活跃状态）
ModuleManager.GetModule<RedDotModule>().Unregister(ERedDotKey.Bag);
```

### 5.2 业务层触发重算

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Game.Events;

// 背包数据变更时广播事件，触发所有监听该事件的 Calculator 重算
ModuleManager.GetModule<EventModule>().Broadcast(BagChangedEventArgs.Create());
```

### 5.3 监听红点变化（UI 端）

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.RedDot;
using Hotfix.Framework.Event;

// 方式一：使用 CompRedDot 组件（推荐）
// 在 FGUI 编辑器中放置 CompRedDot，设置 customData = "red_dot:Bag"
// 组件自动解析并订阅，无需任何代码

// 方式二：手动订阅 EventModule（类型键；订阅放 OnInit，窗口类由挂起机制托管，无需配对退订）
private void InitEvent()
{
    ModuleManager.GetModule<EventModule>().Subscribe<RedDotChangedEventArgs>(OnRedDotChanged);
}

private void OnRedDotChanged(GameEventArgs e)
{
    if (e is not RedDotChangedEventArgs args) return;

    foreach (var key in args.m_ChangedKeys)
    {
        if (key == ERedDotKey.Bag)
        {
            var state = ModuleManager.GetModule<RedDotModule>().GetState(key);
            // 根据 state.m_Count / state.m_DisplayMode 更新 UI
        }
    }
}
```

### 5.4 动态红点

```csharp
// 批量同步（列表变化时调用，框架自动增删动态节点）
ModuleManager.GetModule<RedDotModule>().SyncDynamicNode(ERedDotKey.Bag, bagIds, id => GetBagCount(id));

// 查询动态节点状态
var state = ModuleManager.GetModule<RedDotModule>().GetState("__dynamic__Bag_1001");
```

### 5.5 已读持久化

```csharp
// 标记背包红点为已读（计数归零 + 持久化，重启后保持）
// 注意：仅叶子节点可 MarkRead；非叶子节点会告警并忽略（其 TotalCount 由子节点聚合，单清自身 RawCount 不会归零）
ModuleManager.GetModule<RedDotModule>().MarkRead(ERedDotKey.Bag);

// 检查是否已读
if (ModuleManager.GetModule<RedDotModule>().IsRead(ERedDotKey.Bag))
{
    // ...
}
```

> **动态键不持久化**：`MarkRead` 仅对静态枚举键进行持久化。动态键（如 `__dynamic__Bag_1001`）的已读状态不会写入 `IRedDotPersistence`，原因：
> - 动态节点由 `SyncDynamicNode` 批量管理，生命周期随数据列表增删
> - 下次登录数据从服务器重新拉取，本地缓存的已读状态无意义
> - 每条数据的已读/未读状态应由服务端维护，客户端无需冗余存储

### 5.6 自动清除策略

```csharp
// 配置表中将某节点 CleanStrategy 设为 ViewAutoClean
// 在界面关闭时调用：
ModuleManager.GetModule<RedDotModule>().TryAutoClean(ERedDotKey.Bag);
// 只有 CleanStrategy == ERedDotCleanStrategy.ViewAutoClean 的节点才会被递归清除
```

## 6. 目录结构

```text
RedDot/
├── RedDotKey.cs                   # 统一标识符结构体
├── RedDotModule.cs                # 核心模块（生命周期、内部实现）
├── RedDotModule.API.cs            # 公开 API（注册、查询、动态红点、已读持久化、清理策略）
├── IRedDotPersistence.cs          # 已读持久化接口（Game 层实现并注入）
├── RedDotNode.cs                  # 红点节点
├── RedDotState.cs                 # 状态查询结构体
├── RedDotChangedEventArgs.cs      # EventModule 广播事件参数
└── README.md                      # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 `ModuleBase` 基类、`ModuleManager`（含 `ReferencePool`/`IReference`）
- **Hotfix.Framework.Config**：共享配置枚举（`ERedDotKey`、`ERedDotLogicType`、`ERedDotCleanStrategy`、`ERedDotDisplayMode`，由 Luban `fw` 分组生成到 `Framework/Config/AutoGen/`）
- **Hotfix.Framework.Event**：事件系统（`EventModule`、`GameEventArgs`）
- **IRedDotConfigProvider**（本模块接口）：节点配置来源；Game 层 `RedDotConfigProvider`（`Game/Config/`）映射 `TbRedDot` 并在模块注册后注入
- **IRedDotPersistence**（本模块接口）：已读存档抽象；Game 层实现 `RedDotPersistence` 并经组合根注入，模块不直接依赖 `SaveModule`
- **Hotfix.Game.Config**：仅 Game 层业务使用（表行 `TbRedDot`/`RedDot` 仍在 Game 程序集）
- **AOT.Framework.Core.Log**：日志（`FuLogger`）

## 8. 最佳实践

1. **Calculator 优先**：叶子节点使用 `Register` 注册计算函数，框架自动管理重算时机
2. **事件驱动**：业务数据变更时广播对应 EventModule 事件，触发 Calculator 自动重算；触发事件在 `Register` 处传**事件参数类型**（`typeof(XxxEventArgs)`），类型即 ID（与 EventModule 类型键同源，拼写错编译期可见）
3. **CompRedDot 零侵入**：UI 层优先使用 CompRedDot 组件，在 FGUI 编辑器中配置 `customData` 即可，无需写代码
4. **已读持久化**：对需要跨会话保持已读状态的红点，使用 `MarkRead`
5. **动态红点统一管理**：统一使用 `SyncDynamicNode` 批量同步，框架自动增量更新
6. **聚合逻辑按需选择**：根节点用 Sum 汇总所有子红点，菜单入口用 Any 检测是否有新内容

## 9. 注意事项

1. 静态节点树在 `SetConfigProvider()` 注入配置后自动构建（`HotfixLauncher` 调），无需手动调用初始化方法
2. 动态节点 Key 必须唯一，重复创建同名动态节点会返回已存在的节点
3. Calculator 不应执行昂贵操作，因为可能在同一个 OnUpdate 中多次调用
4. 同一节点不应同时注册 Calculator 和手动调 SetCount（SetCount 为 internal，仅框架内部使用）
5. 只有叶子节点可以注册 Calculator，有子节点的父节点由子节点聚合计算 TotalCount
6. `IsActive = false` 的节点 TotalCount 永远为 0，且不参与父节点聚合
7. 已读状态仅抑制初始加载时的红点，运行时新的 Calculator 计算结果会覆盖已读状态

## 10. 调试面板

Play 模式下通过菜单 `FuFramework > 调试 > 红点调试面板` 打开。

**功能：**
- **树形视图**：按父子层级展示所有红点节点
- **搜索过滤**：按 Key 名实时搜索，父节点若子节点匹配会保留显示
- **自动刷新**：每 0.5 秒重绘一次，实时反映 Calculator 计算结果
- **节点信息**：显示 Key、静态/动态标记、最终计数、原始计数、聚合逻辑、显示模式、清理策略、已读/脏/Calculator 标记
- **操作按钮**：静态节点可点击"已读"调用 `MarkRead`，"刷新"调用 `GetState` 触发一次取值
- **全部展开 / 全部折叠**：一键展开或折叠所有父节点

> 调试面板通过反射访问 `HotFix.Framework` 程序集中的 `RedDotModule` 和 `RedDotNode`，无需 Editor 程序集直接引用热更程序集。
