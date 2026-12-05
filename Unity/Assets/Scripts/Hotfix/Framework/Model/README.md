# FuFramework Model Module

## 1. 简介

FuFramework Model 模块是游戏框架的 MVVM 架构中 Model 层的管理器，负责统一管理所有数据模型的创建、获取和清理。该模块提供了基础的事件通信能力和可选的 JSON 序列化/持久化能力，方便数据模型进行模块间通信和本地存储。

## 2. 核心特性

- **统一管理**：`ModelModule` 集中管理所有 Model 实例的生命周期
- **事件支持**：`BaseModel` 内置事件订阅和广播能力
- **JSON 持久化**：`BaseSerializerModel` 支持 JSON 序列化，配合 `StorageModule` 实现数据本地持久化
- **Newtonsoft.Json**：基于 Newtonsoft.Json 实现序列化，支持 `[JsonIgnore]` 和 `[JsonProperty]` 控制序列化行为

## 3. 核心概念

### 3.1 类继承体系

```
BaseModel (Model 基类，事件支持)
    └── BaseSerializerModel (可序列化 Model，JSON 持久化)
        └── 用户自定义 Model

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
        ┌──────────┐  ┌──────────┐  ┌──────────┐
        │ PlayerModel│  │ ShopModel │  │SettingModel│
        │ (BaseSer   │  │ (BaseSer  │  │ (BaseSer   │
        │  Model)    │  │  Model)   │  │  Model)    │
        └──────────┘  └──────────┘  └──────────┘
```

> 示意图：PlayerModel / ShopModel / SettingModel 为示例类，`Game/Model/` 当前无对应文件。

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

### 4.3 BaseSerializerModel

可序列化的 Model 基类，继承 `BaseModel`，增加 JSON 序列化/持久化能力。

**核心功能：**

```csharp
public abstract class BaseSerializerModel : BaseModel
{
    // 持久化（Save/Load 为私有，由 OnInitData/OnDispose 自动调用）
    protected virtual string GetFileName()         // 本地存储文件名（默认类名）
    protected virtual void OnFirstInitDate()       // 数据文件不存在时调用

    // Newtonsoft.Json 特性支持
    // [JsonIgnore]  - 忽略序列化
    // [JsonProperty("name")] - 自定义序列化名称
}
```

## 5. 使用示例

### 5.1 定义 Model

```csharp
using Hotfix.Framework.Event;
using Hotfix.Framework.Model;
using Newtonsoft.Json;

// 简单 Model
public class PlayerModel : BaseModel
{
    public int Level { get; set; }
    public int Gold { get; set; }
    public string PlayerName { get; set; }

    protected override void RegisterEvents()
    {
        base.RegisterEvents();
        // 订阅事件
        Subscribe<PlayerLevelUpEventArgs>(OnLevelUp);
    }

    private void OnLevelUp(GameEventArgs e)
    {
        Level++;
        // 通知 UI 刷新...
    }

    protected override void OnDispose()
    {
        base.OnDispose();
        UnSubscribe<PlayerLevelUpEventArgs>(OnLevelUp);
    }
}

// 可持久化的 Model
public class SettingModel : BaseSerializerModel
{
    [JsonProperty("volume")]
    public float MusicVolume { get; set; } = 1f;

    [JsonProperty("sfx")]
    public float SFXVolume { get; set; } = 1f;

    [JsonIgnore]  // 不序列化此字段
    public bool IsDirty { get; set; }

    // 数据加载/保存由基类自动执行（OnInitData/Load 与 OnDispose/Save），无需手动调用
}
```

### 5.2 使用 Model

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Model;
using UnityEngine;

public class ModelExample
{
    private ModelModule m_modelModule;

    public void Init()
    {
        m_modelModule = ModuleManager.GetModule<ModelModule>();

        // 创建并获取 PlayerModel
        var playerModel = m_modelModule.GetModel<PlayerModel>();
        playerModel.PlayerName = "Player1";
        playerModel.Level = 10;

        // 创建并获取 SettingModel
        var settingModel = m_modelModule.GetModel<SettingModel>();
        settingModel.MusicVolume = 0.8f;
    }

    public void AccessModel()
    {
        // 获取已存在的 Model
        var playerModel = m_modelModule.GetModel<PlayerModel>();
        Debug.Log($"玩家等级: {playerModel.Level}");
    }
}
```

## 6. 目录结构

```text
Model/
├── ModelModule.cs          # Model 管理模块
├── BaseModel.cs            # Model 基类 (事件支持)
├── BaseSerializerModel.cs  # 可序列化 Model (JSON 持久化)
└── README.md               # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 ModuleBase 基类
- **Hotfix.Framework.Event**：事件系统
- **Hotfix.Framework.Storage**：本地存储（BaseSerializerModel 持久化）
- **Newtonsoft.Json**（外部）：JSON 序列化

## 8. 最佳实践

1. **Model 职责单一**：每个 Model 只管理一个领域的数据
2. **事件解耦**：Model 之间通过事件通信，避免直接引用
3. **按需持久化**：只有需要保存的数据才继承 `BaseSerializerModel`
4. **生命周期钩子**：`BaseModel` 子类在 `OnInitData` 中初始化数据、在 `RegisterEvents` 中订阅事件；`BaseSerializerModel` 子类的 `OnInitData` 已被 `sealed`（基类负责加载存档），改用 `OnFirstInitDate()`（无存档时初始化）或 `GetFileName()`（自定义存档名）（`BaseModel` 无 `Clear` 钩子）
5. **生命周期管理**：在 `OnDispose` 中取消订阅、清理数据；事件注册器由基类在 Dispose 时自动归还

## 9. 注意事项

1. Model 实例由 `ModelModule` 统一管理，不要手动 new 和销毁
2. `BaseSerializerModel` 在 `OnDispose` 时自动 `Save()`（JSON 序列化），每次移除/清空 Model 都会写本地存档
3. 序列化字段必须是 public 或标记 `[JsonProperty]`
4. 引用类型字段需要正确处理序列化和反序列化
