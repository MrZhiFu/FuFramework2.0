# FuFramework Storage Module（已删除）

原 `StorageModule` / `StorageHelper` / `DataSerializer` / `Data` 旧键值存储层已随 protobuf 本地存档迁移删除，目录中不再有模块代码。

新存档实现见：

- 框架层 `Framework/Save/`：`SaveModule`、`SaveService`、`SaveFileStore`、`SaveBinding`、`ProtobufSaveSerializer`（文件头 `FUSV` + CRC32 + 可选 AES + `.bak` 回退）
- 存档协议 `Protobuf/Proto/LocalData/` → 生成 `Game/AutoGen/Proto/LocalData/`（命名空间 `Hotfix.Game.LocalData`）
- Game 层适配：`Game/Save/`（`SaveKeys`、`LanguagePersistence`、`SoundPersistence`、`RedDotPersistence`）
- 存档路径：`Application.persistentDataPath/LocalData/<Key>.data`
- 详细契约见 `Framework/Save/README.md`
