# 网络与协议

| 功能 | 路径 |
|---|---|
| 网络模块主入口 | `Hotfix/Framework/Network/NetworkModule.cs` |
| 模块 API / 常量 / 重连 / 调试 | `NetworkModule.{API,Const,Reconnect,Debug}.cs` |
| 频道实现 | `Network/Channel/`（含 `NetworkChannelHelper`） |
| Socket 实现（TCP / WebSocket） | `Network/Socket/` |
| 消息契约接口 | `Network/Interface/` |
| 消息基类 | `Network/MessageBase/` |
| 消息 ID 特性 / 注册表 | `Network/Attribute/`、`Network/Register/`（接口 `IMessageRegistryProvider` 及注册表；生成的注册表在 `Hotfix/Game/AutoGen/Network/MessageRegistry.gen.cs`，经 `NetworkModule.SetRegistryProvider` 注入） |
| 连接状态 | `Network/State/` |
| 网络事件 | `Network/Event/` |
| 协议源文件（网络） | `Protobuf/Proto/Network/*.proto` |
| 协议源文件（存档） | `Protobuf/Proto/LocalData/*.proto` |
| 导出脚本 | `Protobuf/Proto2CsExport-All.bat`（必须带 `ci`）、`Proto2CsExport_{Client,Server}.bat`、`Proto2CsExport-LocalData.bat` |
| 导出器源码 | `Tools/ProtoExport/` |
| 推送注册表生成 | `Protobuf/gen-proto-registry.{bat,py,sh}` |
| 消息 ID 速查表（自动生成） | `Protobuf/MessageIds.md` |
| 客户端生成物 | `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/`（网络）、`AutoGen/Proto/LocalData/`（存档）、`AutoGen/{MessageIds,Tables}/` |
| 推送注册表守卫 | `Unity/Assets/Editor/FuFramework/Network/NotifyRegistryGuard.cs` |
| 网络菜单统一入口 | `Unity/Assets/Editor/FuFramework/Network/ProtoImporter.cs` |
| Web 调试面板 | `Unity/Assets/Editor/FuFramework/Web/WebModuleWindow*.cs`（含 `WebModuleWindow.PropertyAccess.cs`） |
| HTTP 接口地址拼接 | `Unity/Assets/Scripts/Hotfix/Game/Network/GameApiUrl.cs`（`Combine(nameof(ReqXxx))`） |
| 网关地址与环境切换 | `AOT/EnvironmentConfig.cs`（构建期生成 `Resources/EnvironmentConfig`，CDN、环境、网关）→ `Hotfix/Game/Network/GatewaySession.cs`（目录、凭证与票据）→ `GatewayZone.cs`、`ServerSelection.cs`（网关区服、默认项、选区记录） |
| 动态目录、选区与入场票据 | `Unity/Assets/Scripts/Hotfix/Game/Network/GatewaySession.cs`、`ServerSelection.cs`、`Protobuf/Proto/Network/User.proto` |
| 私密请求 | `Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Private.cs` |
| 网关、账号绑定与转发 | `Server/FuFramework.Gateway/`、`Server/FuFramework.Gateway/Tests/gateway_contract.py` |
| 后台登录与账号权限 | `Admin/Server/{AdminSetup,AccountApi,AdminSessions,IdentityStore,AdminCredentials,ProductionPasswords}.cs`、`Admin/Web/{login,security,verification}.js`、`Admin/Server/smoke_production.py`、`Tools/ServerOps/OpenAdmin.ps1`、`Unity/Assets/Editor/FuFramework/Common/OpenAdminMenu.cs` |
| 服务器文档与后台手册 | `Docs/Server/README.md`、`Docs/Server/使用手册/GM管理后台/README.md` |
| GM 与后台 | `Admin/Server/`、`Admin/Web/`、`Server/FuFramework.Hotfix/Logic/Http/Player/ReqAdminPlayerHttpHandler.cs`、`Server/FuFramework.Tests/DataTests.Admin.cs` |
| 游戏层会话流 / 重连 | `Hotfix/Game/Network/GameSessionFlow.cs`、`ReconnectManager.cs` |
| 服务端协议与处理器 | `Server/`（含 `FuFramework.Proto`） |
| 服务端网络及回环集成测试 | `Server/FuFramework.Tests/NetworkTests.cs`、`Server/FuFramework.Tests/DataTests.Grants.cs`、`Server/FuFramework.Tests/DataTests.QueuedDisconnect.cs` |

相关规则：`rules/framework/network-protocol.md`
