# FuFramework Save Module

## 1. 简介

FuFramework Save 模块是本地存档服务：按字符串存档键管理 DTO 的同步加载、脏标记与异步/同步落盘。文件采用自定义 14 字节头 + protobuf 载荷 + CRC32（可选 AES），支持原子写、`.bak` 回退与损坏隔离；框架层只提供基础设施与持久化接口，不包含任何业务 DTO 或业务实现（这些位于 `Hotfix/Game/Save/` 与 `Hotfix/Game/AutoGen/Proto/LocalData/`）。

## 2. 核心特性

- **字符串键 + 一档一文件**：每个存档键对应 `LocalData/<Key>.data`；单槽位，`slotId` 已预留用于未来多槽位子目录
- **自定义文件格式**：`FUSV` magic + 格式版本 + 标志 + 载荷长度 + CRC32；载荷为 protobuf 字节，可选 AES-CBC 加密（CRC 针对实际存储字节）
- **原子写与回退**：`.tmp` 落盘 → `File.Replace`（平台不支持时降级两段改名）→ 旧档留作 `.bak`；主档坏回退 `.bak` 并隔离坏主档为 `.corrupt`
- **同步加载 / 异步保存**：启动与 `GetModel` 在主线程同步读取；保存时主线程构建 DTO 快照，线程池序列化并写盘
- **写盘有序**：每次写盘分配递增序号并按键记录最近成功写入的序号，旧的异步写不会覆盖新的同步/异步写
- **脏标记 + 版本号**：`MarkDirty` 自增版本号；异步写成功时仅当版本未变才清除脏标记，写盘期间的新改动会保留到下一次
- **错误可见**：读/反序列化/写盘失败记录 `FuLogger` 日志；后台线程内部不调用 Unity API 与日志
- **调试写回**：`SaveService.Register` 可同时提供「数据写回运行时」回调（`TryApplyDto`），供存档调试面板手动修改数据后先写回运行时再落盘，避免被自动保存 / 退出兜底用旧内存覆盖（仅 Play 模式；非运行时调试面板为离线模式，见第 9 节第 6 条）
- **依赖倒置**：Localization / Sound / RedDot 各自声明 `I*Persistence` 接口，由 Game 层实现并在组合根 `HotfixLauncher` 注入

## 3. 核心概念

### 3.1 文件格式

文件头 14 字节（小端）：

| 偏移 | 大小 | 字段 | 说明 |
|---|---|---|---|
| 0 | 4 | magic | `FUSV` |
| 4 | 1 | formatVersion | 当前为 1；不等于当前版本判为损坏 |
| 5 | 1 | flags | bit0 = 是否 AES 加密 |
| 6 | 4 | payloadLength | 存储载荷字节数（加密后长度） |
| 10 | 4 | crc32 | 对存储载荷字节计算；偏移常量见 `SaveFileHeader.OFFSET_*` |
| 14 | N | payload | protobuf 字节；开启 AES 时为 AES-CBC 密文 |

### 3.2 路径与键

- 根目录：`Application.persistentDataPath/LocalData`（`SaveModule.DIR_SAVE`，仅主线程在 `SaveModule.OnInit` 解析并传给 `SaveFileStore`）
- 文件路径：`LocalData/[slotId/]<Key>.data`
- 键：字母、数字、下划线，由 `SaveFileStore.ValidateKey` 校验；业务键集中在 `Hotfix/Game/Save/SaveKeys.cs`
- 附加文件：写入中 `.tmp`、上一份 `.bak`、损坏隔离 `.corrupt`

### 3.3 读取状态（`ELoadStatus`）

| 状态 | 含义 |
|---|---|
| `Loaded` | 主档读取并校验成功 |
| `LoadedFromBackup` | 主档不可用，从 `.bak` 恢复成功（主档已隔离为 `.corrupt` 或不存在） |
| `Missing` | 主档与 `.bak` 都不存在 |
| `Corrupt` | 主备均不可用或无法安全隔离主档。服务拒绝该键写入，直至重新加载成功 |

## 4. 核心类说明

### 4.1 SaveModule

继承 `ModuleBase` 并实现 `ICancelAsync`，负责服务创建与触发落盘：

- `OnInit()`：从 `GameSetting.Instance.EnvironmentConfig?.SaveEncryptionKey` 读取构建期烘焙的存档加密密钥（为空不加密），创建 `SaveFileStore` 与 `SaveService`；`GameSetting` 本身不再存放任何存档配置
- `OnUpdate()`：距上次自动保存达到 `AUTO_SAVE_INTERVAL_SECONDS`（`SaveModule.Const.cs`，60 秒）且存在脏键时 `FlushDirtyAsync(Token).Forget()`
- `OnApplicationPause(true)`：`SaveSyncAll()` 同步兜底
- `OnDispose()`：取消在途自动保存、保留排水快照、`SaveSyncAll()`
- `CancelAsync()`：等待在途异步写盘结束（`WaitIdleAsync`）后再同步落盘剩余脏数据；可重入

公开 API：`Service`（`SaveService`）、`FlushAllSync()`。

### 4.2 SaveService

| 方法 | 说明 |
|---|---|
| `Load<TDto>(string key, out ELoadStatus status)` | 同步读取并解析。主档校验或解析失败时尝试备份，安全恢复后返回备份数据和 `LoadedFromBackup`，未能加载时返回 null |
| `Register(string key, Func<object> provider, Func<object, bool> applyDto = null)` | 注册脏键写盘时的数据快照提供者；可选同时注册数据写回运行时回调（调试面板手动修改用，返回 false 表示拒绝） |
| `Unregister(string key)` | 注销提供者与写回回调并清除脏标记（调用方需先落盘） |
| `TryApplyDto(string key, object dto)` | 把已编辑的数据写回该键的运行时持有者（调用注册的写回回调）；无回调或回调拒绝返回 false |
| `MarkDirty(string key)` | 置脏并自增该键的脏版本号 |
| `SnapshotDirty()` / `TryBuildDto(key, out object)` | 取脏键快照 / 在锁外调用提供者构建 DTO |
| `SaveSync(key, dto)` / `SaveSyncAll()` | 同步序列化并写盘；单键失败不阻断其它键 |
| `SaveAsync(key, dto, token)` / `FlushDirtyAsync(token)` | 线程池序列化并写盘；批量版逐个落盘，取消时保留未写脏键 |
| `WaitIdleAsync(token)` | 等待在途异步写盘计数归零（重启排水用） |

- `Load` 与 `CommitPayload` 共用提交锁。同一个服务实例按键保护存档。发生 `Corrupt` 后，注销再注册或重读得到 `Missing` 都不会解除保护。重新读到有效主档或安全恢复备份才允许新写入。
- `AllocateWriteSequence` 分配递增序号。提交时先拒绝受保护键以及恢复前已领号但尚未提交的旧写入，保留待保存标记，再按 `m_lastCommittedSequences` 判断普通写入顺序。其他键可继续保存。
- 异步成功清除脏标记时只在该键版本未变化时生效（`ClearDirtyIfVersion`）

### 4.3 SaveFileStore

- 构造时接收根路径、加密开关与密钥（主线程传入，后台线程只读）；`enableEncrypt = true` 且密钥为空时抛 `ArgumentException`
- 加密配置来自构建期：平台开关 `BuildPlatformDefinition.EncryptSaves` + 环境变量 `FU_SAVE_ENCRYPTION_KEY`，构建时烘焙进临时 `EnvironmentConfig.SaveEncryptionKey`（为空不加密）；编辑器 Play 未烘焙时不加密
- 公开的 `Read` 只检查文件头、长度、CRC 和解密。服务用 `ReadCandidate` 选档，主档内容解析失败时再用 `TryReadBackup` 单独读取备份。备份解析成功后才隔离坏主档。已有 `.corrupt` 时给新副本追加唯一后缀。
- 例如主档通过 CRC 但 protobuf 内容被截断，若备份也无法解析，两份原件都留在原处。若两份文件均未通过文件层校验，仍按原规则尝试隔离。
- `Write(key, slotId, payload)`：可选 AES 加密 → 组头与 CRC → 原子写（`.tmp` + `Flush(true)` + `File.Replace` / 降级改名）
- `Exists(key, slotId)`；键与槽标识字符校验（字母/数字/下划线）
- 设计为可被后台线程调用：内部不记日志，失败通过返回值与状态表达

### 4.4 SaveBinding<TModel, TDto>

运行时 Model 与 protobuf DTO 的组合式绑定（非继承）：

- `Load(out ELoadStatus)`：`SaveService.Load<TDto>` + `apply`
- `MarkDirty()` / `SaveAsync(token)` / `SaveSync()`：首次使用时注册提供者 `m_toDto(m_owner)` 与写回回调（复用 `m_apply`）
- `Unregister()`：Model 销毁时解绑

### 4.5 ProtobufSaveSerializer

`ISaveSerializer` 唯一实现：按运行时类型调用 `ProtoBuf.Serializer.NonGeneric.Serialize`，反序列化用泛型 `Serializer.Deserialize<T>`；空载荷返回新实例。

### 4.6 模块持久化接口

| 接口 | 所在模块 | Game 层实现 | 存档键 |
|---|---|---|---|
| `ILocalizationPersistence` | `Framework/Localization` | `Game/Save/LanguagePersistence.cs` | `SaveKeys.Language` |
| `ISoundPersistence` | `Framework/Sound` | `Game/Save/SoundPersistence.cs` | `SaveKeys.Sound` |
| `IRedDotPersistence` | `Framework/RedDot` | `Game/Save/RedDotPersistence.cs` | `SaveKeys.RedDot` |

- 注入点：`HotfixLauncher` 组合根；`LanguagePersistence` 须在配置表加载前注入，`RedDotPersistence` / `SoundPersistence` 在对应模块注册后注入
- 各实现负责 `Dispose` 时同步落盘未保存变更并注销提供者
- 三个持久化实现与 `Player`/`Inventory` 的 `SaveBinding` 均通过 `SaveService.Register(..., applyDto)` 提供写回回调：Language 走 `LocalizationModule.SetLanguageAsync`；Sound 重建缓存后让各 `SoundGroup.ApplyPersistence()`；RedDot 重建缓存并调 `RedDotModule.ApplyReadState`

## 5. 使用示例

```csharp
// 读取（启动期/模型初始化，主线程）
var service = ModuleManager.GetModule<SaveModule>().Service;
var save = service.Load<PlayerSave>(SaveKeys.Player, out var status);
if (save == null && status == ELoadStatus.Missing)
{
    // 首次初始化
}

// 标记变更并择机异步落盘
service.MarkDirty(SaveKeys.Player);
await service.SaveAsync(SaveKeys.Player, dto, cancellationToken);
```

## 6. 目录结构

```text
Save/
├── SaveModule.cs                 # 模块生命周期（自动保存/暂停/销毁/取消排水）
├── SaveModule.API.cs             # 运行时 API（Service / FlushAllSync）
├── SaveModule.Const.cs           # 目录/扩展名/文件后缀常量
├── Core/
│   ├── ELoadStatus.cs            # 读取结果状态
│   ├── SaveBinding.cs            # Model 与 DTO 的绑定
│   └── SaveFileHeader.cs         # 14 字节文件头与偏移常量
├── Serialization/
│   ├── ISaveSerializer.cs        # 序列化抽象
│   └── ProtobufSaveSerializer.cs # protobuf-net 实现
├── Service/
│   ├── SaveService.cs            # 读取/注册/脏标记/同步写盘/提交序号
│   └── SaveService.Async.cs      # 异步写盘/批量落盘
├── Storage/
│   └── SaveFileStore.cs          # 头/CRC/AES/原子写/.bak/隔离
└── README.md
```

## 7. 依赖

- **Hotfix.Framework.Core**：`ModuleBase`、`ModuleManager`、`Utility`（CRC32 / AES）
- **AOT.Framework.Core.Log**：`FuLogger`（仅主线程调用）
- **AOT.Framework.ModuleSetting.Runtime**：`GameSetting.EnvironmentConfig`（构建期烘焙的存档加密密钥）
- **Cysharp.Threading.Tasks**：`UniTask`、`UniTask.RunOnThreadPool`
- **ProtoBuffer.Runtime**：protobuf-net 序列化
- **UnityEngine**：`Application.persistentDataPath`（仅主线程构造路径）

## 8. 最佳实践

1. **DTO 快照必须在主线程构建**：传给 `SaveAsync` 的对象须为新建副本（见 `PlayerModel.ToDto` / `InventoryModel.ToDto`），后台线程只做序列化与写盘
2. **默认走脏标记 + 自动保存**：数据变更只 `MarkDirty()`；关键节点（付费、任务完成、切场景）再主动 `FlushAsync(token)`
3. **生命周期兜底**：Model 在 `OnDispose` 调 `SaveSync()` 后 `Unregister()`；持久化实现在 `Dispose` 先 `SaveSync` 再 `Unregister`
4. **新增业务存档**：先在 `Protobuf/Proto/LocalData/` 增 `.proto` → 跑 `Proto2CsExport-LocalData.bat` → 在 `SaveKeys` 增常量 → 业务 Model 组合 `SaveBinding`

## 9. 注意事项

1. **禁止在后台线程调用 Unity API 或 `FuLogger`**：`SaveFileStore` / `SaveService` 线程池段只返回值与状态
2. **不要绕过 `SaveBinding` / `SaveService` 直接写文件**：写盘顺序、脏标记与回滚依赖服务内部序号和提交锁
3. **主档损坏回退后不要直接写默认值**：Model 收到 `Corrupt` 应跳过回写（见 `PlayerModel` / `InventoryModel` 的 `m_loadFailed` 守卫）
4. **没有迁移链**：格式版本不匹配按损坏处理；schema 演进依赖 protobuf 字段增删与并行字段策略
5. **加密配置由构建期注入**：在构建基础配置中勾选平台的「是否对本地存档加密」，并在构建机/CI 设置环境变量 `FU_SAVE_ENCRYPTION_KEY`（`BuildBaseConfig` 只存变量名，构建时烘焙进临时 `EnvironmentConfig`）；密钥随客户端下发，属于混淆级防护，启用后必须保持稳定——更换密钥会导致旧档无法解密而被判损坏
6. **写回回调只在主线程调用**：`TryApplyDto` 由调试面板 OnGUI 触发，回调内把编辑后的数据同步到运行时持有者（Model / 模块缓存）；回调返回 false 时不落盘。写回后由面板 `MarkDirty` + `SaveSync`，避免停 Play 时 `OnDispose` 用旧内存覆盖。非运行时（未进 Play）调试面板不连接运行模块，走离线模式：经反射构造 `SaveFileStore` / `SaveService` 直接读写磁盘存档（同一文件格式与 `.bak` 规则，无运行时写回），键→DTO 类型按约定 `Hotfix.Game.LocalData.{Key}Save` 解析

## 10. 学习资料

- [Protobuf 序列化与存档](../../../../../../Docs/Client/技术教程/Protobuf序列化与存档/README.md)：从 JSON 到 protobuf 存档的原理、并发正确性与测试经验（What/Why/How + 自测）
