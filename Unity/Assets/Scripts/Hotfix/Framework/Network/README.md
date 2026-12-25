# FuFramework Network Module

## 1. 简介

FuFramework Network 模块是游戏框架的网络通信系统，提供完整的客户端-服务器通信能力。该模块采用分层架构设计，支持 TCP 和 WebSocket 两种传输协议，内置包序列化/反序列化管线、心跳机制、RPC 调用、消息压缩等功能。消息处理使用**生成期静态注册表**（无运行时反射），支持请求-响应、服务器推送和心跳四种消息模式。

## 2. 核心特性

- **多协议支持**：TCP、WebSocket（可扩展 KCP、UDP）
- **分层架构**：频道层 → 辅助器层 → 套接字层，职责清晰
- **特性声明 + 生成期注册**：`[MessageId]` / `[NotifyMessageHandler]` 仅作为声明，注册数据由生成期扫描源码产出的静态表提供（proto 变更后运行一键脚本 `Protobuf/Proto2CsExport-All.bat`；仅新增处理器时运行 `Protobuf/gen-proto-registry.bat`）
- **编解码静态化 + 显式外部装配**：信封读写（序列化/解析/压缩）内置于 `NetworkChannelHelper`（无状态静态类，解析结果以 `PacketHeader` 结构显式传递；原 6 个包处理器类已删，`Handler/` 目录退役）；跨层对象（如游戏侧心跳请求创建器）须通过 `RegisterExtPacketHandler` 显式注册
- **四种消息模式**：请求-响应（Request/Response）、服务器推送（Notify）、心跳（HeartBeat）
- **包处理管线**：包头处理 → 包体处理 → 压缩/解压 → 心跳检测
- **异步 RPC**：基于 `UniTask` 的异步 RPC 调用，支持超时机制
- **断线重连**：可配置的重连策略
- **IPv4/IPv6**：支持双栈网络

## 3. 核心概念

### 3.1 网络分层架构

```
┌─────────────────────────────────────────────────────────────┐
│                     NetworkModule                            │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  NetworkChannelBase (网络频道)                       │   │
│  │  - 连接管理、发送/接收调度                            │   │
│  │  - 心跳状态管理                                      │   │
│  │  - RPC 状态管理                                      │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  NetworkChannelHelper (频道辅助器)                    │   │
│  │  - 包头/包体序列化与反序列化                          │   │
│  │  - 消息压缩/解压                                     │   │
│  │  - 心跳包构建与识别                                   │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  INetworkSocket (网络套接字)                        │   │
│  │  - TCP (System.Net.Sockets)                         │   │
│  │  - WebSocket                                        │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
```

### 3.2 消息模式

```
IRequestMessage   → 发送请求 → 等待 IResponseMessage（RPC）
IResponseMessage  → 响应请求（含 ErrorCode）
INotifyMessage    → 服务器主动推送（无响应）
IHeartBeatMessage → 心跳消息
```

### 3.3 包处理管线

```
发送: 消息对象 → 序列化包体 → 压缩 → 添加包头 → 发送
接收: 接收数据 → 解析包头 → 解压 → 反序列化包体 → 消息对象
```

### 3.4 双通道分层：账号登录走 HTTP，游戏业务走 TCP

客户端与服务器之间有两条通道，各承载性质不同的工作：

| | 账号登录（`WinLogin`） | 游戏业务（`WinPlayerList` 之后） |
|---|---|---|
| 通道 | HTTP（`ModuleManager.GetModule<WebModule>().PostAsync<T>`） | TCP/WS 长连接（`NetworkModule`） |
| 性质 | 一次性、无状态、低频 | 持续、有状态、高频 |
| 产物 | token + 角色列表 | 数据基线 + 增量推送 |

服务器对应两个独立应用（故障域与扩缩容分离，见 `Server/FuFramework.Apps/`）：

- `Account`（HTTP）：`ReqUserLoginHttpHandler.OnUserLogin(ReqUserLogin)` —— 处理器**无连接参数**，无状态，扩容 = 加机器；
- `Player`（TCP）：`PlayerComponentAgent.OnPlayerLogin(INetworkChannel workChannel, ReqPlayerLogin reqLogin)` —— 处理器**携带频道**，连接即会话。

```
WinLogin（HTTP）:      账号+密码 → token → 角色列表 → WinPlayerList
WinPlayerList（TCP）:  选角色 → CreateChannel → SuspendNotifyDispatch（挂阀门）
                       → CallAsync(ReqPlayerLogin) → 校验 ErrorCode 和 PlayerInfo → 建立全量基线 → ResumeNotifyDispatch（回放缓冲）→ WinMain
```

为什么登录不用 TCP：登录洪峰不该挤占游戏服的会话内存（无状态服务加机器即可扩容）；HTTPS 传密码是行业标准；登录服重启不影响在线玩家。一句话：**HTTP 管"你是谁"，TCP 管"你在游戏里发生了什么"**。
TCP 和 WebSocket 的普通推送由初登和重连共用的 `GameSessionFlow.LoginFlowAsync` 管理派发阀门（`SuspendNotifyDispatch`/`ResumeNotifyDispatch`/`ClearNotifyBuffer`）。终止通知单独处理，见 4.8。ErrorCode 非零或 PlayerInfo 为空时保留旧玩家，清空挂起缓冲后恢复派发。初登留在选角界面提示重试，重连沿用失败处理。Code 表示玩家状态。

## 4. 核心类说明

### 4.1 NetworkModule

网络管理模块，继承自 `ModuleBase`，是网络系统的统一入口。**单频道模型**：模块直接持有唯一网络频道，业务侧通过 `CallAsync`/`Send` 门面收发消息，无需感知频道对象与频道名。

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| `Channel` | `INetworkChannel` | 当前网络频道（未创建时为 `null`） |

**核心方法：**

```csharp
// 频道生命周期（单频道模型：模块内唯一，传输由编译宏在创建时决定 TCP/WS）
INetworkChannel CreateChannel()
void DestroyChannel()
void Connect(Uri address)                              // 转发频道 Connect
void Close(ENetworkCloseReason reason = ENetworkCloseReason.Active)   // 转发频道 Close（可重连）

// 消息收发门面（业务侧日常入口，无需感知频道对象）
UniTask<TResponse> CallAsync<TResponse>(IRequestMessage<TResponse> msgObj, CancellationToken cancellationToken)   // RPC：Req→Resp 编译期配对（token 必传）
void Send<T>(T msgObj)                                                  // 单向：发完即忘
```

### 4.2 INetworkChannel

网络频道接口，定义连接管理和消息收发。

```csharp
public interface INetworkChannel
{
    INetworkSocket Socket { get; }
    bool Connected { get; }
    IHeartBeatReqCreator HeartBeatReqCreator { get; }              // 游戏侧实现，经生成物注册

    // 连接管理
    void Connect(Uri address);
    void Close(ENetworkCloseReason reason = ENetworkCloseReason.Active);
    void RegisterHeartBeatReqCreator(IHeartBeatReqCreator handler);
    void SetIgnoreLogNetworkIds(List<int> sendIds, List<int> receiveIds);  // 调试日志忽略列表

    // 消息发送
    void Send<T>(T msgObj) where T : MessageObject;                  // 单向消息（发完即忘）
    UniTask<TResponse> CallAsync<TResponse>(IRequestMessage<TResponse> msgObj, CancellationToken cancellationToken)
        where TResponse : MessageObject, IResponseMessage;
}
```

直接使用频道时，将旧调用 `channel.CallAsync(req)` 改为 `channel.CallAsync(req, token)`。自定义频道实现须同步更新签名，预编译调用方须重新编译。令牌由请求所属的窗口、会话或事务提供。预取消的调用不会入队，受理后取消会移除本次等待，无法撤回已排队或已发出的消息。

### 4.3 消息注册（生成期静态表，无运行时反射）

协议消息与消息处理方法的注册数据全部由生成脚本产出，不再于运行时扫描程序集 / 读取特性。

**方式一：协议消息 —— 类级别 `[MessageId(消息ID)]`**

```csharp
[ProtoContract]
[MessageId(6553610)]
public sealed class ReqBagInfo : MessageObject, IRequestMessage { }
```

生成脚本扫描 `Game/AutoGen/Proto/Network/*.cs`，产出 `Game/AutoGen/Network/MessageRegistry.gen.cs`（`Hotfix.Game.Network` 命名空间，实现 `IMessageRegistryProvider`）中的
`MessageIdRegistry.Register<ReqBagInfo>(6553610)`。

**方式二：用户处理方法 —— 方法级别 `[NotifyMessageHandler(typeof(消息类型), nameof(方法名))]`**

```csharp
public sealed class BagManager : Singleton<BagManager>   // 声明即生效：无需实现接口、无需手动注册
{
    [NotifyMessageHandler(typeof(NotifyBagInfoChanged), nameof(OnNotifyBagInfoChanged))]
    internal void OnNotifyBagInfoChanged(NotifyBagInfoChanged msg) { /* ... */ }
}
```

> 命名惯例：处理方法用 `On` 前缀（如 `OnNotifyBagInfoChanged`）——方法名表达**处理动作**，与消息类型名区分。
> **宿主契约**：所在类型必须继承 `Singleton<T>` 或提供 `static Instance`（生成器校验，不满足则中止生成）。
>
> **多宿主 & 优先级**：同一消息可被多个管理器各自监听；有模块间数据依赖时用 `Priority` 命名参数控制执行顺序（数字小者先，同优先级保持声明顺序）：
> `[NotifyMessageHandler(typeof(NotifyBagInfoChanged), nameof(OnX), Priority = 5)]`（默认 0）。改 `Priority` 后需重跑推送注册表（守卫比对键含优先级）。

生成脚本扫描 `Assets/Scripts/Hotfix/**/*.cs`，为每个方法产出**静态绑定委托**（直接捕获宿主实例）：

```csharp
NotifyMessageHandlerRegistry.BindNotify(typeof(NotifyBagInfoChanged),
    static msgObj => BagManager.Instance.OnNotifyBagInfoChanged((NotifyBagInfoChanged)msgObj));
```

绑定由 `HotfixLauncher` 经 `NetworkModule.SetRegistryProvider(new MessageRegistry())` 注入时（`RegisterAll`）一次性完成，**不查找方法、不使用任何反射**
（无 `GetMethods` / `IsDefined` / `GetCustomAttribute` / `CreateDelegate` / `MethodInfo.Invoke`）；
宿主实例在首次推送时才被触达（惰性）。

**推送派发阀门（基线未就绪窗口期）**

推送多为增量更新，依赖业务先建立数据基线（如登录后先 `CallAsync` 全量背包，之后的增量推送才有意义）。
若服务器在基线建立前就可能推送，用阀门保护：

```csharp
var networkModule = ModuleManager.GetModule<NetworkModule>();
networkModule.SuspendNotifyDispatch();                  // 连接后、拉取基线前：推送进缓冲队列（保持到达顺序）
var bag = await networkModule.CallAsync(new ReqBagInfo(), token);   // 建立基线（token 必传）
networkModule.ResumeNotifyDispatch();                   // 基线就绪：按序回放缓冲
networkModule.ClearNotifyBuffer();                      // 登出/切换账号：丢弃旧会话推送（防串号）
```

缓冲上限 1024 条（超出丢弃最旧并警告）；回放中可再次挂起（剩余留在队列）。
心跳回包不参与业务派发（is IHeartBeatMessage 接口判定，在派发前截流）。

> **可见性契约（重要）**：由于生成物直接调用该方法，`[NotifyMessageHandler]` 标注的方法
> **必须是 `internal` 或 `public`**（默认的 `private` 会导致生成脚本**报错并中止**，
> 报错信息会指出文件、行号与方法名）。方法参数类型必须与 `typeof(...)` 声明的消息类型一致。
> 生成物位于 Game 程序集（`Hotfix.Game.Network`），因此要绑定的宿主方法在 Game 程序集内 `internal` 即可；注册表调用框架侧注册设施（`MessageIdRegistry.Register` / `NotifyMessageHandlerRegistry.BindNotify` / `SortByPriority` / `NetworkChannelHelper.RegisterExtPacketHandler`）的 API 均为 public。

> **重要**：新增 / 删除协议消息、修改消息ID 后，运行**一键脚本**
> `Protobuf/Proto2CsExport-All.bat`（Windows；先导出 C# 再生成注册表）或 `Protobuf/Proto2CsExport_Client.sh + Proto2CsExport_Server.sh + gen-proto-registry.sh`（macOS/Linux）。
> 若只新增 `[NotifyMessageHandler]` 方法（未动 proto），跑 `Protobuf/gen-proto-registry.bat` 即可。
> 否则注册表与实际代码不一致（未绑定的推送消息会在运行时打警告日志并被丢弃）。

**信封读写与外部装配（`NetworkChannelHelper`）**

信封读写（包头序列化写入/解析、包体反序列化、压缩判定）为 helper 的**内置私有实现**——
历史上它们是 6 个可注册的"包处理器"类（`Handler/` 目录，反射扫描 `IPacketHandler` 起家），
经动词化重构后仍名存实亡，最终删除目录、逻辑并入 helper（未兑现的替换扩展缝一并移除）。
**心跳提供者不在框架内**：心跳消息是 Game 层的 proto 生成物，框架无法构造——
由生成物注册游戏侧 `HeartBeatReqCreatorImpl`（实现 `IHeartBeatReqCreator` 接口，编译期强制游戏侧实现）。
需要补充跨层对象时：

```csharp
// 1) 静态注册入口（静态类全局生效，建议启动期调用一次）
NetworkChannelHelper.RegisterExtPacketHandler(channel =>
{
    channel.RegisterHeartBeatReqCreator(new Hotfix.Game.Network.HeartBeatReqCreatorImpl());
});

```

### 4.4 消息基类

| 类 | 位置 | 说明 |
|------|------|------|
| `MessageObject` | `MessageBase/` | 消息基类（含 UniqueId） |
| `MessageHttpObject` | `MessageBase/` | HTTP 消息包装基类 |
| `IRequestMessage` | `Interface/` | 请求消息接口 |
| `IResponseMessage` | `Interface/` | 响应消息接口（含 ErrorCode） |
| `INotifyMessage` | `Interface/` | 服务器推送消息接口 |
| `IHeartBeatMessage` | `Interface/` | 心跳消息接口 |

### 4.5 核心内部类

| 内部类 | 说明 |
|------|------|
| `ConnectState` | 连接流程状态：携带 Socket 与用户自定义数据，供连接回调取回上下文 |
| `HeartBeatState` | 心跳状态管理：发送间隔、超时检测 |
| `SendState` | 发送状态管理：MemoryStream 缓冲 |
| `ReceiveState` | 接收状态管理：MemoryStream + 包解析 |
| `RpcState` | RPC 状态管理：等待回复字典 + 超时 |

### 4.6 包处理器

处理器为具体类（各自只有单一实现，接口已按「只保留真多态」原则缩减；推送宿主契约见 `NotifyMessageHandlerRegistry`（声明即生效））：

| 类 | 说明 |
|------|------|
| `IHeartBeatReqCreator` | 心跳请求构造器接口（构造由游戏侧 `HeartBeatReqCreatorImpl` 实现；经生成物注册） |

> 信封读写（包头序列化/解析、包体反序列化、压缩判定）已内置于 `NetworkChannelHelper`（原 6 个包处理器类已删）。

### 4.7 网络事件

| 事件类 | 说明 |
|------|------|
| `NetworkConnectedEventArgs` | 连接成功事件 |
| `NetworkClosedEventArgs` | 连接关闭事件 |
| `NetworkErrorEventArgs` | 网络错误事件 |
| `NetworkMissHeartBeatEventArgs` | 心跳丢失事件 |

### 4.8 断线自动重连（框架三件套）

| 件 | API | 说明 |
|---|---|---|
| 关闭原因 | `ENetworkCloseReason`（`Active`/`Lost`） | `Close(reason)` 贯通全调用点；`NetworkClosedEventArgs.CloseReason` 供订阅方区分主动登出与异常断线（决定是否重连） |
| 可等待拨号 | `ConnectAsync(address, cancellationToken)` | 创建频道 + 连接 + 等待结果；超时/失败以异常返回——替代"Connect 发完即忘 + 业务手写事件桥" |
| 退避重拨 | `ReconnectAsync(options, cancellationToken)` | `ReconnectOptions` 定目标地址与退避序列（默认 `{2,3,5,8,13}s`）；每轮销毁重建 + 拨号，耗尽抛 `TimeoutException` |

普通掉线时，`ReconnectManager` 检查频道引用和 `NetworkClosedEventArgs.IsCurrentConnection`。当前连接发生 Lost 且有有效玩家时，显示重连提示，执行 `ReconnectAsync` 和静默重登。重试耗尽后交由玩家选择。旧拨号失败或取消时只能销毁本次拨号的连接。

注册表重置后，`ReconnectManager.Initialize` 通过 `SetTerminalFilter` 注册对 `NotifyPrompt(Type=5)` 的判定。TCP 和 WebSocket 将已解析的顶号通知放入生命周期队列，主线程在随后到达的 Lost 之前派发，即使普通推送仍被挂起。仅合并等待派发中的重复通知，换连接后旧通知失效。

如果终止通知已排队，随后发生异常断线，频道先摘出在途 RPC，等主线程派发完通知再取消这些请求。提前取消可能同步结束登录，使通知被误判为登录前消息。若派发前主动关闭、销毁或重连，频道立即取消旧请求。没有终止通知时，异常断线仍立即取消请求。

已有有效玩家或登录仍在进行时，收到顶号通知立即执行 `GameSessionFlow.LogoutFlowAsync`，取消登录和重连，等登录页打开后提示一次。服务端未提供文案时显示“您的账号已在其他设备登录。”。点击确认后保留登录页。若弹窗加载期间开始新事务或重新打开登录窗，流程按事务令牌身份和开窗序号识别过期结果。

例如登录成功回包和顶号通知在同一帧等待派发，顶号通知可能先执行。此时即使尚未写入玩家信息，只要登录调用方和会话的令牌都未取消，也会终止正在进行的登录。无有效玩家且未发起登录或登录已取消时，忽略该通知。

### 4.9 网络调试面板

Play 模式下实时查看 TCP 链路的收发历史，支撑联调排错。菜单 `FuFramework/调试/网络调试面板`。

| 项 | 说明 |
|---|---|
| 录制开关 | **面板打开才录制、关闭即停**（经基座 `OnPanelEnabled/OnPanelDisabled` 钩子），正式运行零开销；工具栏另有暂停/继续、清空记录 |
| 采集层 | Hotfix 侧 `NetworkDebug` 静态类（`#if UNITY_EDITOR` 不进包）：环形队列 2000 条、线程安全、JSON 快照 32KB/包体字节 64KB 截断；埋点纯增量（发送压缩前/解码点成条/RPC 三终点回写） |
| 消息分类 | 请求（橙红）/ 响应（黄绿）/ 推送（粉红）/ **心跳（绿）**——心跳=双实现通知（如校时 `NotifyHeartBeat`），纯保活心跳不记录 |
| 状态流转 | 状态概念只属于请求：待回 → 已回/超时/取消/错误；响应/推送/心跳显示 `-`；请求与响应记录靠 UniqueId 配对，两侧都带同一次往返的耗时 |
| 页签与筛选 | 全部/请求/响应/推送/心跳/错误（按钮带计数）；搜索（消息名/消息号/UniqueId）；消息号忽略（EditorPrefs 持久化，工具栏可清除） |
| 底部操作条 | 选中消息后：查看 JSON 结构（折叠视图+语法着色）/ 查看二进制数据（Hex，半行分隔）/ **再次发送**（编辑 JSON 后真实重发，Editor 环境默认可用）/ 忽略此消息号 |
| 触发断线 | 工具栏按钮：模拟一次意外断线（`Close(Lost)`）→ 自动重连编排——测试断线重连无需真实停服/断网 |
| 连接状态 | 工具栏最右 `●` 指示：绿=已连接（含远端地址）/ 红=已断开 / 灰=未连接（判活走传输层 `Socket.IsConnected`） |
| Editor-only | 采集层与面板全部 Editor-only，Build 后零残留；面板代码经 `HotfixReflection` 反射访问 Hotfix 侧（Editor 程序集不引用热更程序集的既定模式） |

调试面板的 RPC 重发由网络模块管理。重发弹窗关闭后仍等待响应。断线会结束旧频道的等待，重连后可再次发送。编辑器下同一生命周期内重复初始化会复用令牌签发器，销毁时先取走旧签发器，再清理频道并释放旧签发器。热重启复用模块实例时，新一轮请求使用新令牌。

## 5. 使用示例

### 5.1 创建网络连接

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Network;

public class NetworkExample
{
    public void Init()
    {
        // 创建网络频道（模块内唯一；传输由编译宏在创建时决定 TCP/WS）
        ModuleManager.GetModule<NetworkModule>().CreateChannel();

        // 消息处理器由生成注册表统一绑定（[NotifyMessageHandler] 声明即生效），
        // 在 HotfixLauncher 注入 MessageRegistry（NetworkModule.SetRegistryProvider → RegisterAll）时一次性完成，无需手动注册。
    }

    public void Connect()
    {
        // 连接服务器（转发频道 Connect；WebGL 平台底层自动使用 WebSocket 实现）
        ModuleManager.GetModule<NetworkModule>().Connect(new Uri("tcp://127.0.0.1:8888"));

        // 日常收发：业务侧只写这两行
        // var resp = await ModuleManager.GetModule<NetworkModule>().CallAsync(new ReqBagInfo(), token);
        // ModuleManager.GetModule<NetworkModule>().Send(moveNotify);
    }
}
```

### 5.2 发送消息

```csharp
// 发送普通消息（服务器推送类型）
var moveNotify = new PlayerMoveNotify
{
    X = 10.5f,
    Y = 0f,
    Z = 3.2f
};
ModuleManager.GetModule<NetworkModule>().Send(moveNotify);

// RPC 调用（请求-响应模式）：响应类型由请求的 IRequestMessage<TResponse> 映射接口自动推断
public async UniTask<LoginResponse> LoginAsync(string username, string password, CancellationToken cancellationToken)
{
    var request = new LoginRequest
    {
        Username = username,
        Password = password
    };

    try
    {
        var response = await ModuleManager.GetModule<NetworkModule>().CallAsync(request, cancellationToken);
        return response;
    }
    catch (TimeoutException)
    {
        Debug.LogError("登录超时");
        return null;
    }
}
```

### 5.3 监听网络事件

```csharp
var eventModule = ModuleManager.GetModule<EventModule>();

// 连接成功
eventModule.Subscribe<NetworkConnectedEventArgs>(e =>
{
    Debug.Log("网络已连接");
});

// 连接断开
eventModule.Subscribe<NetworkClosedEventArgs>(e =>
{
    Debug.Log("网络已断开");
});

// 网络错误
eventModule.Subscribe<NetworkErrorEventArgs>(e =>
{
    var args = e as NetworkErrorEventArgs;
    Debug.LogError($"网络错误: {args.ErrorMessage}");
});
```

## 6. 目录结构

> 组织原则：**真多态的接口跟随实现同居**（`Channel/`、`Socket/`，频道辅助器同属频道层），
> 消息契约接口集中于 `Interface/`，消息基类与心跳请求创建器接口同居 `MessageBase/`
> （信封读写已内置于 `NetworkChannelHelper`，原包处理器目录 `Handler/` 已删），
> 注册设施与生成物集中（`Register/`）。
> 全模块统一命名空间 `Hotfix.Framework.Network`，目录仅为物理分组。

```text
Network/
├── NetworkModule.cs                                  # 网络管理模块（字段/生命周期/事件转发）
├── NetworkModule.API.cs                              # 对外公共 API 分部（单频道门面：创建/连接/收发/销毁）
├── NetworkModule.Reconnect.cs                        # 重连分部：ReconnectOptions + ReconnectAsync（退避重拨）
├── NetworkModule.Debug.cs                            # 调试分部（#if UNITY_EDITOR）：重发发起/触发断线/连接状态查询
├── NetworkModule.Const.cs                            # 常量分部：网络频道运行时参数（单一事实源，5 分区）
├── Channel/                                          # 网络频道（接口与实现同居，internal）
│   ├── INetworkChannel.cs                            # 网络频道接口
│   ├── NetworkChannelBase.cs                         # 网络频道基类
│   ├── NetworkChannelBase.API.cs                     # 频道公共 API 分部
│   ├── NetworkChannelBase.Connection.cs              # 频道连接管理分部
│   ├── NetworkChannelBase.HeartBeat.cs               # 频道心跳分部
│   ├── NetworkChannelBase.Receive.cs                 # 频道接收入口分部
│   ├── NetworkChannelBase.Send.cs                    # 频道发送分部
│   ├── NetworkChannelHelper.cs                       # 频道编解码器（无状态静态类：信封读写/外部装配委托）
│   ├── SystemTcpNetworkChannel.cs                    # TCP 频道实现
│   └── WebSocketNetworkChannel.cs                    # WebSocket 频道实现
├── Socket/                                           # 网络套接字（接口与实现同居，internal）
│   ├── INetworkSocket.cs                             # 网络套接字接口
│   ├── SystemNetSocket.cs                            # TCP 套接字实现
│   └── WebSocketNetSocket.cs                         # WebSocket 套接字实现
├── Interface/                                        # 消息契约接口（含 [NotifyMessageHandler] 体系）
│   ├── IRequestMessage.cs                            # 请求消息接口
│   ├── IResponseMessage.cs                           # 响应消息接口
│   ├── INotifyMessage.cs                             # 推送消息接口
│   └── IHeartBeatMessage.cs                          # 心跳消息接口
├── MessageBase/                                      # 消息基类与心跳提供者基类
│   ├── MessageObject.cs                              # 消息基类（含 UniqueId）
│   ├── MessageHttpObject.cs                          # HTTP 消息包装基类
│   └── IHeartBeatReqCreator.cs                      # 心跳请求构造器接口（游戏侧 HeartBeatReqCreatorImpl 经生成物注册）
├── Attribute/                                        # 声明用特性（供生成脚本扫描）
│   ├── NotifyMessageHandlerAttribute.cs              # 消息处理器特性（方法须 internal/public）
│   └── MessageIdAttribute.cs                         # 消息 ID 标记特性
├── Register/                                         # 注册设施（生成物在 Game/AutoGen/Network/MessageRegistry.gen.cs）
│   ├── IMessageRegistryProvider.cs                   # 注册表提供者接口（Game 生成注册表实现，由 HotfixLauncher 注入）
│   ├── MessageIdRegistry.cs                          # 消息 ID ↔ 类型 注册表
│   └── NotifyMessageHandlerRegistry.cs               # 推送处理注册表（[NotifyMessageHandler] 绑定/派发）
├── Debug/                                            # 网络调试采集（#if UNITY_EDITOR，不进包）
│   ├── NetworkDebug.cs                               # 调试采集静态类（环形队列/JSON/二进制快照）
│   └── NetworkMessageRecord.cs                       # 单条收发记录
├── State/                                            # 频道内部状态（internal）
│   ├── ConnectState.cs                               # 连接状态
│   ├── HeartBeatState.cs                             # 心跳状态
│   ├── SendState.cs                                  # 发送状态
│   ├── ReceiveState.cs                               # 接收状态
│   ├── RpcState.cs                                   # RPC 状态
│   └── RpcState.MessageData.cs                             # RPC 等待数据（RpcMessageData）
├── Event/                                            # 网络事件参数
│   ├── NetworkConnectedEventArgs.cs
│   ├── NetworkClosedEventArgs.cs
│   ├── NetworkErrorEventArgs.cs
│   └── NetworkMissHeartBeatEventArgs.cs
├── Misc/                                             # 杂项（错误码、关闭原因）
│   ├── NetworkErrorCode.cs                           # 网络错误码
│   └── ENetworkCloseReason.cs                        # 网络频道关闭原因（Active/Lost）
└── README.md                                         # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 ModuleBase 基类、数据结构、工具方法（含 `ReferencePool`/`IReference`）
- **Hotfix.Framework.Event**：事件系统
- **UniTask**：异步 RPC 支持

## 8. 最佳实践

1. **消息 ID 管理**：使用 Proto 文件统一定义消息 ID 和结构
2. **消息处理器注册**：在游戏启动流程中集中注册所有消息处理器
3. **RPC 结束条件**：调用前令牌已取消时优先返回取消。频道未连接时调用立即以 `InvalidOperationException` 失败，不登记等待。已受理的请求在频道关闭或销毁时取消，即使底层连接已清空。调用方还应处理正常的超时异常。
4. **断线重连**：监听 `NetworkClosedEventArgs` 事件，实现自动重连逻辑
5. **消息压缩**：包体超过 512 字节（`NetworkModule.LIMIT_COMPRESS_LENGTH`）即启用压缩，减少网络传输量

## 9. 注意事项

1. **主线程限制**：网络回调（数据包消息与 Connected/Closed/Error 生命周期事件）均在主线程执行——
   数据包与生命周期事件入队后由主线程派发，消息处理器中避免阻塞操作。底层断线清理可能在 Socket 回调线程执行，取消在途 RPC 时可能同步唤醒等待方。
2. **生命周期事件的销毁语义**：频道销毁（DestroyChannel 内部会调频道 Dispose）后 Update 不再被调用，未派发的生命周期事件将随频道对象一并丢弃（不入池、无泄漏）
3. **消息序列化**：消息类必须有无参构造函数，且字段必须可序列化
4. **内存管理**：接收缓冲区大小需根据消息大小合理配置
5. **心跳间隔**：根据服务器配置设置合理的心跳间隔（通常 5-30 秒）
6. **重连策略**：避免无限重连，设置最大重连次数和指数退避

### RPC 登记与超时

主线程调用直接登记。后台调用先记住当前连接，切回主线程后再登记和入队。切换期间如果连接已替换，旧请求以 `InvalidOperationException` 结束，不会投递给新连接。

从登记时起按 `Time.realtimeSinceStartupAsDouble` 计算总耗时，默认超时 5 秒。频道每轮先处理回包，再检查剩余请求。即使 `timeScale = 0`，只要频道仍在更新，超时检查就会继续。若频道停止更新，恢复首轮按时钟读数判断。例如恢复时已过 8 秒，已处理的匹配回包仍然有效，未收到响应的默认请求触发 `TimeoutException`。

断线时调试面板使用最近一次主线程采样的耗时。登记后尚未更新就断线，可能显示 0 毫秒。

## 10. 调试：网络消息日志

排查协议问题时，可开启每条消息的内容日志：

1. **开启/关闭宏**：菜单 `FuFramework/日志设置/开启网络请求日志打印`（响应日志同理），
   分别对应编译宏 `ENABLE_NETWORK_REQ_LOG` / `ENABLE_NETWORK_RSP_LOG`（Editor 类：`NetworkLogScriptingDefineSymbols`）
2. **日志效果**：开启后每收/发一条消息打印 `消息ID、UniqueId、消息内容(Json)`
3. **过滤高频消息**（如心跳、移动同步）：调用
   `ModuleManager.GetModule<NetworkModule>().Channel.SetIgnoreLogNetworkIds(sendIds, receiveIds)` 传入要忽略打印的消息 ID 列表
   （传 null 清空对应列表；两列表独立，null 安全）

> 注意：宏变更会触发全量重编译，团队协作时不要长期开启；日志在主线程输出，高频包建议配合忽略列表使用。
