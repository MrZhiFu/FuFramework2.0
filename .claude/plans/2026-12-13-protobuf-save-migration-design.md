# protobuf 本地存档迁移 — 设计

- 日期：2026-12-13
- 状态：待批准
- 范围：① 底座 + ② 使用方迁移 + ③ 清理，本次一次交付

## 1. 目标

把本地存档从 `GMD + SortedDictionary<string,string>`（含 JSON 值）整体替换为 protobuf `.data` 文件；删除 `BaseSerializerModel`；保留 `BaseModel` / `ModelModule`。支持 1000 件背包，保存异步、加载同步。

## 2. 已锁定决策

| 项 | 决策 |
|---|---|
| 文件扩展名 | `.data` |
| JSON / `BaseSerializerModel` | 删除 |
| Model 形态 | 运行时 Model + 单独 `[ProtoContract]` DTO + `SaveBinding` 组合 |
| `BaseModel` / `ModelModule` | 保留 |
| DTO 来源 | `.proto` 自动生成，按域拆多文件 |
| proto 目录 / 命名空间 | `Protobuf/Proto/LocalData` / `Hotfix.Game.LocalData`（框架层保留 `Save*` 命名） |
| 框架/业务边界 | 框架模块经接口 `ILocalizationPersistence` / `ISoundPersistence` / `IRedDotPersistence` 访问存档；Game 层实现并在 `HotfixLauncher` 注入 |
| 存档键 | 字符串常量在 Game 层：`Game/Save/SaveKeys.cs`（Language/Sound/RedDot/Player/Inventory） |
| 异步 | 保存异步（主线程快照 + 线程池序列化/写盘），加载同步 |
| 槽位 | 单槽位，接口预留 `slotId` |
| 完整性 | AES 可选 + CRC32；暂不压缩 |
| schema 演进 | protobuf 自动兼容 + 并行字段；不建迁移链 |
| 旧存档 | 无生产数据，格式重置 |

## 3. 架构方案对比

| 方案 | 做法 | 取舍 |
|---|---|---|
| **A（推荐）** | 新增 `SaveModule` + `SaveService` + `SaveFileStore`；每域一个 `.data`；迁移 4 个使用方；最后删旧层 | 职责清晰、可部分加载、异步安全；新增文件多，但一次性彻底 |
| B | 原地把 `StorageModule` 重写成 protobuf | 注册/命名少改；但模块名与 KV API 误导，旧 API 包袱难清 |
| C | 单个 `Slot.data` 装所有系统 | 原子性最简单；但每次全量序列化、不能部分加载，不适合 1000 件背包 + 设置 |

采用 **A**。

## 4. 目标架构

```
SaveModule（ModuleBase：生命周期 / 定时 / 暂停 / 退出）
 ├─ SaveService（槽位、脏标记、异步队列、加载结果）
 │   ├─ ProtobufSaveSerializer（唯一实现 ISaveSerializer）
 │   └─ SaveFileStore（头/CRC/AES/原子写/.bak/损坏隔离）
 └─ SaveBinding<TModel, TDto>（每个 Model 组合使用）

Hotfix/Game/AutoGen/Proto/LocalData/  ← .proto 生成的 DTO（LanguageSave/SoundSave/RedDotSave/PlayerSave/InventorySave/ItemSave）
Hotfix/Game/Save/                     ← LanguagePersistence/SoundPersistence/RedDotPersistence + SaveKeys
Hotfix/Game/Model/                    ← PlayerModel/InventoryModel
```

运行时 Model 仍由 `ModelModule` 管理，生命周期与事件来自 `BaseModel`。

## 5. 文件格式

- 路径：`Application.persistentDataPath/LocalData/{slotId?}/<Key>.data`
  - 单槽位时 `slotId` 为空；语言/音效/红点全局，玩家/背包同目录。
- 头（14 字节，小端）：
  | 字段 | 大小 | 说明 |
  |---|---|---|
  | magic | 4 | `FUSV` |
  | formatVersion | 1 | 文件格式版本（头/加密/压缩） |
  | flags | 1 | bit0 = 是否 AES |
  | payloadLength | 4 | 载荷长度 |
  | crc32 | 4 | 对「实际存储的载荷字节」校验 |
- 载荷：protobuf 字节；若开启 AES，则先 AES-CBC 再写。
- 原子写：`.data.tmp` → `File.Replace` → `.data.bak`；平台不支持时走「旧档转 .bak + 移动新档 + 失败回滚」。
- 加载结果：`Loaded / LoadedFromBackup / Missing / Corrupt`。
- 失败处理：主档 CRC/解析失败 → 回退 `.bak`；仍失败 → 改名隔离为 `.corrupt`，返回 `Corrupt`，**禁止用默认值覆盖**。

## 6. DTO 与 proto 组织

采用布局 1：存档协议与网络协议**平级目录**，避免网络导出器递归扫描把存档一起生成；生成代码也独立目录/命名空间。

```
Protobuf/
└── Proto/
    ├── Network/           // 网络协议（Protobuf/Proto/Network）
    └── LocalData/         // 客户端本地数据（存档/设置/红点）
        ├── Inventory.proto   // InventorySave、ItemSave
        ├── Player.proto      // PlayerSave
        ├── Language.proto    // LanguageSave
        ├── Sound.proto       // SoundSave、SoundGroupSetting
        └── RedDot.proto      // RedDotSave
```

- `Protobuf/Proto2CsExport-LocalData.bat` 只跑客户端：
  `--inputPath Protobuf/Proto/LocalData --outputPath Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData --namespaceName Hotfix.Game.LocalData --isGenerateErrorCode true`。
- 生成物 `AutoGen/Proto/LocalData/*.cs`；命名空间 `Hotfix.Game.LocalData`。
- 输出放在 `AutoGen/Proto/LocalData`，与网络 `AutoGen/Proto/Network` 平级；存档协议是纯 DTO（无 opcode），不产消息常量、不碰 `AutoGen/MessageIds` 与消息注册表。
- 框架层仍叫 `SaveModule / SaveService / SaveFileStore / SaveBinding`；存档键为字符串（`Game/Save/SaveKeys.cs`），`LocalData` 只表示数据域。
- 另改网络导出：`Protobuf/Proto2CsExport_Client/Server.{bat,sh}`、`Proto2CsExport-All.bat` 与 `Tools/ProtoExport/Properties/launchSettings.json` 的输入改为 `Protobuf/Proto/Network`，客户端输出 `AutoGen/Proto/Network`，命名空间不变（`Hotfix.Game.Proto`）；服务端输出不变。

约束（来自导出器）：
- 每个文件 `option module = N` 在本次导出内唯一；文件名去后缀全局唯一。
- 所有 message 必须顶层；不支持嵌套定义、`optional`/`oneof`/`reserved`、继承。
- 字段编号 ≤2046；每个 message 各自编号，永不复用。
- 跨文件组合靠同一命名空间 `Hotfix.Game.LocalData` 在 C# 编译期解析；**实施前先跑一次最小验证**。
- 每次导出整目录重建，Unity 重新导入重建 `.meta`。
- 纯 DTO（无 `Req/Rsp/Notify`、无 opcode）不会进 `MessageIdRegistry`。

DTO 定稿：
```proto
message LanguageSave { string Language = 1; }
message SoundSave { repeated SoundGroupSetting Groups = 1; }
message SoundGroupSetting { int32 GroupId = 1; float Volume = 2; bool Mute = 3; }
message RedDotSave { repeated int32 ReadKeys = 1; }
message PlayerSave { int64 RoleId = 1; string Name = 2; int32 Level = 3; int64 Gold = 4; InventorySave Inventory = 5; }
message InventorySave { repeated ItemSave Items = 1; int32 Capacity = 2; }
message ItemSave { int32 ItemId = 1; int32 Count = 2; int32 Level = 3; }
```

## 7. SaveService API

```csharp
TDto Load<TDto>(string key, out ELoadStatus status) where TDto : class, new();
void Register(string key, Func<object> dtoProvider);
void Unregister(string key);
void MarkDirty(string key);
UniTask SaveAsync(string key, object dto, CancellationToken token);
UniTask FlushDirtyAsync(CancellationToken token);
void SaveSync(string key, object dto);
void SaveSyncAll();
```

- 槽位 `slotId` 在构造 `SaveService(SaveFileStore store, string slotId = null)` 时确定（默认单槽位为空）。
- 写盘成功后仅在脏版本号未变时清除脏标记，写盘期间的新 `MarkDirty` 会被保留。

- 异步队列：单写者；`MarkDirty` 只置位；定时/关键点触发时在主线程 `dtoProvider()` 快照，再线程池序列化+写盘；多次标脏合并为「最新快照」。
- 取消：`SaveModule` 实现项目现有的异步取消收尾机制（若 `ICancelAsync` 可用），避免重启后旧任务写回新存档。

## 8. Model 形态

```csharp
public sealed class PlayerModel : BaseModel
{
    private readonly SaveBinding<PlayerModel, PlayerSave> m_saveBinding;
    private bool m_loadFailed;
    public long RoleId { get; private set; }
    public int Level { get; private set; }
    public long Gold { get; private set; }
    public bool IsOnline { get; set; }      // 纯运行时，不进 DTO

    public PlayerModel()
    {
        var service = ModuleManager.GetModule<SaveModule>()?.Service;
        m_saveBinding = new SaveBinding<PlayerModel, PlayerSave>(service, SaveKeys.Player, this, ToDto, Apply);
    }

    protected override void OnInitData()
    {
        if (m_saveBinding.Load(out var status)) return;
        if (status == ELoadStatus.Missing) { OnFirstInitData(); return; }
        m_loadFailed = true;    // Corrupt：保留原档不覆盖
    }

    public void AddGold(long delta)
    {
        Gold += delta;
        m_saveBinding.MarkDirty();
    }

    public UniTask FlushAsync(CancellationToken token) => m_saveBinding.SaveAsync(token);

    protected override void OnDispose()
    {
        if (!m_loadFailed) m_saveBinding.SaveSync();
        m_saveBinding.Unregister();
        base.OnDispose();
    }

    private static PlayerSave ToDto(PlayerModel model) => new PlayerSave { RoleId = model.RoleId, Level = model.Level, Gold = model.Gold };
    private static void Apply(PlayerModel model, PlayerSave dto) { model.RoleId = dto.RoleId; model.Level = dto.Level; model.Gold = dto.Gold; }
}
```

`SaveBinding` 负责：`Load(out status)`（`SaveService.Load` + `Apply`）、`MarkDirty`、`SaveAsync`、`SaveSync`、`Register/Unregister`。不是继承。

## 9. 生命周期与保存时机

| 时机 | 行为 |
|---|---|
| 启动 | `HotfixLauncher` 注入 `LanguagePersistence`（配置表加载前）；各 Model `OnInitData` 同步 `Load`；音效/红点持久化在模块注册后注入 |
| 模块接线 | 框架模块只依赖接口（`ILocalizationPersistence`/`ISoundPersistence`/`IRedDotPersistence`），Game 层实现 `LanguagePersistence`/`SoundPersistence`/`RedDotPersistence` |
| 数据变更 | `MarkDirty`，只置脏 |
| 定时 | `SaveModule.OnUpdate` 按 `AutoSaveInterval` 异步落盘 |
| 关键点 | 付费/任务完成/切场景调用 `FlushAsync(token)` |
| 切后台 | `OnApplicationPause(true)` → `SaveSyncAll()`（或带等待的异步落盘） |
| 退出/重启 | `OnDispose` → `SaveSyncAll()` + 取消在途异步 |
| 注册顺序 | `SaveModule` 必须在 Localization/Sound/RedDot/Model 之前注册；释放逆序在其后 |

## 10. 版本与 schema 演进

### 10.1 只保留文件格式版本
- `formatVersion`（头，1B）：头/加密/压缩等文件格式变化才动。
- 不设业务数据版本，不建迁移链、不冻结旧 DTO、不做迁移夹具。

### 10.2 protobuf 自动兼容
- 加字段：新编号，旧档取默认值。
- 删字段：旧数据被忽略；编号永不复用。
- 改名：`[ProtoMember(n)]` 编号不变即可。
- 同族类型拓宽：`int32 ↔ int64` 等 varint 类型 wire 兼容（注意大值截断）；`sint32 ↔ sint64`、`fixed32 ↔ sfixed32`、`fixed64 ↔ sfixed64`、`string ↔ bytes`。

### 10.3 合并/拆分/跨族类型：并行字段
- 新增新字段，保留旧字段（标记废弃），在 `Apply` 里做映射。
- 例：`FirstName + LastName → FullName`：新增 `FullName(3)`，保留 `1/2`；`Apply` 时 `FullName` 为空则拼接。
- 例：`Attack → AttackX/AttackY`：保留 `Attack(3)`，新增 `5/6`；`Apply` 时映射。
- 旧字段可长期保留；只有确认要清理时才做一次性处理。

### 10.4 禁止事项
- 不改字段编号。
- 不跨族直接改类型（如 `string → int32`），走并行字段。
- 不复用已废弃编号。

### 10.5 旧格式
- 旧 `GameData/*`（GMD/JSON）不读取；可一次性清理或忽略（新存档目录为 `LocalData/`）。

## 11. 删除清单

- `StorageModule.cs` / `.API.cs` / `.Const.cs`
- `StorageHelper.cs` / `.Save.cs`
- `Data.cs` / `DataSerializer.cs` / `Core/Serializer/FuSerializer.cs`
- `Model/BaseSerializerModel.cs`
- `RedDotModule.Const.cs`（旧红点 JSON 键常量）
- `Framework/LocalData`（Game 层实现取代）
- `SetObject/GetObject` 的存档使用
- 更新 `HotfixLauncher` 注册与文档

保留：`BaseModel`、`ModelModule`、`UtilityAOT.Json`（仅供网络调试/ToString，不用于存档）。

## 12. 实施批次概览

| 批次 | 内容 |
|---|---|
| ① 底座 | LocalData 导出脚本 + 最小验证 → SaveModule/SaveService/SaveFileStore/Serializer/SaveBinding → 框架模块持久化接口 → 迁移 Sound/Localization |
| ② 使用方 | RedDot 迁移 → Player/Inventory DTO 与 Model 脚手架 → 手动/探针 round-trip |
| ③ 清理 | 删除旧 KV 层与 BaseSerializerModel → 文档同步 → 全量回归 |

每个任务 ≤3 文件，Phase 7 中细化到代码块与验证命令。

## 13. 风险与缓解

| 风险 | 缓解 |
|---|---|
| protobuf-net 在 IL2CPP 是反射模式，大存档可能慢 | 真机 Release 测 1000 件背包；必要时考虑预编译/裁剪优化（不在本次范围） |
| 跨文件 proto 组合可能不被导出器支持 | 实施前最小验证；失败则同文件合并或手写该 DTO |
| 无自动化测试 | 加最小编辑器夹具：旧档加载、CRC 损坏回退、round-trip |
| 异步与 `OnDispose` 同步冲突 | 退出同步兜底；实现取消收尾，避免旧任务写回 |
| 模块顺序/暂停未落盘 | SaveModule 早注册、晚释放；补 `OnApplicationPause` 落盘 |

## 14. 验收标准

1. 编译 0 错误；仓库无 JSON 存档/旧 KV 层代码。
2. 语言、音量/静音、红点已读重启后生效，行为与现在一致。
3. Player/Inventory round-trip 正确（含 1000 件背包）。
4. CRC 失败回退 `.bak`；仍失败隔离且不覆盖。
5. 切后台/退出落盘；真机 Release IL2CPP 记录 1000 件保存/加载耗时与 GC。

## 15. 待确认（实施前默认处理）

- LocalData proto 跨文件组合：已用 `Protobuf/Proto/LocalData` 同命名空间解析验证通过。
- 服务端生成：LocalData 导出只跑客户端，不生成服务端代码。
- schema 演进：不建迁移链；按 §10 的「并行字段 + Apply」策略。
- `UtilityAOT.Json`：保留给网络调试，不用于存档。
