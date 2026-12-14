# protobuf 本地存档迁移 — 实施计划

- 日期：2026-12-13
- 依赖设计：`.claude/plans/2026-12-13-protobuf-save-migration-design.md`
- 执行方式：逐任务派实现子代理；主 Agent 只做编排与评审
- 每任务 ≤3 文件；改完必跑 `bash .claude/fu-unity-compile.sh`

## 全局约束（每个任务都适用）

- 五条铁律：无 `Task`、无协程、无 LINQ、运行时无反射、异步链有所有者。
- 异步：只用 `UniTask`；线程池用 `UniTask.RunOnThreadPool`；后台线程**禁止**调用 `UnityEngine.Debug` / `FuLogger`（主线程限定）。
- `Application.persistentDataPath` 只能在主线程取，路径算好后传线程池。
- 不手写 `.meta`；`refresh_assets` 让 Unity 生成。
- 删除文件时连带删除其 `.meta`。
- 日志用 `FuLogger`，只允许在主线程调用。
- 现有 `StorageModule` 在迁移完成前保留；Task 15 才删（现已全部删除，`Framework/Storage` 仅余说明 README）。

## Phase 8 预检修正（覆盖下文顺序）

**执行顺序（依赖优先）：**
`1 → 2 → 3 → 4 → 5 → 6 → 8 → 10 → 11 → 7 → 9 → 12 → 13 → 14 → 16 → 15c-1 → 15c-2 → 15b → 15a → 17 → 18`

- Task 7 的 `Settings` 依赖 Task 10/11，必须在 11 之后执行。
- 删除顺序：先删 `BaseSerializerModel`（16）→ 从 Launcher 反注册 Storage（15c-1）→ 删 StorageModule（15c-2）→ 删 StorageHelper（15b）→ 删 Data/DataSerializer/FuSerializer（15a）；否则中途编译失败。
- `SaveFileStore` 的根路径与 AES key 在**主线程**捕获；后台线程禁止访问 `GameSetting`/`persistentDataPath`。
- CRC32 用 `ICSharpCode.SharpZipLib.Checksum.Crc32`（项目已带）。
- `SaveFileStore`/`SaveService` 的写操作加**单写者锁**，避免异步写与 `OnDispose` 同步写竞争。
- Task 1 先读现有 `Proto2CsExport-All.bat` 复用其 DLL 路径/工作目录；未构建先 `dotnet build Tools/ProtoExport`。
- Task 18 探针放 Hotfix 的 `#if UNITY_EDITOR` 文件，避免 asmdef 改动。
- AES 仅在 `EnableEncrypt && key 非空` 时启用。
- `SaveSyncAll` 每个 key try/catch，单 key 失败不阻断其他。

## 任务总览

| # | 任务 | 文件数 | 验证 |
|---|---|---|---|
| 1 | LocalData proto 最小验证 | 3 | 导出 + 编译 |
| 2 | 存档键/常量/文件头 | 3 | 编译 |
| 3 | SaveFileStore | 1 | 编译 + 探针 |
| 4 | 序列化器 | 2 | 编译 |
| 5 | SaveService 核心 | 1 | 编译 |
| 6 | SaveService 异步 | 1 | 编译 |
| 7 | SaveModule | 2 | 编译 + Play |
| 8 | SaveBinding | 1 | 编译 |
| 9 | HotfixLauncher 注册 | 1 | Play |
| 10 | Language/Sound/RedDot proto | 3 | 导出 + 编译 |
| 11 | 持久化接口 + Game 层实现 | 6 | 编译 + 探针 |
| 12 | Sound/Localization 迁移 | 3 | 编译 + 行为 |
| 13 | RedDot 迁移 | 2 | 编译 + 行为 |
| 14 | Player/Inventory Model | 2 | 编译 + 探针 |
| 15a | 删 Data/DataSerializer/FuSerializer | 3 | 编译 |
| 15b | 删 StorageHelper | 2 | 编译 |
| 15c | 删 StorageModule + 反注册 | 3 | 编译 + Play |
| 16 | 删 BaseSerializerModel | 1 | 编译 |
| 17 | GameSetting 配置调整 | 1 | 编译 |
| 18 | 验证探针与真机 1000 件 | 1 | 探针 + 设备 |

---

## Task 1：LocalData proto 最小验证

**目标**：验证导出器支持「跨文件 message 组合」，并建立独立导出管线。

**文件**
- `Protobuf/Proto/LocalData/Inventory.proto`
- `Protobuf/Proto/LocalData/Player.proto`
- `Protobuf/Proto2CsExport-LocalData.bat`

**产出接口**：`Hotfix.Game.LocalData.PlayerSave`、`InventorySave`、`ItemSave`。

**代码**
```proto
// Inventory.proto
syntax = "proto3";
package Inventory;
option module = 8;

message InventorySave
{
  repeated ItemSave Items = 1;
  int32 Capacity = 2;
}

message ItemSave
{
  int32 ItemId = 1;
  int32 Count = 2;
  int32 Level = 3;
}
```
```proto
// Player.proto
syntax = "proto3";
package Player;
option module = 9;

message PlayerSave
{
  int64 RoleId = 1;
  string Name = 2;
  int32 Level = 3;
  int64 Gold = 4;
  InventorySave Inventory = 5;   // 跨文件组合
}
```
```bat
@echo off
setlocal
set ROOT=%~dp0..
dotnet "%ROOT%\Tools\ProtoExport\bin\Debug\net8.0\ProtoExport.dll" --mode unity --inputPath "%ROOT%\Protobuf\Proto\LocalData" --outputPath "%ROOT%\Unity\Assets\Scripts\Hotfix\Game\AutoGen\Proto\LocalData" --namespaceName Hotfix.Game.LocalData --isGenerateErrorCode true
if /I not "%1"=="ci" pause
```

**验证**
1. `Protobuf\Proto2CsExport-LocalData.bat ci`
2. 确认生成 `AutoGen/Proto/LocalData/PlayerSave.cs` 且引用 `InventorySave`。
3. `bash .claude/fu-unity-compile.sh` 0 错误。

**Traps**
- 导出器会**整目录删除重建**输出目录；不要手改生成物。
- 导出器不支持嵌套 message；本任务只用顶层 message 组合。
- 输出目录 `AutoGen/Proto/LocalData` 与网络 `AutoGen/Proto/Network` 平级；`MessageIds.gen.cs` 仍在 `AutoGen/MessageIds/`，不会被 LocalData 导出覆盖。
- 若跨文件组合失败：退路是 Player + Inventory 放同一文件，或改手写 DTO；报告后由用户裁决。

---

## Task 2：存档键 / 常量 / 文件头

**文件**
- `Hotfix/Game/Save/SaveKeys.cs`（存档键唯一来源：Language/Sound/RedDot/Player/Inventory）
- `Hotfix/Framework/Save/SaveModule.Const.cs`
- `Hotfix/Framework/Save/Core/SaveFileHeader.cs`

**产出接口**
```csharp
public static class SaveKeys { /* Language / Sound / RedDot / Player / Inventory */ }

public struct SaveFileHeader
{
    public const int SIZE = 14;
    public const byte CURRENT_FORMAT_VERSION = 1;
    public byte m_FormatVersion;
    public byte m_Flags;          // bit0 = encrypted
    public int  m_PayloadLength;
    public uint m_Crc32;
    public bool IsEncrypted => (m_Flags & 0x01) != 0;
    public static byte[] GetMagic(); // { 'F','U','S','V' }
}
```
`SaveModule.Const.cs` 常量：`DIR_SAVE = "LocalData"`、`FILE_EXT = ".data"`、`TEMP_SUFFIX = ".tmp"`、`BACKUP_SUFFIX = ".bak"`、`CORRUPT_SUFFIX = ".corrupt"`（文件格式版本在 `SaveFileHeader.CURRENT_FORMAT_VERSION`）。

**验证**：`bash .claude/fu-unity-compile.sh` 0 错误。

**Traps**：常量只放 `.Const.cs`；不要散落主文件。

---

## Task 3：SaveFileStore

**文件**
- `Hotfix/Framework/Save/Storage/SaveFileStore.cs`

**产出接口**
```csharp
public enum ELoadStatus { Loaded, LoadedFromBackup, Missing, Corrupt }

public sealed class SaveFileStore
{
    // 在主线程构造：捕获根路径与 AES 配置，后台线程只读字段
    public SaveFileStore(string rootPath, bool enableEncrypt, string encryptKey);
    public bool Read(string key, string slotId, out SaveFileHeader header, out byte[] payload, out ELoadStatus status);
    public bool Write(string key, string slotId, byte[] payload);
    public bool Exists(string key, string slotId);
}
```

**实现要点**
- 路径：`Path.Combine(Application.persistentDataPath, "LocalData", slotId, key + ".data")`；主线程解析后传线程池。
- 头：14B；CRC32 对存储的 payload 字节计算。
- AES：复用 `Utility.Encryption.Aes.AesEncrypt/Decrypt`；`flags.bit0` 标记。
- 原子写：`.tmp` → `Flush(true)` → `File.Replace` / 回退 `ReplaceByRename` → `.bak`；失败删 tmp。
- 读失败：主档 CRC/头错误 → 尝试 `.bak`，状态 `LoadedFromBackup`；仍失败 → 改名 `.corrupt`，状态 `Corrupt`。
- **后台线程不调用 FuLogger**：方法返回状态，由主线程记录日志。

**验证**：编译；Task 18 探针覆盖「正常写读、CRC 破坏回退、双坏隔离」。

**Traps**：`File.Replace` 平台差异；`.tmp/.bak` 跳过；`BinaryWriter` 长度前缀；AES 每次新建实例无共享状态。

---

## Task 4：序列化器

**文件**
- `Hotfix/Framework/Save/Serialization/ISaveSerializer.cs`
- `Hotfix/Framework/Save/Serialization/ProtobufSaveSerializer.cs`

**产出接口**
```csharp
public interface ISaveSerializer
{
    byte[] Serialize<T>(T value) where T : class;
    T Deserialize<T>(byte[] payload) where T : class, new();
}

public sealed class ProtobufSaveSerializer : ISaveSerializer { ... }
```

**实现要点**：`ProtoBuf.Serializer.Serialize(MemoryStream, value)` / `Deserialize<T>(MemoryStream)`；异常向上抛，由 SaveService 转 `Corrupt`。

**验证**：编译。

---

## Task 5：SaveService 核心

**文件**
- `Hotfix/Framework/Save/Service/SaveService.cs`

**产出接口**
```csharp
public sealed class SaveService
{
    public SaveService(SaveFileStore store, string slotId = null);
    public TDto Load<TDto>(string key, out ELoadStatus status) where TDto : class, new();
    public void Register(string key, Func<object> dtoProvider);
    public void Unregister(string key);
    public void MarkDirty(string key);
    public void SaveSync(string key, object dto);
    public void SaveSyncAll();
    public int DirtyCount { get; }
}
```

**实现要点**
- `Load`：`SaveFileStore.Read` → `ProtobufSaveSerializer.Deserialize`；失败转 `Corrupt`。
- `Register`：保存 provider（Model 快照函数）。
- `MarkDirty`：置脏。
- `SaveSync`：`Serialize` + `Write`（主线程；仅退出/暂停兜底用）。
- `SaveSyncAll`：遍历脏 key，`provider()` 取 DTO，`SaveSync`。
- 无迁移逻辑。

**验证**：编译。

---

## Task 6：SaveService 异步

**文件**
- `Hotfix/Framework/Save/Service/SaveService.Async.cs`

**产出接口**
```csharp
public UniTask SaveAsync(string key, object dto, CancellationToken token);
public UniTask FlushDirtyAsync(CancellationToken token);
public UniTask WaitIdleAsync(CancellationToken token);   // 重启/取消收尾等待在途写盘
```

**实现要点**
- 主线程取 DTO 快照；`UniTask.RunOnThreadPool` 里 `Serialize` + `Write`（路径/密钥提前在主线程取好）。
- `bool m_flushing` 防重入；`FlushDirtyAsync` 逐个 await，避免并发写同一文件。
- 取消令牌透传；不在后台线程写日志。

**验证**：编译；Play 模式观察无卡顿。

**Traps**：`RunOnThreadPool` 不可访问 Unity API；`FuLogger` 主线程限定。

---

## Task 7：SaveModule

**文件**
- `Hotfix/Framework/Save/SaveModule.cs`
- `Hotfix/Framework/Save/SaveModule.API.cs`

**产出接口**
```csharp
public sealed partial class SaveModule : ModuleBase, ICancelAsync
{
    public SaveService Service { get; }
    public void FlushAllSync();
    public CancellationToken Token { get; }
    public UniTask CancelAsync();
}
```

**实现要点**
- `OnInit`：读 `GameSetting` 的 `EnableAutoSave/AutoSaveInterval/EnableEncrypt/EncryptKey`；存档根目录 `persistentDataPath/LocalData`（`DIR_SAVE`）；创建 `SaveFileStore` 与 `SaveService`。
- `OnUpdate`：按间隔 `FlushDirtyAsync(Token).Forget()`。
- `OnApplicationPause(true)`：`SaveSyncAll()`。
- `OnDispose`：取消在途 + 保留排水快照 + `SaveSyncAll()`；`CancelAsync` 等待在途写盘结束后再同步落盘。
- `OnInit` 可重复：重建 Service/清脏状态。

**验证**：编译；Play 下初始化成功。

---

## Task 8：SaveBinding

**文件**
- `Hotfix/Framework/Save/Core/SaveBinding.cs`

**产出接口**
```csharp
public sealed class SaveBinding<TModel, TDto> where TModel : class where TDto : class, new()
{
    public SaveBinding(SaveService service, string key, TModel owner, Func<TModel, TDto> toDto, Action<TModel, TDto> apply);
    public bool Load();
    public bool Load(out ELoadStatus status);
    public void MarkDirty();
    public UniTask SaveAsync(CancellationToken token);
    public void SaveSync();
    public void Unregister();
}
```

**实现要点**：`SaveService` 由构造方注入（避免与 `SaveModule` 循环依赖）；首次使用时 `Register(key, () => toDto(owner))`；`Load` 调 `Load<TDto>` + `apply`；`Unregister` 解绑。

**验证**：编译。

---

## Task 9：HotfixLauncher 注册

**文件**
- `Hotfix/HotfixLauncher.cs`

**改动**：`RegisterBaseModules` 中在 `LocalizationModule` **之前**注册 `SaveModule`，并注入 `LanguagePersistence`；`RegisterFeatureModules` 中在 RedDot/Sound 注册后注入 `RedDotPersistence`/`SoundPersistence`（T15 删除旧 `StorageModule` 注册）。

**验证**：编译；Play 下模块初始化顺序正确（Save 先于 Localization/Sound）。

---

## Task 10：Language / Sound / RedDot proto

**文件**
- `Protobuf/Proto/LocalData/Language.proto`
- `Protobuf/Proto/LocalData/Sound.proto`
- `Protobuf/Proto/LocalData/RedDot.proto`

**代码**
```proto
// Language.proto
syntax = "proto3";
package Language;
option module = 10;

message LanguageSave { string Language = 1; }
```
```proto
// Sound.proto
syntax = "proto3";
package Sound;
option module = 11;

message SoundSave { repeated SoundGroupSetting Groups = 1; }

message SoundGroupSetting
{
  int32 GroupId = 1;
  float Volume = 2;
  bool Mute = 3;
}
```
```proto
// RedDot.proto
syntax = "proto3";
package RedDot;
option module = 12;

message RedDotSave { repeated int32 ReadKeys = 1; }
```

**验证**：`Protobuf\Proto2CsExport-LocalData.bat ci`；编译 0 错误。

---

## Task 11：框架持久化接口 + Game 层持久化实现

**文件**
- `Hotfix/Framework/Localization/ILocalizationPersistence.cs`
- `Hotfix/Framework/Sound/ISoundPersistence.cs`
- `Hotfix/Framework/RedDot/IRedDotPersistence.cs`
- `Hotfix/Game/Save/LanguagePersistence.cs`
- `Hotfix/Game/Save/SoundPersistence.cs`
- `Hotfix/Game/Save/RedDotPersistence.cs`

**产出接口**
```csharp
public interface ILocalizationPersistence : IDisposable { string Load(); void MarkDirty(string language); UniTask FlushAsync(CancellationToken token); }
public interface ISoundPersistence : IDisposable { float GetVolume(int groupId, float defaultValue); void SetVolume(int groupId, float value); bool GetMute(int groupId, bool defaultValue); void SetMute(int groupId, bool value); UniTask FlushAsync(CancellationToken token); }
public interface IRedDotPersistence : IDisposable { IReadOnlyList<int> Load(); void MarkDirty(IReadOnlyCollection<int> readKeys); }
```

**实现要点**：Game 层实现构造时接收 `SaveService`，加载对应 `LanguageSave`/`SoundSave`/`RedDotSave` 并 `Register(SaveKeys.Xxx, BuildDto)`；`MarkDirty` 更新内存后 `SaveService.MarkDirty`；`Dispose` 注销 provider（红点有未落盘变更时先 `SaveSync`）；音效无档时用调用方默认值。

**验证**：编译；Task 18 探针做语言/音效/红点 round-trip。

---

## Task 12：Sound / Localization 迁移

**文件**
- `Hotfix/Framework/Sound/SoundModule.SoundGroup.cs`
- `Hotfix/Framework/Sound/SoundModule.cs`（`SetPersistence`）
- `Hotfix/Framework/Localization/LocalizationModule.cs`（`SetPersistence`）
- `Hotfix/Framework/Localization/LocalizationModule.API.cs`

**改动**
- `SoundGroup.Init`：从注入的 `ISoundPersistence.GetVolume/GetMute(GroupId, 配置默认值)` 读；不再用 `StorageModule`。
- `SoundGroup.Volume/Mute` setter：`ISoundPersistence.SetVolume/SetMute`（标脏）。
- `LocalizationModule.SetPersistence`：注入 `ILocalizationPersistence` 后加载已保存语言（配置表加载前生效）；空则系统语言；保留 PlayerPrefs 双写。
- `ApplyLanguageChangeAsync`：`MarkDirty(...)` + PlayerPrefs 同步 + 广播事件 + best-effort `FlushAsync(token)`。
- 删除 `using StorageModule` 相关字段与调用。

**验证**：编译；Play 改语言/音量 → 重启生效。

**Traps**：Init 赋值不得触发写盘；PlayerPrefs 双源同步不能丢。

---

## Task 13：RedDot 迁移

**文件**
- `Hotfix/Framework/RedDot/RedDotModule.cs`
- `Hotfix/Framework/RedDot/IRedDotPersistence.cs`（Task 11 新增，模块只依赖接口）
- 删除 `Hotfix/Framework/RedDot/RedDotModule.Const.cs`

**改动**
- 新增 `SetPersistence(IRedDotPersistence)`，模块只经接口加载/标脏已读状态；`LoadReadState` 调 `m_persistence.Load()`（null → 空集，保留非法枚举跳过）。
- `MarkRead`/已读变更调 `m_persistence.MarkDirty(m_readSet)`。
- 删除 `GetObject/SetObject`、`RedDotData` JSON 键常量与旧 `RedDotModule.Const.cs`。

**验证**：编译；Play 标记已读 → 重启仍已读。

---

## Task 14：Player / Inventory Model

**文件**
- `Hotfix/Game/Model/PlayerModel.cs`
- `Hotfix/Game/Model/InventoryModel.cs`

**产出接口**：`PlayerModel : BaseModel`、`InventoryModel : BaseModel`，各持 `SaveBinding<Model, PlayerSave/InventorySave>`（键 `SaveKeys.Player`/`SaveKeys.Inventory`）；`ToDto/Apply`；`AddGold/AddItem` 等示例变更方法；加载失败（`Corrupt`）不覆盖原档。

**验证**：编译；Task 18 探针做 1000 件 round-trip。

---

## Task 15a：删除旧序列化层

**文件**
- `Hotfix/Framework/Storage/Data.cs`
- `Hotfix/Framework/Storage/DataSerializer.cs`
- `Hotfix/Framework/Core/Serializer/FuSerializer.cs`

**改动**：删除文件与 `.meta`；确认无引用；同步 `Hotfix/Framework/RedDot/RedDotModule.Const.cs`（旧红点 JSON 键常量）一并删除。

**验证**：`rg "DataSerializer|FuSerializer|<Data>"` 无调用；编译 0 错误。

---

## Task 15b：删除 StorageHelper

**文件**
- `Hotfix/Framework/Storage/StorageHelper.cs`
- `Hotfix/Framework/Storage/StorageHelper.Save.cs`

**验证**：编译；无引用。

---

## Task 15c：删除 StorageModule + 反注册

**文件**
- `Hotfix/Framework/Storage/StorageModule.cs`
- `Hotfix/Framework/Storage/StorageModule.API.cs`
- `Hotfix/Framework/Storage/StorageModule.Const.cs`
- `Hotfix/HotfixLauncher.cs`（移除注册）

> 若超过 3 文件，拆成两个任务：先删两个 `.cs`，再删最后一个 + Launcher。

**验证**：编译；Play 启动无异常。

---

## Task 16：删除 BaseSerializerModel

**文件**
- `Hotfix/Framework/Model/BaseSerializerModel.cs`

**验证**：编译；确认 `BaseModel/ModelModule` 不受影响。

---

## Task 17：GameSetting 配置调整

**文件**
- `AOT/GameSetting.cs`

**改动**：保留 `EnableAutoSave/AutoSaveInterval/EnableEncrypt/EncryptKey`；如命名带 `Storage` 语义则改注释为「存档」；不新增字段。

**验证**：编译。

---

## Task 18：验证探针与真机

**文件**
- `Hotfix/Game/Save/SaveProbe.cs`（整文件 `#if UNITY_EDITOR`，菜单 `SaveProbe/Run`；放 Hotfix 避免改 asmdef）

**内容**
1. Language/Sound/RedDot 持久化 round-trip：写入 → 落盘/释放 → 重建加载断言。
2. Player/Inventory 1000 件 round-trip：断言数量与字段。
3. CRC 破坏：篡改一字节 → 读回退 `.bak`；双坏 → `Corrupt` 且原档不被覆盖。
4. 文件存在性：`LocalData` 下 Language/Sound/Inventory `.data` 存在。

**验证**
- `execute_menu_item "SaveProbe/Run"`，结果写临时文件并读回（避免 `read_console` 消费式读取）。
- 真机：Development 包 + `device_script_execute` 或 `fu-device-probe`，测 1000 件保存/加载耗时与 GC。

---

## 计划完成标准

- 所有任务编译 0 错误。
- 任务 18 探针全绿。
- 仓库无旧 JSON/KV/`BaseSerializerModel` 引用。
- 语言/音量/红点行为与迁移前一致。
- 真机 1000 件背包保存/加载数据入报告。
