# FuFramework Gateway

网关独立运行，使用 ASP.NET Core 8 自带组件。每位玩家拥有一条专用的内部 Game TCP 连接，登录后的消息、增量推送和断线事件沿用原有 Game 会话与角色队列。网关重启不恢复旧连接，必须重新取得账号凭证。

## 本地验证

先按[服务器自动化测试说明](../../Docs/Server/测试与验收/服务器自动化测试说明.md)准备独立 Game 副本和测试库，示例中 Game 的 HTTP 和 TCP 分别监听回环的 28081、29101。每个逻辑区使用独立数据库，禁止不同 Game 同时写同一角色。网关不需连接 MongoDB。

在仓库根执行以下 PowerShell，复制源码后构建，避免覆盖运行中的服务。

```powershell
$work = Join-Path (Get-Location) ('Unity/.unity/gateway-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
Copy-Item Server/FuFramework.Gateway "$work/src" -Recurse
dotnet publish "$work/src/FuFramework.Gateway.csproj" -c Release -o "$work/pub"
if ($LASTEXITCODE) { throw '网关发布失败' }
$env:FU_GATEWAY_CONFIG = "$work/src/gateway.example.json"
$env:ASPNETCORE_URLS = "http://127.0.0.1:28100"
$env:FU_GATEWAY_TCP = "127.0.0.1:29150"
dotnet "$work/pub/FuFramework.Gateway.dll"
```

另一个终端执行 `Invoke-RestMethod http://127.0.0.1:28100/directory`。完整一次探活之后，示例区服 1001 的 status 应为 open。关闭 Game 后变为 offline，恢复 Game 后自动回到 open。将配置中的 status 改为 maintenance 后保存，等待一个探活周期，列表仍可见，新登录及票据申请暂停，已建立的会话保留。部署时请在同一文件系统写临时文件并原子替换正式配置。

从原终端按 Ctrl+C 结束网关后，执行下面的契约测试。仅需 Python 3 标准库，测试会自行启动一次性回环替身与网关，使用 `Unity/.unity/server-e/gw/` 临时目录，不连接数据库。

```powershell
python Server/FuFramework.Gateway/Tests/gateway_contract.py "$work/pub/FuFramework.Gateway.dll"
```

测试断言包括双区目录和登录、跨区凭证拒绝、管理路由拒绝、账号及角色绑定、凭证不进入 Game、拆分与拼接 TCP 帧、一次性票据不可重放和维护热加载。脚本须启用 Python 断言。

## 配置和协议

- [示例文件](gateway.example.json)的顶层三个地址由客户端使用，zones 内为仅网关访问的 Game 地址。客户端 HTTP 入口以目录所在源为准，WebSocket 入口路径为 /ws。服务内部 HTTP 地址不带 /game/api 后缀。每区必须使用唯一的区号、内部 HTTP 端点和 TCP 端点。
- `GET /directory` 对所有可达客户端返回同一份区服列表，包含外部入口、区服信息、状态和可选的客户端配置摘要 `clientConfig`。管理平台写入的 `instanceId` 用于识别托管路由，不下发给玩家。仅开放且探活成功的区服可以登录。研发网关应限制在内网或 VPN。跨源 WebGL 开发时，FU_GATEWAY_ORIGINS 指定以分号分隔的受信任页面源。
- `GET /zones/9001/config` 仅对已开放且有客户端配置的区服返回数据。网关从 `FU_CLIENT_ROOT` 读取该区绑定的客户端包，不能指定磁盘路径、其他版本或服务端配置。只换配置摘要时原有登录凭证和入场票据仍有效。
- `POST /zones/1001/game/api/req_user_login` 沿用原 application/x-protobuf 信封。成功登录返回 AccessToken，建角和查询列表时用 ReqPlayerCreate 或 ReqPlayerList 的同名字段提交，字段编号均为 20。
- `POST /ticket` 使用 JSON。示例请求为 `{"zoneId":1001,"roleId":"5067117831687024640","accessToken":"<会话凭证>"}`。角色编号使用字符串防止精度丢失。核验角色归属后返回 ticket、socketUrl 和 wsUrl。账号凭证有效 30 分钟，过期返回 401，需要重新登录。账号不符返回 403，维护或离线返回 503。
- 在 45 秒内以 TCP 或 WebSocket 连接网关，将 ticket 放入首个 ReqPlayerLogin 的字段 20。选角前仅处理心跳，角色绑定后禁止再次选角、直接添物和账号类请求。当前上行只允许心跳、背包查询、使用和移除物品，新增玩法按实际业务授权更新 Transport.Allowed。WebSocket 的每条二进制消息携带完整一帧，支持传输层分片。网关不重放业务请求。
- `GET /health` 表示网关进程可响应，`GET /directory` 才反映各区 HTTP 查询的探活结果。若需监控，设置 FU_GAME_ADMIN_TOKEN 并向 `GET /metrics` 携带 X-Fu-Admin，未设置时拒绝读取。汇总指标含活跃、累计入场、握手失败和开放区服数。
- 入口限制见 [Limits.cs](Limits.cs)。握手最长 12 秒，转发空闲最长 90 秒，单连接每秒最多 100 个上行帧。超限关闭当前连接。客户端断线后需新票据，切换 Game 时先进入维护并排空旧连接。

## 部署边界

这是单网关、多静态区服的方案。配置文件提供注册信息，定时 HTTP 探活决定是否接收新玩家。维护和节点离线不自动迁移在线角色。没有多网关共享凭证、分布式角色租约或故障转移。游戏服内部端口必须由防火墙或容器网络限制为仅网关和授权管理端可访问，防止绕过入口。示例的明文 TCP、WS 和 HTTP 仅用于隔离开发网络，公网接入请使用 HTTPS 与 WSS，在可信边界终止 TLS，关闭公网原始 TCP 入口。每个外部会话消耗一个内部连接，上线容量需按业务流量压测。
