# FuFramework Guide Module

## 1. 简介与模块职责

新手引导系统：由配置表定义引导组、步骤与对话，按触发条件自动入队，按优先级调度执行；每个步骤对应一棵 AkiBT 行为树，由 `GuideRunner` 以 Manual 模式手动 Tick 驱动。引导运行期间通过 `ActionSchedulerModule` 申请全局动作槽位，与功能解锁、活动弹窗等全局表现互斥；进度通过 `IGuidePersistence`（Game 层实现）持久化。

目录构成：

```
Framework/Guide/
├── GuideModule.cs                     # 模块入口：OnInit/OnUpdate/OnDispose
├── GuideModule.Const.cs               # 常量（Tick 间隔、空闲轮询间隔、主界面窗口名、引导相关窗口名）
├── GuideModule.Types.cs               # 内部运行时数据（GuideRuntimeData、GuideTriggerEntry）
├── GuideModule.Interface.cs           # 对外 API（IsGuiding/NotifyLoginComplete/ManualTriggerGuide 等）
├── GuideModule.Events.cs              # 事件订阅（场景/界面/槽位授权/目标丢失）
├── GuideModule.TriggerIndex.cs        # 触发索引、首步骤推导
├── GuideModule.TriggerFlush.cs        # 双缓冲置脏与判定、全局跳过开关
├── GuideModule.TriggerCounter.cs      # 计数型触发器存储（预留）
├── GuideModule.InitialCheck.cs        # 登录后全表扫描与触发条件判定
├── GuideModule.Idle.cs                # PlayerIdle 空闲计时与门控
├── GuideModule.Queue.cs               # 优先级队列
├── GuideModule.Scheduling.cs          # 出队调度、行为树执行、完成/中止
├── GuideModule.Save.cs                # 持久化注入、进度应用、起始步骤计算
├── GuideRunner.cs                     # 行为树运行时宿主
├── IGuidePersistence.cs               # 持久化接口
├── IGuideConfigProvider.cs            # 配置提供者接口（Game 层 GuideConfigProvider 实现并注入）
├── IGuideGroupConfig.cs / IGuideStepConfig.cs / IGuideTriggerConfig.cs  # 框架侧配置契约
├── Event/                             # 6 个事件参数类
└── README.md
```

## 2. 配置模型

三张表均位于 `Config/Excels/Tables/`，生成代码在 `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/`。Framework 侧不直接读生成表：Game 层 `GuideConfigProvider`（`Hotfix/Game/Config/GuideConfigProvider.cs`）把 `TbGuideGroup`/`TbGuideStep` 映射为 `IGuideGroupConfig`/`IGuideStepConfig`（触发条件 `IGuideTriggerConfig`），`HotfixLauncher` 在模块注册后经 `GuideModule.SetConfigProvider()` 注入（`OnInit` 不读表）；枚举 `EGuideType`/`EGuideSaveType`/`EGuideTriggerType` 属 `fw` 分组，生成在 `Hotfix.Framework.Config`（`Framework/Config/AutoGen/`）。

### 2.1 引导组表 G-GuideGroup-c-引导组表.xlsx（TbGuideGroup / GuideGroup）

| 字段 | 类型 | 说明 |
|---|---|---|
| `Id` | int | 引导组 ID |
| `Name` | string | 名称 |
| `GuideType` | `EGuideType` | `Forced = 0`（强制引导，有遮挡，可打断弱引导）；`Weak = 1`（弱引导，无遮罩、手指透传） |
| `Priority` | int | 优先级，越大越先 |
| `Trigger` | `GuideTrigger[]` | 与触发条件（AND，全部满足才匹配；空数组 = 无条件组） |
| `TriggerOr` | `GuideTrigger[]` | 或触发条件（AND，全部满足才匹配）；与 `Trigger` 之间为 OR 关系 |
| `SaveType` | `EGuideSaveType` | `PerStep = 0`（每完成一步记录）；`WholeGroup = 1`（整组完成后记录）；`None = 2`（不记录进度） |
| `IsRepeatable` | bool | 是否可重复触发；可重复组不记完成进度、不写存档、不因完成移出触发索引 |

无任何触发条件的组为“无条件组”，只能通过 `ManualTriggerGuide(guideId)` 手动触发，不参与初始扫描与事件触发。

### 2.2 引导步骤表 G-GuideStep-c-引导步骤表.xlsx（TbGuideStep / GuideStep）

| 字段 | 类型 | 说明 |
|---|---|---|
| `Id` | int | 步骤 ID |
| `GuideId` | int | 所属引导组 ID |
| `Name` | string | 步骤名 |
| `BehaviorTree` | string | 行为树资产路径，如 `Assets/Bundles/BT/Guide_101.asset` |
| `NextId` | int? | 下一步骤 ID，空 = 该步骤完成后引导组结束 |

引导组首步骤由模块推导：组内未被任何步骤 `NextId` 引用的步骤取第一个作为起始步骤。

### 2.3 对话表 G-Dialogue-c-对话表.xlsx（TbDialogue / Dialogue）

| 字段 | 类型 | 说明 |
|---|---|---|
| `Id` | int | 对话句 ID |
| `Text` | string | 文本 |
| `NextId` | int? | 下一句 ID，空 = 对话结束 |
| `Position` | `EDialoguePosition` | `Left = 0` / `Right = 1`，立绘显示位置 |
| `Portrait` | string | 立绘资源标识（可空） |

### 2.4 触发条件 GuideTrigger

| 字段 | 类型 | 说明 |
|---|---|---|
| `Type` | `EGuideTriggerType` | 触发类型 |
| `TargetId` | string | 触发目标（场景名 / 界面 WinName / 引导组 Id / 空） |
| `TargetCount` | int | 目标次数；`PlayerIdle` 类型表示秒数 |

触发类型语义（当前实现）：

| 类型 | 判定条件 |
|---|---|
| `EnterScene = 0` | `TargetId` 为场景名（取文件名去扩展名）；判定 `SceneModule.GetAllLoadedSceneAssetPaths()` 中存在同名已加载场景 |
| `UIOpen = 1` | `TargetId` 为窗口 `WinName`；判定该窗口位于其所属层级的栈顶（按 `UIModule.GetUIConfig(winName).Layer` 调 `UIModule.GetTop(layer)`；缺界面配置时退化为全局 `GetTop()` 并记警告） |
| `GuideCompleted = 2` | `TargetId` 解析为引导组 Id；判定 `IsGuideCompleted(guideId)` |
| `PlayerIdle = 3` | `TargetId` 为空；`TargetCount` 为秒数；门控满足（无当前引导且 MainUI 层栈顶为 `WinMain`）且无操作累计秒数达标 |

判定规则：`Trigger` 全满足 或 `TriggerOr` 全满足。当前四种触发类型均为状态型（模块内预留了瞬态类型扩展点 `GetSkipType`，现返回 null）。

## 3. 触发引擎

### 3.1 触发索引

`BuildTriggerIndex()` 遍历 `IGuideConfigProvider.Groups`，把每个组的 `Trigger` 与 `TriggerOr` 中每个条件按 `(Type, TargetId)` 分桶为 `Dictionary<EGuideTriggerType, Dictionary<string, List<GuideTriggerEntry>>>`；同桶同引导组去重。`BuildGroupFirstSteps()` 同时推导各组首步骤（`IGuideConfigProvider.Steps`）。

`ApplyProgress()` 重建索引后会把已完成且不可重复的引导组批量移出索引（`RemoveCompletedFromTriggerIndex`）。

### 3.2 双缓冲置脏与判定

- 事件源通过 `MarkTriggerDirty(type, subKey)` 写入当前累积集合 `m_dirtyAccum`：
  - `LoadSceneSuccessEventArgs` → `EnterScene`，键为 `SceneName` 文件名去扩展名；
  - `OpenUISuccessEventArgs` → `UIOpen`，键为 `Win.WinName`；
  - `PlayerIdle` 节流计时触发 → 空键；
  - 引导组完成 → `GuideCompleted`，键为引导组 Id 字符串。
- `OnUpdate` 中 `FlushPendingTriggers()` 处理上一帧交换出来的 `m_dirtyReady`，随后交换两个集合。事件产生的脏键在下一帧判定。
- 脏键命中后遍历该桶候选引导组：跳过当前正在运行、已在待执行队列的组，重新校验触发条件成立后入队。

### 3.3 初始扫描

`NotifyLoginComplete()` 仅在初登或重连打开主界面返回非空窗口且本轮事务仍有效时调用：若全局跳过引导则直接返回；否则 `CheckInitialTriggers()` 扫描 `IGuideConfigProvider.Groups`，跳过已完成不可重复、当前运行、已在队列、无条件组，触发条件成立则入队，最后 `TryDequeueNext()`。

### 3.4 PlayerIdle 门控

`TickPlayerIdle(unscaledDeltaTime)` 每帧执行：

- 检测到任意输入（`Input.anyKeyDown || Input.touchCount > 0`）或当前有引导运行时清零累计秒数；
- 否则累计秒数并每 `IDLE_POLL_INTERVAL = 0.5s` 节流一次：存在 `PlayerIdle` 索引桶且门控满足时，以空键置脏；
- 门控 `IsPlayerIdleGateSatisfied()`：当前无引导，且 `UIModule.GetTop(EUILayer.MainUI)` 的窗口名为 `WinMain`（`MAIN_WIN_NAME`）；全局 `GetTop()` 会被 Tips 层常驻窗口遮挡，不能用于此判定。

### 3.5 全局跳过开关

`IsAllGuideSkipped()` 读取 `GameSetting.Instance.OpenGuide`：为 false 时所有触发、入队、调度入口短路；`IsGuideCompleted` / `IsStepFinished` 恒返回 true；`ManualTriggerGuide` 返回 false。

## 4. 调度与生命周期

### 4.1 优先级队列

`m_pendingQueue` 按 `Priority` 降序、同级 `Id` 升序二分插入；按引导组 Id 去重；入队受全局跳过开关拦截。

### 4.2 每帧调度顺序

`OnUpdate` 依次执行：`FlushPendingTriggers()` → `TickPlayerIdle()` → `TickRunner()` → `TryDequeueNext()`。

`TryDequeueNext()` 循环查看队首：

- 无条件组跳过条件校验；其余组用 `IsTriggerMatch(..., treatTransient: true)` 重校验，不满足则直接出队丢弃；
- 当前无引导：出队并 `StartGuide()`；
- 当前为 `Weak` 且队首为 `Forced`：出队并中断当前弱引导（`InterruptCurrentGuide()`），再 `StartGuide()`；
- 其他情况停止本轮调度等待。

### 4.3 启动引导 StartGuide

1. 场景加载中（`SceneModule.GetAllLoadingSceneAssetPaths().Length > 0`）则重新入队并返回 false；
2. 向 `ActionSchedulerModule.TryAcquire(EActionPriority.Guide)` 申请槽位，失败则重新入队并返回 false；
3. 计算起始步骤 `GetStartStepId(group)`：`PerStep` 存档组从首步骤沿 `NextId` 跳过已完成步骤，带成环保护（遍历次数超过步骤表行数记警告并返回 0）；其他存档类型直接返回首步骤；
4. 起始步骤 <= 0 时记警告并按完成收尾 `OnGuideComplete`；
5. 设置当前引导、`m_stepIssuer.Recreate()`、清空步骤等待源、重置空闲计时，广播 `GuideGroupStartedEventArgs`，以 `ExecuteCurrentStepAsync(m_stepIssuer.Token).Forget()` 启动首步。

强制引导的遮挡由表现层窗口承担（`WinGuidance` 自带遮罩、`WinDialogue` 全屏推进按钮），模块本身不创建全局遮罩；无窗口等待步骤需要阻挡下层时由该节点自行开关 `WinWaitSecondsMask`。

### 4.4 步骤执行

`ExecuteCurrentStepAsync(token)`：

1. 取步骤配置，不存在则记错误并完成引导；
2. 广播 `GuideStepChangedEventArgs`；
3. `GuideRunner.InitAsync(step.BehaviorTree, token)` 加载并创建行为树；取消则释放退出；异常或初始化失败则 `AbortGuideCore(data, true)`；
4. 创建 `UniTaskCompletionSource<Status>`，由 `TickRunner` 每 `RUNNER_TICK_INTERVAL = 0.1s` 手动 Tick 一次；行为树返回非 `Running` 状态时设置结果；
5. 步骤结束后清理 Runner；若状态为 `Failure` 记警告但仍按完成推进 `NotifyStepComplete`。

### 4.5 步骤推进与完成

`NotifyStepComplete(data, step)`：

- `RecordStepFinished`：仅 `SaveType == PerStep` 且非可重复组记录步骤 Id（新记录才触发持久化脏标记）；
- 广播 `GuideStepCompletedEventArgs`；
- `NextId` 有值则切下一步继续执行，步骤不存在记错误并完成；否则 `OnGuideComplete`。

`OnGuideComplete(data)` 顺序：取消步骤令牌 → 结束等待源 → 清理 Runner → 关闭 `WinGuidance`/`WinDialogue`（`UIModule.CloseNow`） → 重置空闲计时 → 非可重复组加入 `m_completedGuideIds`（`SaveType != None` 且新加入时标脏）、移出触发索引 → 清该组触发条件计数器 → 置空当前引导 → 释放 `ActionScheduler` 槽位 → 置脏 `GuideCompleted`（键为引导组 Id 字符串）→ 广播 `GuideGroupCompletedEventArgs`。

### 4.6 中止

`AbortGuideCore(data, notifyEvent)`：取消步骤令牌 → 结束等待源 → 清理 Runner → 关闭 `WinGuidance`/`WinDialogue` → 重置空闲计时 → 置空当前引导 → 释放槽位；`notifyEvent` 为 true 时广播 `GuideGroupAbortedEventArgs`。中止不记完成、不写进度。

触发中止的入口：`GuidanceTargetLostEventArgs`（`WinGuidance` 查找目标超时）、`ForceStopCurrentGuide()`、强打断弱、`OnLogout()`/`OnDispose()`（不广播）。

`OnLogout()`：中止当前引导（不广播）、`ActionSchedulerModule.Withdraw(EActionPriority.Guide)` 并在持有时 `Release`、清空待执行队列/脏双缓冲/计数器、重置空闲计时。`GameSessionFlow.LogoutFlowAsync()` 与 `ReconnectManager` 重连成功路径在 `UIModule.CloseAll()` 前调用，避免 `CloseAll` 关窗触发节点回调把未完成步骤误记为完成。

`OnDispose()`：退订事件、中止当前引导、撤回并释放槽位、清空全部状态、Dispose Runner/步骤签发器/持久化。

## 5. AkiBT Runner 与节点

### 5.1 GuideRunner

`GuideRunner`（internal sealed，`IDisposable`）是单个步骤的行为树宿主：

- `InitAsync(assetPath, token)`：经 `AssetModule.LoadAssetAsync<BehaviorTreeAsset>(assetPath, token)` 加载资产，校验句柄 `Status == EOperationStatus.Succeeded` 与资源类型，调用 `asset.GetBehaviorTree()` 创建实例；创建 `[GuideRunner]` GameObject 并挂 `BehaviorTreeComponent`，设 `updateType = UpdateType.Manual`、`SetRuntimeBehaviorTree(tree)`；
- `Tick()`：`m_component.GetBehaviorTree().TickWithStatus()`；
- `Dispose()`：销毁 Runner GameObject、`AssetHandle.Release()`、`AssetModule.UnloadAsset(assetPath)`。

### 5.2 Game 层行为树节点

节点位于 `Hotfix/Game/Guide/Nodes/`（命名空间 `Hotfix.Game.Guide.Nodes`），继承 `Kurisu.AkiBT.Action`，带 `[AkiGroup("引导")]` / `[AkiLabel]` / `[AkiInfo]` 编辑器标注：

| 节点 | 字段 | 行为 |
|---|---|---|
| `OpenUIFingerGuidanceAction` | `targetWindow`、`componentPath`、`holeShape`、`holeCornerRadius` | 以 `ViewURLPath` 模式打开 `WinGuidance`，强制引导镂空并等目标点击，弱引导透传任意点击结束 |
| `OpenSceneFingerGuidanceAction` | `scenePosition`、`maskSize`、`holeShape`、`holeCornerRadius` | 以 `ScenePosition` 模式按场景世界坐标定位镂空与手指，点击结束 |
| `OpenFingerGuidanceAction` | `mode`（`Position`/`GObject`/`Jump`）、`position`、`targetWindow`、`componentPath`、`holeShape`、`holeCornerRadius` | 通用手指节点；`GObject` 模式通过 `GuiPathFinder` 解析目标对象，`Jump` 为纯手指任意点击结束 |
| `ShowDialogueAction` | `dialogueId` | 打开 `WinDialogue` 播放对话链；已有 `WinDialogue` 存在时调用 `Restart(data)` 接管 |
| `WaitSecondsAction` | `seconds` | 按 `Time.unscaledTime` 等待；强制引导且当前无 `WinGuidance` 时打开 `WinWaitSecondsMask` 阻挡下层点击，结束/中止/释放时关闭 |
| `WaitForClickAction` | `targetWindow`、`componentPath` | 轮询查找目标组件并订阅 `onClick`，点击后完成；中止/释放时解绑 |

三个手指引导节点在每轮开始时创建独立的 `FingerGuidanceRun`，由它持有 `CancellationTokenIssuer`、引导参数和本轮状态。首帧返回 `Running`，随后在 `OnUpdate` 中读取本轮结果。打开 `WinGuidance` 前会写入 `GuidanceData.IsWeak` 并关闭已有提示。当前轮开窗失败仍返回 `Failure`。

`Abort()`、`Dispose()` 或取走终态时，节点先解除对本轮的引用，再取消任务、解绑回调并释放取消源。例如同一节点中断后立即重启，关闭旧窗口不会让新一轮提前成功。若旧开窗延迟返回，只有登记的窗口实例和 `UserData` 都仍属于旧轮时才关闭它。

### 5.3 WaitSecondsAction 遮挡约定

- 仅当 `GuideModule.IsGuiding && !IsCurrentGuideWeak` 且 `UIModule.Get("WinGuidance") == null` 时打开 `WinWaitSecondsMask`；
- `WinGuidance` 存在时跳过开遮罩：强制引导依赖反向遮罩镂空透传点击，不能叠加可触摸的全屏透明遮罩；
- 遮罩异步打开期间若节点已结束，打开完成回调会立即关闭窗口；`StopBlocking()` 取消未完成打开请求并关闭已打开窗口。

## 6. 对外 API 与事件

### 6.1 公开属性与方法（`GuideModule.Interface.cs` / `.Save.cs`）

```csharp
bool IsGuiding { get; }
int CurrentGuideId { get; }       // 无引导为 0
int CurrentStepId { get; }        // 无引导为 0
bool IsCurrentGuideWeak { get; }

void SetPersistence(IGuidePersistence persistence);          // HotfixLauncher 注入并恢复进度
void ApplyProgress(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps);
void NotifyLoginComplete();                                 // 登录完成/重连成功后调用
void OnLogout();                                            // 登出/重连关窗前调用
bool ManualTriggerGuide(int guideId);                       // 手动触发（无条件组唯一入口）
void ForceStopCurrentGuide();
bool IsGuideCompleted(int guideId);
bool IsStepFinished(int stepId);
```

### 6.2 事件（`Framework/Guide/Event/`）

均为 sealed `GameEventArgs`，通过 `Create(...)` 从引用池创建、`Clear()` 复位：

| 事件 | 字段 | 触发时机 |
|---|---|---|
| `GuideGroupStartedEventArgs` | `GuideId` | 引导组开始 |
| `GuideGroupCompletedEventArgs` | `GuideId` | 引导组完成 |
| `GuideGroupAbortedEventArgs` | `GuideId` | 引导组中止（异常/强打断/目标丢失/手动中止） |
| `GuideStepChangedEventArgs` | `GuideId`、`StepId` | 步骤开始切换 |
| `GuideStepCompletedEventArgs` | `GuideId`、`StepId` | 步骤完成 |
| `GuidanceTargetLostEventArgs` | 无 | `WinGuidance` 查找目标超时（3 秒），模块收到后中止当前引导 |

模块自身订阅的事件：`LoadSceneSuccessEventArgs`、`OpenUISuccessEventArgs`、`ActionSlotGrantedEventArgs`、`GuidanceTargetLostEventArgs`。

## 7. 存档

### 7.1 接口与实现

`IGuidePersistence : IDisposable`（框架定义）：

```csharp
bool Load(out List<int> completedGuideIds, out List<int> finishedSteps);
void MarkDirty(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps);
```

Game 层实现 `Hotfix/Game/Save/GuidePersistence.cs`：

- 构造传入 `SaveService`，调用 `SaveService.Register(SaveKeys.Guide, BuildDto, ApplyDto)`；
- `Load` 读取 `SaveService.Load<GuideSave>(SaveKeys.Guide, out _)`，返回是否存在非空进度；
- `MarkDirty` 缓存两个 Id 列表并调用 `SaveService.MarkDirty(SaveKeys.Guide)`；
- `Dispose` 有脏数据时先 `SaveService.SaveSync(SaveKeys.Guide, BuildDto())`，再 `Unregister`；
- `ApplyDto` 供存档编辑器写回：识别 `GuideSave`，更新缓存、标脏并调用 `GuideModule.ApplyProgress` 刷新运行时进度。

存档键：`SaveKeys.Guide = "Guide"`（`Hotfix/Game/Save/SaveKeys.cs`）。DTO：`Protobuf/Proto/LocalData/Guide.proto` 生成 `Hotfix.Game.LocalData.GuideSave`：

```protobuf
message GuideSave
{
  repeated int32 CompletedGuideIds = 1; // 已完成的引导组 Id 列表
  repeated int32 FinishedSteps = 2;     // 已完成的步骤 Id 列表
}
```

### 7.2 存档规则

- `NotifyPersistenceDirty()` 只传出可存档的数据：非可重复且 `SaveType != None` 的已完成引导组；非可重复且 `SaveType == PerStep` 的所属组步骤；
- `EGuideSaveType.PerStep`：每步完成记录步骤 Id，整组完成记录引导组 Id；重新进入时 `GetStartStepId` 跳过已完成步骤续播；
- `EGuideSaveType.WholeGroup`：仅整组完成时记录引导组 Id；
- `EGuideSaveType.None`：不记录进度；
- `IsRepeatable == true`：不记完成、不写存档、完成时不移出触发索引。

### 7.3 注入时机

`HotfixLauncher.RegisterFeatureModules()` 在 `RegisterModule<GuideModule>()` 后注入 `ModuleManager.GetModule<GuideModule>()?.SetPersistence(new GuidePersistence(saveService))`；`SetPersistence` 内 `Load` 成功时调用 `ApplyProgress` 恢复进度并重建触发索引。

## 8. UI 表现层（Game/UI/Guide）

FGUI 包为 `Guide`，包含 `WinGuidance`、`WinDialogue`、`WinWaitSecondsMask` 以及组件 `BtnNext`。旧的 `WinGlobalMask`、`WinClickGuide`、`WinDialogGuide` 已删除，不再存在全局遮罩窗口。

### 8.1 WinGuidance（WinGuidance.cs + WinGuidance.Hole.cs）

参数对象 `GuidanceData`（`Game/Guide/Data/GuidanceData.cs`）：

| 模式 `EGuidanceMode` | 创建方法 | 定位方式 |
|---|---|---|
| `Position` | `FromPosition(Vector2 position)` | 固定 GRoot 全局坐标；默认镂空尺寸 200，无点击目标，强制引导点击任意位置完成 |
| `GObject` | `FromGObject(GObject target)` | 跟随指定 GObject 的包围盒，绑定目标点击 |
| `ViewURLPath` | `FromViewURLPath(targetWindow, componentPath)` | 打开时用 `GuiPathFinder.ParsePath` 解析路径分段，之后每帧用缓存的路径分段查找目标并跟随，绑定目标点击 |
| `ScenePosition` | `FromScenePosition(Vector3 scenePosition, Vector2 maskSize)` | 世界坐标经 `Camera.main.WorldToScreenPoint` 转屏幕、GRoot 坐标到窗口本地；无点击目标，强制引导点击完成 |
| `Jump` | `FromJump(targetWindow, componentPath)` | 跳转专用纯手指，查找目标用于定位但不计超时，任意点击结束 |

其他参数：`IsWeak`（由节点写入 `GuideModule.IsCurrentGuideWeak`）、`HoleShape`、`HoleCornerRadius`、`OnGuidanceCompleted`（关闭/销毁时幂等触发一次）。

行为规则：

- 被动模式（`IsWeak` 或 `Mode == Jump`）：隐藏遮罩与镂空、`WinUI.touchable = false`，Stage 捕获任意触摸开始即完成；对象池复用时强制模式恢复 `WinUI.touchable = true`。
- 强制模式：显示 `maskBg` 与 `_graphClickArea` 镂空。`ViewURLPath`/`GObject` 模式在 Stage 捕获中判断 `EventContext.initiator` 是否为目标或其子对象（沿 `DisplayObject.parent` 上溯，兼容圆形/多边形 GGraph 的精确命中）：命中则放行由目标 `onClick` 完成，未命中一律 `StopPropagation()` + `Stage.inst.CancelClick(touchId)` 阻断；目标未找到时同样阻断。
- 查找目标超时 `FIND_TARGET_TIMEOUT_SECONDS = 3f` 秒广播 `GuidanceTargetLostEventArgs`（只广播一次）；`Jump` 不触发超时。
- 手指 `_imgFinger` 置于目标左侧外侧，左侧放不下则放右侧外侧，`touchable = false`。
- 镂空区域相对目标包围盒外扩 `HOLE_PADDING = 8f`。

镂空形状规则（`EGuidanceHoleShape`：`Auto` / `Rect` / `Ellipse` / `RoundedRect`）：

- `Auto`：目标为 `GGraph` 时按其 `shape.graphics.meshFactory` 识别——`EllipseMesh` → 椭圆，`PolygonMesh` → 多边形（比例坐标按尺寸缩放，像素坐标按目标宽高归一化），`RegularPolygonMesh` → 正多边形/星形，`RoundedRectMesh` → 圆角矩形（四角半径按镂空尺寸与目标尺寸等比缩放），`RectMesh` 或其它 GGraph → 矩形；目标为普通控件（非 GGraph 且宽高有效）→ 圆角矩形（默认圆角 `12px` + 外扩 `8px`）；无目标（`Position`/`ScenePosition`）→ 矩形；多边形/正多边形/圆角矩形在目标尺寸无效时退化为矩形。
- 显式 `Ellipse`、`Rect` 无需目标即可绘制；显式 `RoundedRect` 在 `HoleCornerRadius > 0` 时使用该半径（叠加 `HOLE_PADDING`），否则使用默认 `12px` 兜底；`Rect` 强制直角。
- 遮罩重绘填充使用不透明 `Color(1,1,1,1)`：`FairyGUI-Image.shader` 有 `clip(col.a - 0.001)`，alpha=0 的片元会被丢弃、stencil 写不进去，导致反向遮罩镂空消失。
- 绘制缓存 `m_holeShapeSource/Size/Kind/Radius`，仅形状/尺寸/半径变化时重绘；目标失效或重新打开时重置。

### 8.2 WinDialogue

参数对象 `DialogueData`（`Game/Guide/Data/DialogueData.cs`）：`DialogueData.From(int dialogueId)`，`OnDialogueCompleted`。

- 按 `Id` 取 `TbDialogue`，`NextId` 串联对话链，空 = 结束；
- 逐字速度 `TYPEWRITER_CHARS_PER_SECOND = 30` 字/秒（`unscaledDeltaTime`）；
- `_btnNext` 点击推进：打字中显示全文；显示完推进下一句，`NextId` 为空或下一句不存在时结束；全屏按钮同时承担强制引导期间的点击遮挡；
- `Position` 决定 `_loaderBustLeft` / `_loaderBustRight` 显示，`Portrait` 作为对应 GLoader 的 `url`；`_txtName` 置空；
- 公开 `Restart(DialogueData data)`：先结算旧回调（解除旧节点 `Running`），再重置状态播放新对话链；`ShowDialogueAction` 在已有窗口时调用它；
- 播放结束或关闭/销毁时幂等通知 `OnDialogueCompleted` 一次并 `CloseSelf()`。

### 8.3 WinWaitSecondsMask

- 全屏透明、可触摸的空 `WinBase`（`Guide` 包）；
- 只由 `WaitSecondsAction` 在强制引导等待期间开关，用于阻挡下层 UI 点击；
- 限制：不可与 `WinGuidance` 同时可触摸。`WinGuidance` 依赖反向遮罩镂空把命中透传到目标；同层可触摸全屏遮罩会接住镂空处透传下来的点击，导致目标点不到；
- `GuideModule` 完成/中止时只关闭 `WinGuidance`/`WinDialogue`，`WinWaitSecondsMask` 由 `WaitSecondsAction` 在结束/`Abort`/`Dispose` 时自行关闭。

### 8.4 GuiPathFinder

`Hotfix/Game/Guide/GuiPathFinder.cs`：路径按 `/` 分段，纯数字段按子对象索引（`GList` 先 `ScrollToView(index)` 再 `GetChildAt(index)`），其余按 `GetChild(name)`；任意一段缺失返回 null。每帧重复查找目标时先用 `ParsePath` 缓存分段再调用 `Find(root, segments)` 重载，避免每帧 `Split` 分配临时字符串（`WinGuidance` 与 `WaitForClickAction` 已按此缓存）。

## 9. AkiBT 接入注意

- `HotFix.Framework` 与 `HotFix.Game` 两个 asmdef 均引用 `Kurisu.AkiBT`（GUID `bf89a8bf6625fad4eb6879c01e73541d`，运行时程序集 `Unity/Assets/3rdPlugins/AkiBT/Runtime/Core/Kurisu.AkiBT.asmdef`）；
- 行为树资产位于 `Unity/Assets/Bundles/BT/Guide_*.asset`，YooAsset 收集组 `BT`（`CollectPath: Assets/Bundles/BT`、`AddressByFileName`、`PackDirectory`）；`GuideStep.BehaviorTree` 配置填资产路径；
- 行为树以 `BehaviorTreeComponent.UpdateType.Manual` 创建，由 `GuideModule.TickRunner` 每 0.1 秒调用一次 `TickWithStatus()` 驱动，不使用 AkiBT 自身的 Unity Update；
- 节点序列化稳定性：行为树资产在 `nodeData.nodeType` 中记录 `_class` / `_ns` / `_asm`，节点字段为公开 `Shared*` 等序列化成员。重命名节点类、移动命名空间或更改所在程序集，会导致既有 `.asset` 无法反序列化对应节点；修改字段名/类型会丢失已配置的值。调整节点类前需评估既有资产迁移或重建；
- 节点类需保持无参构造，异步逻辑按现有节点模式用节点自持的 `CancellationTokenIssuer` 与状态标记，不要阻塞 `OnUpdate` 等待。

## 10. 已知限制与注意事项

- `PlayerIdle` 使用旧版 Input（`Input.anyKeyDown`、`Input.touchCount`）判断是否有操作；改为新输入系统时需同步改 `HasAnyInput()`。
- 当前四种触发类型均为状态型；瞬态类型扩展点 `GetSkipType` 恒返回 null。`GuideModule.TriggerCounter.cs` 的计数器基础设施已保留，但当前没有公开触发入口调用 `RecordCounterTrigger`。
- 条件判定发生在事件置脏帧、初始扫描、出队重校验时；除 `PlayerIdle` 节流外不做每帧全表扫描。出队重校验不满足的队列项直接丢弃，后续需重新触发。
- `UIOpen` 判定要求窗口在其所属层栈顶；界面配置表缺失时会退化为全局 `GetTop()` 并记录警告（全局栈顶会被 Tips 层常驻窗口遮挡）。
- 中止不标记完成、不写进度，后续可在下次触发或初始扫描时重新入队；步骤行为树返回 `Failure` 只记警告仍按完成推进，初始化失败则中止引导。
- `WinGuidance` 查找目标超过 3 秒会广播 `GuidanceTargetLostEventArgs`，模块收到后中止当前引导。
- 强制引导期间不允许与 `WinGuidance` 同时出现可触摸的全屏透明遮罩（见 `WaitSecondsAction` 与 `WinWaitSecondsMask` 约定）。
- 引导相关窗口（`WinGuidance`、`WinDialogue`）在引导完成/中止时由模块统一 `CloseNow`；其余引导 UI（如 `WinWaitSecondsMask`）由对应节点自行清理。
