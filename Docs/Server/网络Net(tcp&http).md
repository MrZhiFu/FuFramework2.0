# 网络
本仓库服务端 HTTP 使用 Kestrel、TCP/WebSocket 使用 SuperSocket；Kestrel 本身还支持 UDP、websocket、Http123、singalr 等常见协议，如有所需请自行接入（工作量很小）。

### http
HTTP 处理器继承 `BaseHttpHandler`，用 `[HttpMessageMapping(typeof(处理器类型))]` 标注，重写 `Action(...)` 处理请求并返回结果。基类提供签名校验开关 `IsCheckSign`（默认 false）以及 `CheckCodeTime/CheckCodeStart/CheckCodeEnd` 三个校验参数。
###### 特殊 key
1. timestamp：当前 UTC 时间戳，用于签名校验与时间校验。
2. sign：签名结果；校验时比较 `GetStringSign(CheckCodeTime + timestamp)`，timestamp 与服务器时间偏差超过 5 分钟即拒绝。
```csharp
[HttpMessageMapping(typeof(ReqUserLoginHttpHandler))]
[Description("账号登录,仅限前端调用")]
public sealed class ReqUserLoginHttpHandler : BaseHttpHandler
{
    public override async Task<MessageObject> Action(string ip, string url, Dictionary<string, object> parameters, MessageObject messageObject)
    {
        var req = (ReqUserLogin)messageObject;
        // ...
        return new RspUserLogin();
    }
}
```

### tcp
TCP 处理链由 SuperSocket 承载。处理器继承 `PlayerComponentHandler<T>`，用 `[MessageMapping(typeof(请求类型))]` 标注，重写 `ActionAsync()`；`Message` 是解析好的当前协议数据，`NetWorkChannel` 是当前连接，`ComponentAgent` 是对应组件代理。
```csharp
[MessageMapping(typeof(ReqBagInfo))]
internal sealed class ReqBagInfoHandler : PlayerComponentHandler<BagComponentAgent>
{
    protected override Task ActionAsync()
    {
        var rsp = new RspBagInfo();
        // ...
        rsp.SetUniqueId(Message.UniqueId);
        return NetWorkChannel.WriteAsync(rsp);
    }
}
```

###### [协议说明](关于协议.md)
