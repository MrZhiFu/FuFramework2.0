# ProtoExport 协议导出工具

**自研的 `.proto` → C# 代码生成器**（.NET 8 控制台程序）。它**不依赖 `protoc`**：直接读取并
解析 `.proto` 文本，按模式生成客户端 / 服务端 C#。

- **谁调用它**：`Protobuf/Proto2CsExport_Client/Server.{bat,sh}`（`dotnet ProtoExport.dll …`）；一键入口 `Protobuf/Proto2CsExport-All.bat`（末尾加 `ci` 免 pause）。用法见 `Protobuf/README.md`。
- **本目录没有构建依赖**：它只被上面的脚本/IDE 调用，**不被 Unity 工程引用**。

---

## 1. 命令行参数

| 参数 | 必填 | 说明 |
|---|---|---|
| `--mode` | ✅ | 生成模式：`Server` / `Unity`（大小写不敏感） |
| `--inputPath` | ✅ | `.proto` 所在目录（递归扫描 `*.proto`），如 `Protobuf/Proto/Network`（存档协议为 `Protobuf/Proto/LocalData`） |
| `--outputPath` | ✅ | 代码输出目录；**每次执行会先整个删除再重建**（见 §3） |
| `--namespaceName` | ✅ | 生成代码的命名空间 |
| `--isGenerateErrorCode` | 否（默认 `true`） | 是否生成错误码 |

示例：

```bat
dotnet ProtoExport.dll --mode unity --inputPath ./Protobuf/Proto/Network --outputPath ./Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network --namespaceName Hotfix.Game.Proto --isGenerateErrorCode true
```

## 2. 模式与生成器

解析出 `ModeType` 后，`ProtoBufMessageHandler` 通过 `[Mode(...)]` 特性在程序集内选出对应的
`IProtoGenerateHelper` 实现：

| 模式 | 生成器 | 产出 |
|---|---|---|
| `Unity` | `ProtoBuffUnityHelper` | 客户端 C#（消息类 `… : MessageObject, IRequestMessage/IResponseMessage/INotifyMessage`，类上带 `[MessageId(消息ID)]`） |
| `Server` | `ProtoBuffServerHelper` | 服务端 C# |

> 选实现用 `GetTypes` + `Activator.CreateInstance` 反射 —— 这是**构建期工具**，不属于运行时热更代码，**不受项目铁律 4（运行时禁反射）约束**。

每个生成器实现 `IProtoGenerateHelper`：

```csharp
void Run(MessageInfoList info, string outputPath, string namespaceName = "FuFramework.Proto");  // 逐个 proto 生成
void Post(List<MessageInfoList> operationCodeInfo, string launcherOptionsOutputPath, string protoInputPath, string outputPath, string namespaceName);  // 全部生成后的后处理（全局唯一性校验 + MessageIds 生成）
```

## 3. 消息 ID 规则

`MessageHelper` 用正则提取每个 proto 的 `option module = N;`（须在 `short` 范围内），
消息号（opcode）由每条消息**显式锚定**（2026-10-25 起，不再按声明顺序隐式分配）：

```
消息ID = (module << 16) + opcode        // opcode 由消息体内 option opcode = N; 显式声明
```

位宽语义：`module` 占 int **高 16 位**、`opcode` 占**低 16 位**（取值 ≤ 65535 恰是低位空间）——
一个 32 位整数劈两半拼合，同时编码“业务域(module)”与“域内命令(opcode)”；
module 在 short 正域、opcode ∈ [10,65535] 时 `(module, opcode) ↔ ID` 一一对应，无碰撞。

规则：

- 每条 Req/Rsp/Notify 消息体内必须写 `option opcode = N;`（取值 [10, 65535]），缺失或越界**导出报错中止**；
- 非消息 DTO（如 `PlayerInfo`）**禁止**标注 option opcode（不占消息号），标注即报错；
- 解析阶段校验 opcode 范围与同文件重复；`Post()` 阶段校验模块号/模块名跨文件重复与 `(module, opcode)` 跨文件冲突，违反均报错中止；
- 导出物额外生成 `MessageIds.gen.cs`（`MessageModule` 枚举 + 语义常量，行尾注释带数值）与
  `Protobuf/MessageIds.md` 抓包速查表——均勿手改。

例：`User.proto`（`option module = 300;`）的 `ReqUserLogin`（`option opcode = 10;`）→ `(300 << 16) + 10 = 19660810`，
生成常量 `MessageIds.User.ReqUserLogin`，消息特性写作 `[MessageId(MessageIds.User.ReqUserLogin)]`。

## 4. 关键行为（使用前必读）

`ProtoBufMessageHandler.Start()` 开头会在输出目录存在时**整个删除该目录再重建**：

```csharp
if (outputDirectoryInfo.Exists) outputDirectoryInfo.Delete(true);
outputDirectoryInfo.Create();
```

因此**每次导出都会删掉输出目录里的 Unity `.meta` 文件**（工具不认识它们）。
故标准流程是：**导出 → 回 Unity 触发重导入（重建 `.meta`）→ 再提交 `.cs` 与 `.cs.meta`**。

## 5. 源码结构

| 文件 | 职责 |
|---|---|
| `Program.cs` | 入口：解析参数 → 解析模式 → 调用 `ProtoBufMessageHandler.Start` |
| `LauncherOptions.cs` | 命令行参数定义（基于 `CommandLine` 库） |
| `ModeType.cs` / `ModeAttribute.cs` | 模式枚举与用于挑选生成器的 `[Mode(...)]` 特性 |
| `ProtoBufMessageHandler.cs` | 主流程：删建输出目录 → 选生成器 → 遍历 proto 生成 → `Post` |
| `MessageHelper.cs` | `.proto` 文本解析：`package` / `option module` / 枚举 / 消息 / 注释 / opcode 解析与校验 |
| `MessageInfo.cs` | 解析结果模型（`MessageInfoList` / `MessageInfo` 等） |
| `MessageIdsGenerator.cs` | `(module, opcode)` 全局唯一性校验与 `MessageIds.gen.cs` / `MessageIds.md` 生成 |
| `IProtoGenerateHelper.cs` | 生成器接口（`Run` / `Post`） |
| `ProtoBuffUnityHelper.cs` / `ProtoBuffServerHelper.cs` | 两个模式的生成实现 |
| `Utility.cs` | 字符串等辅助 |

## 6. 构建与运行

```bat
:: 命令行直接构建 / 运行
dotnet build ProtoExport.csproj
dotnet run   --project ProtoExport.csproj -- --mode unity …

:: IDE 调试：Properties/launchSettings.json 预置了两个启动配置
::   ProtoServerToolsApp / ProtoUnityToolsApp（参数与 .bat 脚本一致）
```

- `ProtoExport.sln`：IDE（VS / Rider）解决方案文件。
- `Dockerfile`：容器化运行用（构建上下文 = 本目录，`docker build Tools/ProtoExport`）。
- 构建产物 `bin/`、`obj/` 不入库（见 `.gitignore`）。

## 7. 扩展：新增一种生成模式

1. 在 `ModeType` 增加一个成员；
2. 新建类实现 `IProtoGenerateHelper`，并用 `[Mode(ModeType.你新增的模式)]` 标注；
3. 在 `ProtoBufMessageHandler.Start` 中处理该模式——当前 `Server` / `Unity` 调用形态一致（均以 `--namespaceName` 作命名空间），**共用同一行 `Run(...)`**；若新模式需要不同的入参（例如以文件名作命名空间），在此处加回 `switch` 分支即可。

> 历史：曾支持 `TypeScript` 模式，因本仓库未使用而**已剥离**（生成器、枚举成员、主流程分支、IDE 启动配置均已移除）。
