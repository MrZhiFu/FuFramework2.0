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
| 服务器地址与环境切换 | 启动配置 `AOT/EnvironmentConfig.cs`（构建期生成 `Resources/EnvironmentConfig`，CDN/当前分类/策略）；服务器列表 `Config/Excels/Tables/S-Server-c-服务器表.xlsx` → `TbServer`；运行期 `Hotfix/Game/Network/ServerSelection.cs`（分类过滤/IsDefault/持久化） |
| 游戏层会话流 / 重连 | `Hotfix/Game/Network/GameSessionFlow.cs`、`ReconnectManager.cs` |
| 服务端协议与处理器 | `Server/`（含 `FuFramework.Proto`） |
| 服务端网络及回环集成测试 | `Server/FuFramework.Tests/NetworkTests.cs`、`Server/FuFramework.Tests/DataTests.Grants.cs`、`Server/FuFramework.Tests/DataTests.QueuedDisconnect.cs` |

相关规则：`rules/framework/network-protocol.md`
