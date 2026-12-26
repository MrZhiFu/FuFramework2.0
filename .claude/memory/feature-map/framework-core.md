# 框架基座与通用机制

根路径：`Unity/Assets/Scripts/Hotfix/Framework/<模块>/`

| 功能 | 文件 |
|---|---|
| 模块基类 | `Core/ModuleBase.cs` |
| 模块管理器（注册/驱动/销毁） | `Core/ModuleManager.cs` |
| 帧驱动（MonoSingleton） | `Core/GameDriven.cs` |
| ~~全局模块访问入口~~ | 已删除（R1），改用 `ModuleManager.GetModule<T>()` |
| 单例基类 | `Core/Singleton/` |
| 异步工具 | `Core/Async/` |
| 数据结构（池化集合等） | `Core/DataStruct/` |
| 扩展方法 | `Core/Extension/` |
| 属性系统 | `Core/Property/` |
| 引用池 | `Core/ReferencePool/` |
| 任务池 | `Core/TaskPool/` |
| 真机探针服务（仅编辑器/Development 构建） | `DeviceProbe/` |
| 热更代码入口（模块注册顺序） | `Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs` |
| 事件模块 | `Event/EventModule*.cs`、`Event/EventRegister.cs` |
| 定时器模块 | `Timer/TimerModule.cs`、`Timer/TimerRegister.cs`、`Timer/Base/`、`Timer/Sub/` |
| 对象池模块 | `ObjectPool/ObjectPoolModule*.cs`、`ObjectPool/Pool/`、`ObjectPool/Base/` |
| 有限状态机 | `FSM/FsmModule.cs`、`FSM/Fsm.cs`、`FSM/FsmStateBase.cs` |
| 游戏流程 | `Procedure/ProcedureModule.cs`、`Procedure/ProcedureBase.cs` |
| 本地存档（protobuf） | `Save/README.md`、`Save/SaveModule*.cs`、`Save/Service/SaveService*.cs`、`Save/Storage/SaveFileStore.cs`、`Save/Core/{SaveBinding,SaveFileHeader,ELoadStatus}.cs`、`Save/Serialization/`；模块持久化接口 `Localization/ILocalizationPersistence.cs`、`Sound/ISoundPersistence.cs`、`RedDot/IRedDotPersistence.cs`（Game 层实现位于 `Game/Save/*Persistence.cs`，存档键 `Game/Save/SaveKeys.cs`） |
| 音效 | `Sound/SoundModule*.cs` |
| 场景 | `Scene/SceneModule.cs` |
| 场景渲染与画质切换 | `Rendering/README.md`、`Rendering/RenderingModule.cs`、`Unity/Assets/Scripts/AOT/Framework/Rendering/{RenderService,RenderConfig}.cs`、`Unity/Assets/Rendering/RenderConfig.asset` |
| URP 管线与渲染器 | `Unity/ProjectSettings/{GraphicsSettings,QualitySettings}.asset`、`Unity/Assets/Rendering/{Universal,SceneRenderer,UIRenderer,CaptureRenderer}.asset` |
| 下载 | `Download/DownloadModule*.cs`、`Download/Agent/`、`Download/Task/` |
| 实体 | `Entity/EntityModule*.cs`、`Entity/Info/` |
| 引导 | Framework：`Guide/GuideModule*.cs`（含 `.Const/.Types/.Save/.TriggerIndex/.TriggerFlush/.TriggerCounter/.InitialCheck/.Idle/.Events/.Interface/.Queue/.Scheduling`）、`Guide/GuideRunner.cs`、`Guide/IGuidePersistence.cs`、`Guide/Event/`；Game：`Game/Guide/Data/{GuidanceData,DialogueData}.cs`、`Game/Guide/GuiPathFinder.cs`、`Game/Guide/Nodes/`、`Game/UI/Guide/{WinGuidance,WinGuidance.Hole,WinDialogue,WinWaitSecondsMask}.cs`、`Game/Save/GuidePersistence.cs`、`Game/Save/SaveKeys.cs`（`Guide`）、`LocalData/Guide.proto`；配置表 `Config/Excels/Tables/G-GuideGroup-c-引导组表.xlsx`、`G-GuideStep-c-引导步骤表.xlsx`、`G-Dialogue-c-对话表.xlsx`；行为树 `Unity/Assets/Bundles/BT/` |
| 动作调度（全局互斥槽位） | `ActionScheduler/ActionSchedulerModule.cs`、`ActionScheduler/EActionPriority.cs`、`ActionScheduler/Event/ActionSlotGrantedEventArgs.cs` |
| 红点调试面板 | `Unity/Assets/Editor/FuFramework/RedDot/RedDotDebugWindow*.cs` |
| 红点 | `RedDot/RedDotModule*.cs`、`RedDot/RedDotNode.cs`、`RedDot/RedDotKey.cs` |
| 数据模型基类 | `Model/ModelModule.cs`、`Model/BaseModel.cs` |
| AOT 工具（日志/扩展/工具类） | `Unity/Assets/Scripts/AOT/Framework/{Log,Extension,Utility}/` |
| 游戏层模型 | `Unity/Assets/Scripts/Hotfix/Game/Model/` |
| 游戏层存档实现 | `Unity/Assets/Scripts/Hotfix/Game/Save/`、`Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/` |
| 游戏层事件 | `Unity/Assets/Scripts/Hotfix/Game/Events/` |
