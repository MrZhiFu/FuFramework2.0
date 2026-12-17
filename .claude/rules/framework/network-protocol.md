---
paths:
  - "{Protobuf/**,**/Network/**,Tools/ProtoExport/**}"
---

# 网络协议

## proto 文件格式约定

- **分区横幅**：文件按「共享定义 → 请求/响应（Req/Rsp）→ 服务器推送（Notify）」三大区块组织，区块间用 `// ====...====` 包裹标题。单一区块的文件不加大横幅。
- **Req/Rsp 成对紧邻**放置。
- **大括号统一换行 `{`**（与 C# 规范一致）；空消息体写 `message ReqXxx {}`。
- 注释：message/enum 上方 `//` 说明 + 字段行尾 `//` 注释列对齐。
- **文件名不带 `_模块号` 后缀**（`User.proto` 而非 `User_1.proto`）；模块号由文件内 `option module = N;` 声明。

## 消息 ID（显式锚定）

```
ID = (module << 16) + opcode
```

- **每条消息体内必须写 `option opcode = N;`**，范围 [10, 65535]。缺失或越界 → 导出中止。
- **非消息 DTO（PlayerInfo/BagItem 等）禁止标注 opcode**。
- 隐式顺序分配已删除——**删/插消息不再导致后续 ID 漂移**。
- 消息角色**按名字前缀判定**：`Req*` / `Rsp*` / `Notify*`。Req 与 Rsp 各自独立占 opcode（配对靠 UniqueId 侧信道）。
- 导出器生成 `MessageIds.gen.cs`（`MessageIds.<模块>.<消息>` 常量），特性写 `[MessageId(MessageIds.User.ReqUserLogin)]`。
- **改 ID 数值 = 破坏线上兼容**。速查表 `Protobuf/MessageIds.md` 自动生成。

## 导出流程

网络协议源文件位于 `Protobuf/Proto/Network/`（存档协议在 `Protobuf/Proto/LocalData/`，由 `Proto2CsExport-LocalData.bat` 单独导出，不生成服务端代码，也不进注册表）。

```bash
# 改了 ProtoExport 源码 → 必须先构建（bat 跑的是 bin 里的旧 dll）
dotnet build Tools/ProtoExport
# 导出（必须带 ci 参数，无参会在结尾 pause 挂起）
cd Protobuf && ./Proto2CsExport-All.bat ci
```

- **顺序不可颠倒**：注册表生成器扫描的是**导出后的 C#**（`Game/AutoGen/Proto/Network/*.cs`），不是 `.proto`——先跑注册表只扫到旧 C#，产出错误映射。`Proto2CsExport-All.bat` 已按正确顺序串行（客户端 → 服务端 → 注册表，任一失败即中止），单跑脚本时保持这个顺序。
- **`.cs.meta` 会被删**：`ProtoExport` 重写输出目录时不写 `.meta`。跑完脚本必须回 Unity 触发重新导入（自动重建 `.meta`），`.cs` 与 `.cs.meta` 一并提交，缺 meta 会产生孤儿资源警告。
- **目录依赖**：`Proto2CsExport_Client/Server.bat` 用相对路径 `cd ../Tools/ProtoExport/...` 定位工具，必须在 `Protobuf/` 目录下运行（双击即可）；`Proto2CsExport-All.bat` 与 `gen-proto-registry.*` 用脚本自身路径定位，任意目录可跑。
- **三样产出物一并提交**：客户端 C#（`Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/*.cs`）、服务端 C#（`Server/FuFramework.Proto/Proto/`）、注册表（`Unity/Assets/Scripts/Hotfix/Game/AutoGen/Network/MessageRegistry.gen.cs`，`Hotfix.Game.Network` 命名空间，实现 `IMessageRegistryProvider`，由 `HotfixLauncher` 注入 `NetworkModule.SetRegistryProvider`）。CI 在跑完 `Proto2CsExport-All.bat ci` 后 `git diff --exit-code <产出物>` 可捕获「改了 proto 忘跑生成」。

导出后确认推送注册表：`FuFramework/网络/重新生成推送注册表`；守卫会在编译时比对业务 `[NotifyMessageHandler]` 声明与生成物，不一致即 LogError。

## 推送处理器

```csharp
// 构造参数：消息类型 + 处理方法名；Priority 是可写属性（数字小者先，默认 0）
[NotifyMessageHandler(typeof(NotifyBagInfoChanged), nameof(OnNotifyBagInfoChanged), Priority = 0)]
internal void OnNotifyBagInfoChanged(NotifyBagInfoChanged msg) { }
```

- 处理方法**必须是 `internal` 或 `public`**——`private`/`protected` 会让生成脚本报错并中止。
- 方法名用 `On` 前缀。
- 生成器要求宿主可达（继承 `Singleton<T>` 或有 `static Instance`）。
- **声明即生效**——无需手动 Register。手动 `Register()` 已删除，勿恢复。

## 网络模块（单频道门面）

- `NetworkModule` **直接持有唯一连接**。频道字典、频道名字、`GetNetworkChannel` 整套已拆（GameFramework 遗产），**勿加回**。
- 业务侧只写 `ModuleManager.GetModule<NetworkModule>().CallAsync(req, token)` / `.Send(x)`。
- TCP/WS 由编译宏在 `CreateChannel` 内决定（WebGL → WebSocket），与业务无关。
- **换线由服务器决定**。未来加多连接时封装在 `NetworkModule` 内部，不要把选线决策摊回业务调用点。
- 消息契约接口在 `Interface/`：`IRequestMessage(+泛型)`、`IResponseMessage`、`INotifyMessage`、`IHeartBeatMessage`。**只有真多态才配接口**。
- 推送派发阀门：`SuspendNotifyDispatch` / `ResumeNotifyDispatch` / `ClearNotifyBuffer`——登录/重连在"基线建立前挂起、拉取全量后恢复"时调用。

## Web Pb 错误信封契约（实测确认，代码里看不出来）

1. 服务端协议层错误返回 **`HTTP 200 + application/json`** 信封 `{"code":...,"message":...,"data":null}`——HTTP 状态码不可靠。
2. **成功响应的 Content-Type 头也误标为含 json**，但正文是 protobuf。只看头会把正常 protobuf 误杀。
3. 判别**只凭正文**：首非空白字节为 `{` + `JObject.Parse` 解析出 `code`/`message` 字段才算信封。不要用强类型 DTO 整体反序列化（错误信封的 `data` 是 string/null，结构化解析会失败；且任意 `{}` 都能解析成对象，必须校验 `code`/`message` 字段存在）。

## 已知坑

- `Tools/ProtoExport/MessageHelper.cs` 的 `MessagePattern` 曾用 `([^}]+)` 导致空消息体 `{}` 被**静默跳过**（不导出、不报错）。已修为 `([^}]*)`。若"消息没进注册表"重现，先查这条正则。
- `NotifyRegistryGuard`（Editor 编译期守卫）与 `gen-proto-registry.py` **各自维护同款「声明正则 + 去注释状态机」**——改一处必须同步另一处，两边口径必须一致（守卫去注释保留字符串内容，只剥 `//` 与 `/* */`，与生成器相同）。2026-12-05 守卫移植时漏了属性调用的右括号 `\)`，导致全部声明匹配失败、误报「多余绑定」；新增/修改正则后必须用真实 `[NotifyMessageHandler]` 声明跑一次菜单「网络/校验推送注册表一致性」确认「一致」。

## 心跳

- 状态机：`Network/State/HeartBeatState.cs`（`UpdateByRealTime` 用墙钟推进，后台回前台立即补发体检）。
- 频道侧：`Network/Channel/NetworkChannelBase.HeartBeat.cs`。
- 请求构造：`Network/MessageBase/IHeartBeatReqCreator.cs`；消息接口 `Interface/IHeartBeatMessage.cs`；心跳判定走接口而非枚举。
