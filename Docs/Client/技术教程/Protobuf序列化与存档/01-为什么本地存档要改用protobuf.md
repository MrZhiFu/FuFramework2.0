# 01 · 为什么本地存档要改用 protobuf（旧方案与新方案）

> 本篇范围：旧存储到底存了什么、为什么 1000 件背包后不够用、新方案长什么样，以及本次实测的体积与耗时对比。先建立动机，后面的篇目再拆原理和实现。

---

## 一、What：两代存档方案

### 1.1 旧方案：GMD 二进制字典里装 JSON 字符串

旧链路是「`BaseSerializerModel` + `StorageModule`」：

- 每个要存档的 Model 继承 `BaseSerializerModel`，在 `OnDispose` 时用 **Newtonsoft.Json** `JsonConvert.SerializeObject(this)` 序列化成 JSON 字符串。
- 字符串塞进 `StorageModule` 的 `Data` 字典（`SortedDictionary<string, string>`）里。
- `Data.Serialize` 用 `BinaryWriter` 写出 `GMD` 头 + 二进制键值，再整体 AES / 原子写盘。

所以它**不是纯 JSON 文件**，而是「二进制 KV 文件里，每个值是一段 JSON 文本」。问题在于：Model 的字段全靠反射扫 public 属性——没有字段编号、没有 schema，JSON 文本还带键名、引号、括号。

### 1.2 新方案：一个键一个 protobuf `.data`

新链路是「`SaveModule` + `SaveService` + `SaveFileStore` + `SaveBinding`」：

```
运行时 Model（PlayerModel / InventoryModel）
    │  SaveBinding<TModel, TDto> 组合
    ▼
DTO（Hotfix.Game.LocalData：PlayerSave / InventorySave / ItemSave …）
    │  ProtobufSaveSerializer（protobuf-net）
    ▼
SaveService（脏标记、版本号、写盘序号、异步/同步写盘）
    │
    ▼
SaveFileStore（14 字节头 + CRC32 + 可选 AES + 原子写 + .bak / .corrupt）
    │
    ▼
Application.persistentDataPath/LocalData/<Key>.data
```

存档键就是文件名：`Language.data`、`Sound.data`、`RedDot.data`、`Player.data`、`Inventory.data`。

---

## 二、Why：为什么 JSON 方案不够用了

### 2.1 1000 件背包时，JSON 的体积与解析成本被放大

JSON 每存一个 `ItemSave` 都要重复写键名：

```json
{"ItemId":10001,"Count":2,"Level":1}
```

protobuf 只写「字段编号 + 值」，没有键名。下面是对 **1000 件物品的 `InventorySave`**（`Capacity=200`，`ItemId=10000+i`、`Count=i+1`、`Level=i%10`）的实测：

| 指标 | protobuf-net | Newtonsoft JSON | 对比 |
|---|---:|---:|---:|
| 序列化字节数 | 9,676 B | 38,919 B | 约 **1/4** |
| Editor 序列化单次 | 0.944 ms | 2.119 ms | 约快 2.2× |
| Editor 反序列化单次 | 3.028 ms | 3.384 ms | 快约 11%（接近） |
| MuMu 序列化单次 | 61.34 ms | 96.99 ms | 约快 1.6× |
| MuMu 反序列化单次 | 89.03 ms | 178.82 ms | 约快 2.0× |

> ⚠️ 测试口径：只测"序列化载荷这一层"，不含磁盘 IO / CRC / AES（两边也不等价）；Editor 是 Mono JIT，MuMu 是 IL2CPP + HybridCLR 解释执行，**绝对值不能当真机基准，只看方向**。旧方案 JSON 反序列化用 `PopulateObject`（填已有对象），测试用 `DeserializeObject<DTO>`（新建对象），数字是近似值。

### 2.2 更深层的原因：存档需要"可演进的 schema"

- JSON 的字段靠**名字**对应；字段改名/类型改了，读旧档就可能悄悄变成默认值或抛错。
- protobuf 靠**字段编号**对应；新增字段用新编号、旧档缺字段自动取默认值、删字段留"弃用编号不复用"，兼容规则明确。
- 多个端点（客户端/服务端）共用 `.proto` 时，可以走同一套导出器生成代码。

### 2.3 为什么最终选择 protobuf-net 而不是别的

- 项目已有 `ProtoBuffer.Runtime`（protobuf-net）依赖，网络协议也用它——不引入新库。
- 支持 `[ProtoContract]` / `[ProtoMember(n)]`，可以直接由 `.proto` 导出生成，也可以用运行时反射模式（本项目用 `Serializer.NonGeneric.Serialize`）。
- 与 MemoryPack / ZString 等对比后，protobuf 的"schema 可演进 + 体积/性能"更符合"未来 1000 件背包 + 长期维护"的诉求。

---

## 三、How：迁移后哪些东西变了

| 旧 | 新 |
|---|---|
| `BaseSerializerModel` 继承式持久化 | `SaveBinding<TModel, TDto>` 组合式（不继承） |
| `StorageModule` 键值存储（`GMD` 文件） | `SaveModule` + `SaveService` + `SaveFileStore`（每键 `.data`） |
| JSON 字符串 | protobuf DTO 二进制载荷 |
| 一个文件装多个键 | 一个键一个文件（可部分加载、互不牵连） |
| 损坏后靠异常/半残值处理 | `ELoadStatus` 四态 + `.bak` 回退 + `.corrupt` 隔离 |
| 无字段版本 | 14 字节头带 `formatVersion`（当前 1，不做迁移链） |

**不迁移旧档**：旧 `GameData` 数据没有生产存量，按格式重置处理。旧目录可直接清理。

---

## 四、自测（随学随考）

### 题目

1. 旧方案的文件是"纯 JSON 文件"吗？它实际长什么样？
2. 1000 件物品的 `InventorySave`，protobuf 与 JSON 的字节数大约差多少倍？为什么？
3. JSON 体积小不是唯一原因——说说 schema 可演进体现在哪两点。
4. 新方案的存档文件放在哪个目录、文件名是什么规则？
5. 迁移后运行时 Model 还要继承某个"可序列化基类"吗？靠什么接入存档？

### 答案

1. 不是。旧方案是 `GMD` 头 + `BinaryWriter` 键值字典；`BaseSerializerModel` 把每个 Model 序列化成 JSON 字符串塞进字典的值，再整体落盘。
2. 约 1/4（9,676 B vs 38,919 B）。因为 JSON 每个字段都要重复写键名、引号和括号，protobuf 只写字段编号（tag）+ 紧凑编码的值。
3. ① 靠字段编号而不是字段名对应，增删字段有明确兼容规则（新字段取默认值、编号不复用）；② 协议由 `.proto` 生成强类型 DTO，修改 schema 可走构建流程统一生成，而不是靠运行时反射扫 public 属性。
4. `Application.persistentDataPath/LocalData/<Key>.data`；键是 `SaveKeys.Language/Sound/RedDot/Player/Inventory`。
5. 不需要，删除了 `BaseSerializerModel`。Model 继续继承 `BaseModel`，在构造时创建 `SaveBinding<TModel, TDto>` 组合接入加载/标脏/落盘。
