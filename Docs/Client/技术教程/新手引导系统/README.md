# 新手引导系统（FuFramework Guide）

[客户端文档首页](../../README.md) · [技术教程](../../README.md#技术教程)

> 面向小白的系列自学资料。每篇按 **What（是什么）→ Why（为什么）→ How（怎么走）** 展开，
> 每篇末尾附自测题与答案，方便随学随考。
>
> **定位**：这是一份**本项目已落地的引导系统学习文档**，基于仓库真实代码与配置编写：
> 讲"新手引导系统应该怎么设计、代码里现在是怎么实现的"，而不是只讲抽象概念。
> 可以边读边对照：
> - 框架核心：`Unity/Assets/Scripts/Hotfix/Framework/Guide/`
> - 全局动作互斥：`Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/`
> - 业务数据与节点：`Unity/Assets/Scripts/Hotfix/Game/Guide/`
> - 表现层窗口：`Unity/Assets/Scripts/Hotfix/Game/UI/Guide/`
> - 存档实现：`Unity/Assets/Scripts/Hotfix/Game/Save/GuidePersistence.cs`

> 不想读字？先打开图解版：[`README-eli5.html`](README-eli5.html)。

## 它解决什么问题

一句话：**把"新手引导"从"每个场景手写一段流程"变成"配置表描述 + 触发引擎 + 优先级队列 + 行为树步骤 + 表现窗口 + 存档恢复"**。

- 旧做法（已删除的 `WinClickGuide` / `WinDialogGuide` 手写流程）：每加一段引导就要改代码、加界面、自己记进度。
- 新做法：策划在三张表里配"何时触发、优先级多高、有哪几步、每步跑哪棵行为树、说什么台词"，
  代码只负责**触发、排队、执行、表现、存档**五件事，且各管一层。

一个能直接对照本项目的例子（配置见 `Config/Excels/Tables/`）：

1. 玩家登录进入 `WinMain` → `NotifyLoginComplete()` 全表扫描 → 命中引导组 `1001` 的 `EnterScene Main` 条件；
2. `1001` 入队并启动 → 步骤 `101` 加载 `Guide_101.asset` → `ShowDialogueAction(1011)` 打开 `WinDialogue`，逐字播放对话 `1011 → 1012`；
3. 对话结束推进到步骤 `102` → `OpenUIFingerGuidanceAction(WinMain, _btnBag)` 打开 `WinGuidance`，在背包按钮处镂空并显示手指；
4. 玩家点击 `_btnBag` → 背包打开、手指关闭 → 步骤完成，写入存档 `FinishedSteps`（101/102）与 `CompletedGuideIds`（1001）；
5. 引导 `1001` 完成置脏 `GuideCompleted 1001` → 下一帧触发引导组 `1020`（`TriggerOr = GuideCompleted 1001`），在 `WinBag/_btnClose` 上显示手指。

## 篇目导航

| 篇 | 主题 | 类型 |
|----|------|------|
| [00 · 方案总览](00-方案总览.md) | 一页看懂整个系统：配置 → 触发 → 排队 → 行为树 → 表现 → 存档 | 总览 |
| [01 · 引导系统是什么](01-引导系统是什么.md) | 输入、处理、输出；为什么用配置驱动 | 基础 |
| [02 · 先把名词说清楚](02-先把名词说清楚.md) | 引导组、步骤、触发条件、强/弱引导、双缓冲、ActionScheduler 等 | 概念 |
| [03 · 配置模型与数据设计](03-配置模型与数据设计.md) | 三张表、`GuideTrigger`、枚举、首步骤推导、示例数据 | 设计 |
| [04 · 运行时数据结构设计](04-运行时数据结构设计.md) | GuideModule 的索引 / 双缓冲 / 队列 / 进度集合 / 内存所有权 | 设计 |
| [05 · 触发引擎](05-触发引擎.md) | 触发索引、事件置脏、双缓冲、初次扫描、空闲门控、手动触发 | 设计 |
| [06 · 调度与执行](06-调度与执行.md) | 优先级队列、强打断弱、ActionScheduler、步骤执行、完成/中止 | 设计 |
| [07 · 行为树与节点](07-行为树与节点.md) | GuideRunner、AkiBT 资产、节点异步状态机、六个节点的用法 | 设计 |
| [08 · 表现层：手指引导与镂空](08-表现层：手指引导与镂空.md) | 五种定位模式、反向遮罩、镂空形状自适应、点击命中与防穿透 | 设计 |
| [09 · 表现层：对话与等待遮罩](09-表现层：对话与等待遮罩.md) | 逐字对话链、`Restart` 接管、`WinWaitSecondsMask` 使用约定 | 设计 |
| [10 · 存档与生命周期](10-存档与生命周期.md) | 进度集合、`GuidePersistence`、断点续播、登出/重连清理 | 设计 |
| [11 · 常见疑问](11-常见疑问.md) | 强打断弱、层栈顶、alpha=1、边缘穿透、失败推进等答疑 | 概念/FAQ |
| [12 · 六步落地顺序](12-六步落地顺序.md) | 从零到可用：先做什么、怎么验收、有哪些风险 | 落地 |

## 三条阅读路线

**A. 10 分钟建立心智**：00 → 01 → 02 → 04。
先看全景，再知道它是什么、几个词什么意思、内存里有哪些数据结构。

**B. 准备改系统/做设计**：03 → 04 → 05 → 06 → 10。
看配置长什么样、运行时怎么组织、触发与调度怎么走、进度怎么落盘与恢复。

**C. 改表现层（手指/镂空/对话）**：07 → 08 → 09 → 11。
看行为树节点怎么打开窗口、五种定位与镂空怎么画、点击怎么判定、对话与等待遮罩怎么配合。

## 术语约定（贯穿全篇）

| 名词 | 一句话解释 |
|---|---|
| **引导组** | 一次完整的引导任务，配置在 `G-GuideGroup`；有类型、优先级、触发条件、存档类型 |
| **引导步骤** | 引导组里链式执行的一环，配置在 `G-GuideStep`；每一步对应一棵行为树资产 |
| **对话** | `G-Dialogue` 里的一句台词；用 `NextId` 串成对话链，可带左右立绘 |
| **触发条件** | `GuideTrigger` 结构：类型 + 目标键 + 次数（`PlayerIdle` 时为秒数） |
| **强制引导（Forced）** | 显示遮罩与镂空，点击目标才继续；可强行打断正在运行的弱引导 |
| **弱引导（Weak）** | 无遮罩、`WinUI.touchable = false`，任意点击透传并结束，不阻挡下层操作 |
| **存档类型** | `PerStep` 每步记录 / `WholeGroup` 整组完成记录 / `None` 不记录 |
| **可重复组** | `IsRepeatable=true`：不记完成、不写存档、完成后不移出触发索引 |
| **双缓冲** | `m_dirtyAccum` 与 `m_dirtyReady` 两个集合交替使用，事件先写前者、下帧处理后者 |
| **状态型 / 瞬态** | 状态型触发现场重查条件是否成立；瞬态触发只在"事件发生的那次"成立（当前版本预留扩展点） |
| **强打断弱** | 当前是弱引导、队首是强制引导时，直接中止弱引导并开强制引导 |
| **ActionScheduler** | 全局动作互斥槽位：同一时刻只允许一个全局表现动作占用屏幕，引导优先级 `Guide = 400` 最高 |
| **AkiBT 行为树** | 外部行为树框架；每个步骤加载一棵 `BehaviorTreeAsset`，由 `GuideRunner` 手动 Tick |
| **镂空** | `WinGuidance` 反向遮罩上挖出的可交互洞；形状可自动识别目标或显式指定 |
| **手指** | 箭头动画 `_imgFinger`，摆在镂空左侧外（放不下则右侧外），不拦截点击 |
| **目标丢失** | 强制引导 3 秒内找不到目标，广播 `GuidanceTargetLostEventArgs`，模块中止当前引导 |
| **全局跳过开关** | `GameSetting.Instance.OpenGuide` 为 false 时所有触发、入队、调度短路 |

## 方案假设（本项目技术背景）

- Unity 2022.3 + HybridCLR 热更，框架模块在 `HotFix.Framework` 程序集、游戏业务在 `HotFix.Game` 程序集（依赖单向 `HotFix.Game → HotFix.Framework`）；
- 配置表用 Luban 生成到 `Hotfix.Game.Config`（框架共享枚举 `fw` 分组生成到 `Hotfix.Framework.Config`）；
- 界面用 FairyGUI（FGUI 包 `Guide`，层级 `EUILayer.Guide = 3500`）；
- 行为树用 AkiBT，资产放在 `Unity/Assets/Bundles/BT/`，由 YooAsset 收集组 `BT` 打包；
- 异步统一用 UniTask，事件走 `EventModule` + `ReferencePool`，存档走 `SaveService` + protobuf `LocalData`。

## 相关文档

- 框架模块事实规范书：[`Hotfix/Framework/Guide/README.md`](../../../../Unity/Assets/Scripts/Hotfix/Framework/Guide/README.md)
- 全局动作互斥：[`Hotfix/Framework/ActionScheduler/README.md`](../../../../Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/README.md)
- 项目架构与技术栈：[`Docs/项目架构与技术栈.md`](../../../项目架构与技术栈.md)
- 行为树三方库：`AkiKurisu/AkiBT`（`Unity/Assets/3rdPlugins/AkiBT/`）

---

开始：[00 · 方案总览](00-方案总览.md)
