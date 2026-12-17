# FuFramework Model Module

## 1. 简介

FuFramework Model 模块是游戏框架的 MVVM 架构中 Model 层的管理器，负责统一管理所有数据模型的创建、获取和清理。该模块提供了基础的事件通信能力；需要本地存档的 Model 在业务层组合 `SaveBinding<TModel, TDto>` 接入 protobuf 存档（见 `Framework/Save`）。

## 2. 核心特性

- **统一管理**：`ModelModule` 集中管理所有 Model 实例的生命周期
- **事件支持**：`BaseModel` 内置事件订阅和广播能力
- **组合式存档**：业务 Model 组合 `SaveBinding<TModel, TDto>` 完成加载/标脏/异步与同步落盘（DTO 来自 `Game/AutoGen/Proto/LocalData/`）

## 3. 核心概念

### 3.1 类继承体系

```
BaseModel (Model 基类，事件支持)
    └── 用户自定义 Model（需要存档时组合 SaveBinding<TModel, TDto>）

ModuleBase (框架模块基类)
    └── ModelModule (Model 管理模块)
```

### 3.2 Model 架构

```
┌─────────────────────────────────────────────────────────────┐
│                     ModelModule                              │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  m_modelDict (Dictionary<Type, BaseModel>)          │   │
│  │  - 按类型管理所有 Model 实例                         │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                              │
                ┌─────────────┼─────────────┐
                ▼             ▼             ▼
        ┌─────────────────┐  ┌──────────────────┐
        │ PlayerModel     │  │ InventoryModel   │
        │ (组合 SaveBinding)│  │ (组合 SaveBinding) │
        └─────────────────┘  └──────────────────┘
```

> 示意图：`Game/Model/` 当前提供 `PlayerModel` 与 `InventoryModel`，二者均通过组合 `SaveBinding` 接入存档。

## 4. 核心类说明

### 4.1 ModelModule

Model 管理模块，继承自 `ModuleBase`。

**核心方法：**

```csharp
// 获取 Model（不存在时内部创建）
T GetModel<T>() where T : BaseModel, new()

// 清理 Model
void RemoveModel<T>()
```

> `CreateModel<T>()` 为 private 内部实现，仅在 `GetModel<T>()` 未命中时调用，业务侧不直接调用。

### 4.2 BaseModel

Model 基类，内置事件通信能力（生命周期由 ModelModule 内部 Init/Dispose 编排）。

**核心属性/方法：**

```csharp
public abstract class BaseModel
{
    // 事件通信（类型键：事件参数类型即事件标识，见 Event 模块 README §4.4）
    protected void Subscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs
    protected void UnSubscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs
    public void Broadcast(GameEventArgs eventArgs)
    public void BroadcastNow(GameEventArgs eventArgs)

    // 生命周期（由 ModelModule 内部 Init/Dispose 编排）
    protected virtual void OnInitData() { }
    protected virtual void RegisterEvents() { }
    protected virtual void OnDispose() { }
}
```

### 4.3 存档组合（SaveBinding）

原 `BaseSerializerModel`（JSON 持久化）已删除。需要存档的 Model 在构造时创建 `SaveBinding<TModel, TDto>`（示例见 `Game/Model/PlayerModel.cs`、`InventoryModel.cs`）：

- `OnInitData()` 中调用 `m_binding.Load(out var status)`；`Missing` 走首次初始化，`Corrupt` 保留原档不写默认值
- 数据变更调用 `m_binding.MarkDirty()`
- 关键点 `FlushAsync(token)` → `m_binding.SaveAsync(token)`；`OnDispose()` 中 `SaveSync()` + `Unregister()`

## 5. 使用示例

### 5.1 定义 Model（存档组合）

实际实现见 `Game/Model/PlayerModel.cs`（Game 层代码属于 `HotFix.Game` 程序集，可以 `using Hotfix.Game.*`；`HotFix.Framework` 程序集内不得引用下列 Game 命名空间），核心结构如下：

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Model;
using Hotfix.Framework.Save;
using Hotfix.Game.LocalData;
using Hotfix.Game.Save;

public sealed class PlayerModel : BaseModel
{
    private readonly SaveBinding<PlayerModel, PlayerSave> m_binding;
    private bool m_loadFailed;

    public long RoleId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public int Level { get; private set; }
    public long Gold { get; private set; }

    public PlayerModel()
    {
        var service = ModuleManager.GetModule<SaveModule>()?.Service;
        m_binding = new SaveBinding<PlayerModel, PlayerSave>(service, SaveKeys.Player, this, ToDto, Apply);
    }

    protected override void OnInitData()
    {
        if (m_binding.Load(out var status))
            return;
        if (status == ELoadStatus.Missing)
        {
            Level = 1;
            return;
        }
        // Corrupt：保留原档，不写默认值
        m_loadFailed = true;
    }

    public void AddGold(long delta)
    {
        Gold += delta;
        m_binding.MarkDirty();
    }

    protected override void OnDispose()
    {
        if (!m_loadFailed)
            m_binding.SaveSync();
        m_binding.Unregister();
        base.OnDispose();
    }

    private static PlayerSave ToDto(PlayerModel model) => new()
    {
        RoleId = model.RoleId,
        Name   = model.Name,
        Level  = model.Level,
        Gold   = model.Gold,
    };

    private static void Apply(PlayerModel model, PlayerSave dto)
    {
        model.RoleId = dto.RoleId;
        model.Name   = dto.Name ?? string.Empty;
        model.Level  = dto.Level;
        model.Gold   = dto.Gold;
    }
}
```

### 5.2 使用 Model

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Model;
using Hotfix.Game.Model;
using UnityEngine;

public class ModelExample
{
    private ModelModule m_modelModule;

    public void Init()
    {
        m_modelModule = ModuleManager.GetModule<ModelModule>();

        // 获取（不存在时内部创建并加载存档）
        var playerModel = m_modelModule.GetModel<PlayerModel>();
        playerModel.AddGold(100);

        var inventoryModel = m_modelModule.GetModel<InventoryModel>();
        inventoryModel.AddItem(10001, 2);
    }

    public void AccessModel()
    {
        var playerModel = m_modelModule.GetModel<PlayerModel>();
        Debug.Log($"玩家金币: {playerModel.Gold}");
    }
}
```

## 6. 目录结构

```text
Model/
├── ModelModule.cs          # Model 管理模块
├── BaseModel.cs            # Model 基类 (事件支持)
└── README.md               # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 ModuleBase 基类
- **Hotfix.Framework.Event**：事件系统
- **Hotfix.Framework.Save**：本地存档（业务 Model 经 `SaveBinding` 组合接入）
- Game 侧业务 Model 另引用 `Hotfix.Game.LocalData`（存档 DTO，`Game/AutoGen/Proto/LocalData/`）与 `Hotfix.Game.Save`；Framework 模块自身不得引用 Game 侧命名空间

## 8. 最佳实践

1. **Model 职责单一**：每个 Model 只管理一个领域的数据
2. **事件解耦**：Model 之间通过事件通信，避免直接引用
3. **按需持久化**：只有需要保存的数据才组合 `SaveBinding`
4. **生命周期钩子**：`BaseModel` 子类在 `OnInitData` 中初始化/加载数据、在 `RegisterEvents` 中订阅事件；无存档时做首次初始化（`ELoadStatus.Missing`），`Corrupt` 时保留原档不写默认值
5. **生命周期管理**：在 `OnDispose` 中同步落盘、解绑、取消订阅、清理数据；事件注册器由基类在 Dispose 时自动归还

## 9. 注意事项

1. Model 实例由 `ModelModule` 统一管理，不要手动 new 和销毁
2. 存档由 `SaveModule` 定时异步落盘，关键点调用 `FlushAsync(token)`，`OnDispose` 用 `SaveSync()` 兜底
3. 存档 DTO 字段来自 `.proto` 生成的 `Hotfix.Game.LocalData` 类型
4. 存档键在 `Game/Save/SaveKeys.cs`（全部存档键：Language/Sound/RedDot/Player/Inventory）
