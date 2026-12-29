# Protobuf 序列化与存档

[客户端文档首页](../../README.md) · [技术教程](../../README.md#技术教程)

> 面向小白的系列自学资料。每篇都从 **What（是什么）→ Why（为什么这样设计）→ How（真实代码怎么走）** 三个维度展开，每篇末尾附自测题与答案，方便随学随考。
> 内容基于仓库真实代码与本次迁移实测，可边读边对照：框架在 `Unity/Assets/Scripts/Hotfix/Framework/Save/`，业务实现在 `Unity/Assets/Scripts/Hotfix/Game/Save/`，协议源在 `Protobuf/Proto/LocalData/`，设计文档在 `.claude/plans/2026-12-13-protobuf-save-migration-design.md`。

## 它解决什么问题

一句话：**把"一个 Model 存成一个 JSON 字符串、塞进 GMD 二进制字典"的旧存档，换成"一个 DTO 存一个 protobuf `.data` 文件"的新存档**——体积更小、字段有 schema、写入有原子替换与备份、读取损坏可回退，并能支撑 1000 件背包这种大数据。

本次迁移同时删除了旧的 JSON 持久化链路：`BaseSerializerModel`、`StorageModule`、`StorageHelper`、`Data`、`DataSerializer`、`FuSerializer`。

## 篇目导航

| 篇 | 主题 | 关键词 |
|----|------|--------|
| [01 · 为什么本地存档要改用 protobuf](01-为什么本地存档要改用protobuf.md) | 从 JSON 到 protobuf | 旧 GMD+JSON、1000 件背包、体积/耗时对比、放弃 JSON |
| [02 · protobuf 是什么：线格式与兼容规则](02-protobuf是什么-线格式与兼容规则.md) | protobuf 原理 | tag/wire type、varint、proto3 默认值省略、字段编号兼容、生成链 |
| [03 · 自定义存档文件：14 字节头、CRC 与 AES](03-自定义存档文件-14字节头-CRC与AES.md) | 文件格式 | `FUSV`、偏移常量、CRC 对密文、AES-CBC、`ELoadStatus` |
| [04 · 一张备份如何救命：原子写与损坏隔离](04-一张备份如何救命-原子写与损坏隔离.md) | 崩溃安全 | `.tmp`+`Flush(true)`、`File.Replace`、`.bak` 回退、`.corrupt` 隔离 |
| [05 · 异步保存为什么难：脏标记、版本与写盘序号](05-异步保存为什么难-脏标记-版本与写盘序号.md) | 并发正确性 | `MarkDirty` 版本号、线程池写盘、提交锁、per-key 写序号、排水 |
| [06 · 框架不碰业务：持久化接口与组合根](06-框架不碰业务-持久化接口与组合根.md) | 分层与依赖倒置 | `ILocalizationPersistence` 等三接口、Game 实现、`HotfixLauncher` 注入、释放顺序 |
| [07 · 踩坑与验证：红绿测试、设备裁剪与 Stopwatch](07-踩坑与验证-红绿测试-设备裁剪与Stopwatch.md) | 测试与真机经验 | 62 条断言、红灯注入、IL2CPP 裁剪、MuMu 设备探针、基准陷阱 |

## 使用建议

- **学习路线**：01（为什么要换）→ 02（protobuf 原理）→ 03/04（文件格式与防坏档）→ 05（异步保存并发）→ 06（分层设计）→ 07（测试与踩坑）。
- **先做题再对答案**：答错就回到对应小节重读。
- **边读边对照代码**：`SaveFileStore` / `SaveService` / `SaveBinding` / `SaveModule` 都是短文件，可直接打开对照。
- **想动手**：看第 7 篇的"隔离临时目录 + 菜单探针 + 结果文件"测试套路，不要直接污染真实 `LocalData`。

## 术语约定（贯穿全篇）

- **DTO**：数据传送对象，由 `Protobuf/Proto/LocalData/*.proto` 生成的 `Hotfix.Game.LocalData` 类（如 `PlayerSave`、`InventorySave`）。
- **运行时 Model**：游戏逻辑直接使用的对象（如 `PlayerModel`、`InventoryModel`），与 DTO 分离，通过 `SaveBinding` 组合。
- **存档键（Key）**：字符串常量 `SaveKeys.Language/Sound/RedDot/Player/Inventory`，直接作为文件名（`<Key>.data`）。
- **提交序号（write sequence）**：`SaveService` 为每次写盘分配的递增编号，用于丢弃旧快照的迟到写盘。
- **排水（drain）**：模块销毁/重启时等待在途异步写盘结束，防止旧生命周期写回新生命周期。

## 相关文档

- 设计文档：`.claude/plans/2026-12-13-protobuf-save-migration-design.md`
- 实施计划：`.claude/plans/2026-12-13-protobuf-save-migration-plan.md`
- 模块契约：`Unity/Assets/Scripts/Hotfix/Framework/Save/README.md`
- 协议导出：`Protobuf/README.md`、`Tools/ProtoExport/README.md`
- 延伸阅读 · [真机脚本探针](../真机脚本探针/README.md) · [IL2CPP 与 HybridCLR](../IL2CPP与HybridCLR/README.md)
