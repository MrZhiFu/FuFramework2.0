# FuFramework ActionScheduler Module

## 1. 模块职责

全局动作互斥槽位：同一时刻只允许一个全局表现动作占用屏幕（等待型 UI、活动弹窗、功能解锁、紧急剧情、新手引导等）。请求方按优先级排队，当前持有者释放槽位时自动把槽位授予等待队列中的最高优先级，并通过事件通知。

模块只做优先级仲裁，不负责执行动作、不管理界面、不驱动帧更新。

## 2. 核心概念

### 2.1 EActionPriority

`EActionPriority`（数值越大优先级越高）：

| 值 | 含义 |
|---|---|
| `WaitUI = 0` | 等待型 UI |
| `ActivityPopup = 100` | 活动弹窗 |
| `FeatureUnlock = 200` | 功能解锁 |
| `EmergencyStory = 300` | 紧急剧情 |
| `Guide = 400` | 新手引导 |

### 2.2 ActionSchedulerModule

`ActionSchedulerModule` 继承 `ModuleBase`，在 `HotfixLauncher.RegisterBaseModules()` 中于 `EventModule` 之后注册（依赖 EventModule 广播授权事件）。`OnInit` 与 `OnDispose` 清空持有者与等待队列，可重复初始化。

公开 API：

```csharp
bool TryAcquire(EActionPriority priority);
void Release(EActionPriority priority);
void Withdraw(EActionPriority priority);
bool IsHeldBy(EActionPriority priority);
```

语义：

| 方法 | 语义 |
|---|---|
| `TryAcquire(priority)` | 槽位空闲时占用并返回 `true`；槽位已由同一优先级持有时返回 `true`（可重入）；被其他优先级占用时把该优先级加入等待队列（去重、按优先级降序排序）并返回 `false`。 |
| `Release(priority)` | 仅当前持有者调用生效（非持有者调用为空操作）。清空持有者后，若等待队列非空则取出最高优先级直接设为新持有者，并广播 `ActionSlotGrantedEventArgs`；队列为空则槽位空闲。 |
| `Withdraw(priority)` | 把该优先级从等待队列中移除（放弃等待）。不影响当前持有者。 |
| `IsHeldBy(priority)` | 当前槽位是否由该优先级持有。 |

注意：`Release` 把槽位直接授予下一个优先级并广播，不会等对方再次申请；被授予方收到 `ActionSlotGrantedEventArgs` 后应确认/使用槽位，不再需要时仍须调用 `Release`，否则槽位会被它一直占着。等待方放弃等待时必须调用 `Withdraw`。

### 2.3 ActionSlotGrantedEventArgs

`ActionSlotGrantedEventArgs`（`Event/ActionSlotGrantedEventArgs.cs`，sealed `GameEventArgs`）：

| 成员 | 说明 |
|---|---|
| `Priority` | 获得槽位的动作优先级 |
| `Create(EActionPriority priority)` | 从引用池创建 |
| `Clear()` | 复位字段 |

授权事件经 `EventModule.Broadcast` 广播（按帧排队），监听方在下一帧收到。

## 3. 接入范例（GuideModule）

`GuideModule` 是当前唯一接入方，模式如下：

```csharp
// 申请槽位：启动引导前申请，失败则重新入队并等待 ActionSlotGrantedEventArgs
var scheduler = ModuleManager.GetModule<ActionSchedulerModule>();
if (scheduler != null && !scheduler.TryAcquire(EActionPriority.Guide))
{
    Enqueue(data);
    return false;
}

// 订阅授权事件：收到后重试调度（TryDequeueNext）
m_eventModule.Subscribe<ActionSlotGrantedEventArgs>(OnActionSlotGranted);

// 完成 / 中止时释放槽位
ModuleManager.GetModule<ActionSchedulerModule>()?.Release(EActionPriority.Guide);

// 登出 / 销毁时先放弃等待，若已持有再释放
var scheduler = ModuleManager.GetModule<ActionSchedulerModule>();
if (scheduler != null)
{
    scheduler.Withdraw(EActionPriority.Guide);
    if (scheduler.IsHeldBy(EActionPriority.Guide)) scheduler.Release(EActionPriority.Guide);
}
```

## 4. 注意事项

- 槽位只有一份：持有方未释放前，更高优先级的请求也只能进入等待队列；需要“强打断”由业务方自行判断（例如 `GuideModule` 在队列层面处理 Forced 打断 Weak，而不是由 ActionScheduler 抢占）。
- 等待队列按优先级降序维护，同优先级去重、多个优先级按数值比较；`Withdraw` 后剩余顺序仍保持，无需重排。
- `Release` 广播授权事件依赖 `EventModule`，模块注册顺序中 `ActionSchedulerModule` 必须在 `EventModule` 之后。
- 模块不含异步链与帧更新，销毁时仅清空内部状态。
