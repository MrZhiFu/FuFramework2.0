# 02 · protobuf 是什么：线格式与兼容规则

> 本篇范围：protobuf 为什么小、`tag` 与 `varint` 怎么编码、proto3 默认值为什么"不写出来"、字段编号为什么是演进的生命线，以及本项目的生成链是怎么走的。

---

## 一、What：protobuf 是"schema + 二进制线格式"

一个 `.proto` 文件同时描述两件事：

1. **数据结构**：消息叫什么、有哪些字段、字段编号、类型。
2. **编码规则**：这些字段怎么变成字节。

本项目本地存档的 DTO 放在 `Protobuf/Proto/LocalData/`，例如 `Inventory.proto`：

```proto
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

生成的 C# 类在 `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/`，命名空间 `Hotfix.Game.LocalData`，属性带 `[ProtoContract]` / `[ProtoMember(n)]`：

```csharp
[ProtoContract]
public sealed class ItemSave
{
    [ProtoMember(1)]
    public int ItemId { get; set; }

    [ProtoMember(2)]
    public int Count { get; set; }

    [ProtoMember(3)]
    public int Level { get; set; }
}
```

---

## 二、Why：为什么它比 JSON 小、比 JSON 稳

### 2.1 二进制里只写"编号 + 值"，不写字段名

JSON 每次都要写 `"ItemId":10001`；protobuf 只写 `字段 1 + 值`。

对 `ItemSave { ItemId = 1, Count = 1, Level = 0 }`，protobuf 的字节是：

```
08 01 10 01
```

拆开看：

| 字节 | 含义 |
|---|---|
| `08` | 字段编号 1（`ItemId`），wire type 0（varint）→ `(1 << 3) | 0 = 8` |
| `01` | 值 1 |
| `10` | 字段编号 2（`Count`），wire type 0 → `(2 << 3) | 0 = 16 = 0x10` |
| `01` | 值 1 |

注意：**`Level = 0` 整个字段消失了**——proto3 的标量默认值（`0`、`false`、`""`、空列表）不编码。这就是为什么同样三个字段只要 4 个字节。

### 2.2 varint 与 wire type

- `int32/int64/bool/enum` 等用 **varint** 编码：数值越小占字节越少（小数字 1 字节，大数字多字节）。
- `string/bytes` 是"长度 + 字节"（wire type 2）。
- `repeated` 字段通常把多个元素连续编码，元素之间没有额外的括号字符。
- 字段的 **tag** = `(字段编号 << 3) | wire type`，所以解析器只看 tag 就知道"这是第几号字段、后面跟什么格式"。

### 2.3 为什么字段编号是"生命线"

protobuf 二进制里**不保存字段名**，只有编号。因此兼容规则围绕编号：

| 操作 | 是否兼容 | 说明 |
|---|---|---|
| 新增字段（用新编号） | ✅ | 旧档没有该字段，读出默认值 |
| 删除字段（编号不复用） | ✅ | 旧档里该字段被忽略 |
| 改字段类型为不兼容类型 | ❌ | 解析可能失败或语义错 |
| 复用已删除字段的编号 | ❌ | 旧档数据会被误读成新字段 |
| 改字段名 | 二进制兼容 | 但会改变生成的 C# 属性名，属于代码层破坏性改动 |

**本项目采用的策略**：proto3 自动兼容 + 并行字段（需要"改字段"时新增编号、保留旧编号不再使用）；**不做迁移链**，格式版本不匹配直接按损坏处理（当前只此一版，无历史包袱）。

### 2.4 空消息也是合法的

proto3 中所有字段为默认值时，序列化结果是 **0 字节**。

例如 `LanguageSave { Language = "" }` 序列化后是空数组，文件头 `payloadLength = 0`。所以：

- `ProtobufSaveSerializer.Deserialize<T>` 遇到空载荷返回 `new T()`，而不是报错；
- `SaveFileStore` 的读取校验允许 `payloadLength == 0`（只要 CRC 与长度匹配）。

> 这条容易踩坑：不要把"空载荷"当成损坏。

---

## 三、How：项目里的生成与使用链路

### 3.1 协议目录与导出

```
Protobuf/Proto/LocalData/*.proto
    │  Protobuf/Proto2CsExport-LocalData.bat
    ▼
Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/*.cs
    命名空间 Hotfix.Game.LocalData
```

网络协议独立放在 `Protobuf/Proto/Network/`，输出到 `Game/AutoGen/Proto/Network/`（命名空间 `Hotfix.Game.Proto` 不变）。两者平级，避免网络导出器递归扫描时把存档协议一起生成。

**纯 DTO 不产生消息号**：`MessageIdsGenerator.HasAnyMessage` 判断输入里没有 `Req*/Rsp*/Notify*` 消息时不生成 `MessageIds.gen.cs`；`MessageIds.gen.cs` 固定在 `AutoGen/MessageIds/`。

### 3.2 序列化入口

`ProtobufSaveSerializer` 是唯一 `ISaveSerializer` 实现：

```csharp
public byte[] Serialize(object value)
{
    if (value == null) return Array.Empty<byte>();
    using var stream = new MemoryStream();
    Serializer.NonGeneric.Serialize(stream, value); // 按运行时类型，不是 object
    return stream.ToArray();
}

public T Deserialize<T>(byte[] payload) where T : class, new()
{
    if (payload == null || payload.Length == 0) return new T();
    using var stream = new MemoryStream(payload);
    return Serializer.Deserialize<T>(stream);
}
```

关键点：**必须按运行时类型序列化**（`NonGeneric.Serialize` 内部取 `value.GetType()`）。如果写成 `Serializer.Serialize<object>(stream, value)`，protobuf-net 会按 `object` 契约去序列化，字段全部丢失。

---

## 四、自测（随学随考）

### 题目

1. `ItemSave { ItemId = 1, Count = 1, Level = 0 }` 的 protobuf 字节是什么？为什么只有 4 字节？
2. 字段编号在兼容性上为什么比字段名重要？
3. 删除字段后为什么不能把它的编号给新字段用？
4. `LanguageSave { Language = "" }` 序列化后是空数组，读取时会被判成损坏吗？为什么？
5. `ProtobufSaveSerializer.Serialize` 为什么用 `Serializer.NonGeneric.Serialize` 而不是泛型 `Serialize<object>`？
6. 存档协议为什么不生成 `MessageIds.gen.cs`？

### 答案

1. `08 01 10 01`。字段 1（tag `(1<<3)|0=0x08`）值 1；字段 2（tag `(2<<3)|0=0x10`）值 1；`Level=0` 是 proto3 默认值，不编码。
2. 二进制里只存字段编号，不存字段名；解析时靠编号找字段。字段名改了只影响生成的 C# 属性名，编号改了/复用就破坏二进制兼容。
3. 旧档里该编号仍可能存着旧值；新字段复用同一编号会把旧数据误读成新字段，产生错误数据。
4. 不会。proto3 默认值全省略，空消息合法序列化为 0 字节；`Deserialize` 对空载荷返回新实例，文件头校验只要求长度与 CRC 匹配。
5. `Serialize<object>` 会按 `object` 类型契约序列化，字段全丢；`NonGeneric` 内部按运行时实际类型序列化，才能写出 DTO 字段。
6. 导出器的 `HasAnyMessage` 发现输入里没有 `Req*/Rsp*/Notify*` 协议消息时跳过 MessageIds 生成——纯 DTO 不占消息号，也不进注册表。
