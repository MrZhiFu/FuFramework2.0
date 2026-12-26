# Server 外部依赖专项审查

> 本文保留精简前的依赖快照，行号以 1bfffa73 为准。当前包数、开关及复测见[精简验收](../../Server/服务器依赖精简与发布验收.md)。

基线 `1bfffa73` · 2026-12-26 · [此前服务器验收](../../Server/服务器验收报告.md)

## 域画像

**生产发布清单有 188 种 NuGet 包。** 其中 46 种在解决方案里有直接声明，142 种仅间接引入。33 个项目有 65 条 PackageReference，涉及 51 个不同包名。相差的 5 种是测试与 Roslyn 编译工具。33 份还原清单共 255 个不同的包名与版本组合，这是不同目标的并集。不能用这些数字推算实际加载的 DLL 数量。

- Server 共 773 个受控文件。769 份文本共 140,946 行，728 个 C# 文件共 140,069 行，按 LF 计数。最近最多 50 条 Server 历史实际有 25 条，其中 7 条为 fix，约 28%。历史修改类型无法预测当前有多少包可删除。
- 33 个项目的 65 条项目引用无环，含一条生成器引用。Tests 依赖 Hotfix，Hotfix 依赖 Launcher，启动器连接业务、协议、配置、分析及宿主。运行中另有热更装载，静态项目图没有体现所有运行时调用。
- 两个发布清单的 188 个包名及版本逐一相同。Launcher 有 29 个项目，Hotfix 有 31 个，增加 Hotfix 自身与 SuperSocket.ClientEngine。实际发布根目录有 30 个项目 DLL，hotfix 子目录还有 1 个。
- 内嵌第三方按项目目录统计，SuperSocket 10 个工程、236 个 C# 文件、15,593 行，ProtoBuf.Net 1 个工程、104 个 C# 文件、16,752 行。合计 340 个文件，包括项目适配代码。按 Git 清单逐目录计数，未采用初查多计 1 个文件的结果。
- 证据根目录为本机 `Unity/.unity/server-b/final1/`。该快照的 773 个 Server 文件与提交时工作区 SHA-256 全部相符。已有 33 个项目 NuGet 检查结果见 `packages.log`，只代表当次源和时间。

## 已确认

### 声明位置、真实调用和最终分发有差别

| 项目 | 核对结果 | 证据 |
|---|---|---|
| SharpZipLib | Utility 直接声明。生产压缩已经使用 .NET 的 ZLibStream，只有测试用外部实现检查跨库兼容。31 个项目 DLL 未见直接引用，但发布了 258,048 字节的 ICSharpCode.SharpZipLib.dll。 | [FuFramework.Utility.csproj 第 8 行](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L8)、[CompressionHelper.cs 第 27 行](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/CompressionHelper.cs#L27)、[NetworkTests.cs 第 98 行](../../../Server/FuFramework.Tests/NetworkTests.cs#L98) |
| Mapster | Utility 与 Apps 都声明 7.4.0。直接调用者是 StartUp，在特定启动配置回退路径执行 options.Adapt，随后覆盖超时设置。发布图只计一份同名同版本包。 | [FuFramework.Apps.csproj 第 20 行](../../../Server/FuFramework.Apps/FuFramework.Apps.csproj#L20)、[FuFramework.Utility.csproj 第 7 行](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L7)、[GameApp.cs 第 64 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/GameApp.cs#L64) |
| 资源监测 | Monitor 声明两项微软 Diagnostics 包，但其 DLL 直接使用的监控库为 Prometheus。ResourceMonitoring 的独立文件为 131,144 字节。Hosting 也引用 Diagnostics。 | [FuFramework.Monitor.csproj 第 4 行](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj#L4)、[MetricsHelper.cs 第 49 行](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor/MetricsHelper.cs#L49) |
| Swagger | HTTP 工程单独还原三项 7.3.1，宿主声明 8.1.1，最终都解析为 8.1.1。HTTP 工程直接使用 SwaggerGen 和 Microsoft.OpenApi，宿主实际调用 UI 与 OpenAPI。没有发现发布两套 Swagger 的证据。 | [FuFramework.NetWork.HTTP.csproj 第 11 行](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj#L11)、[FuFramework.StartUp.csproj 第 25 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L25)、[AppStartUpBase.Http.cs 第 105 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.Http.cs#L105) |
| ObjectPool | ProtoBase 声明，传递供消息编码等项目使用。单看声明工程无调用会漏掉下游约束。 | [FuFramework.SuperSocket.ProtoBase.csproj 第 3 行](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.csproj#L3)、[DefaultMessageEncoderHandler.cs 第 18 行](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageEncoderHandler.cs#L18) |
| 版本固定 | Newtonsoft.Json、System.Drawing.Common、OTLP 导出器和 SQLite 原生库等涉及间接依赖版本约束。移除显式声明可能改变还原结果，并不一定移除包。 | [FuFramework.StartUp.csproj 第 14 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L14)、[FuFramework.GameAnalytics.csproj 第 6 行](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics.csproj#L6)、[FuFramework.DataBase.csproj 第 9 行](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.csproj#L9) |

### 发布体积与可选功能

通用目录共 228 个文件、75,631,740 字节，含符号和多平台资源。GameAnalytics SDK 经过 EntityFrameworkCore.Sqlite 与 SQLitePCLRaw.bundle_e_sqlite3 带入 SQLite，项目还直接固定原生库版本。22 份 SQLite 原生文件占 33,956,640 字节，约 **44.9%**。主业务数据使用 MongoDB。SDK 的依赖不能作为业务还使用 SQLite 存档的证据。

另一次 linux-x64 发布目录有 42,092,644 字节，SQLite 原生文件为 1,470,784 字节。两组发布目标与源码阶段不同，只适合说明平台资源差异，不能把总大小之差当成删除某项功能的实测收益。对照目录为 `Unity/.unity/server-b/mathstyle/deps/finallinux/`。

以下是**静态可达性**计算。固定最终清单中的版本，从 Launcher 或 Hotfix 出发，单独忽略指定节点，再计算不再可达的 NuGet 包及其映射文件。两份清单得出的数量一致。未执行卸载、重新解析或裁剪，数字不应相加或作为节省承诺。

| 忽略的节点 | 不再可达的包名数 | 映射运行文件字节数 |
|---|---:|---:|
| FuFramework.GameAnalytics 项目 | 20 | 37,787,472 |
| 仅 GameAnalytics.Net.Core.SDK | 19 | 3,830,832 |
| Grafana.OpenTelemetry | 78 | 10,612,312 |
| Microsoft.Extensions.Diagnostics.ResourceMonitoring | 5 | 280,080 |
| SharpZipLib | 1 | 258,048 |

项目与 SDK 两行的差异来自独立固定的 SQLite 原生库。Grafana 聚合包带入 AWS、Cassandra、Hangfire、MySQL、WCF 等观测组件，清单中的组件名称不代表服务器实际连接了这些系统。

### 功能重叠与替代条件

| 范围 | 现有语义与边界 |
|---|---|
| 遥测 | [AppStartUpBase.cs 第 351 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L351) 注册 OpenTelemetry，[AppStartUpBase.cs 第 392 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L392) 使用 Grafana 集成。[MetricsHelper.cs 第 49 行](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor/MetricsHelper.cs#L49) 另有 Prometheus 指标服务。采集、导出与抓取端点可能并存，不能凭包名确认同一指标被重复上报。 |
| 日志 | [LogHandler.cs 第 36 行](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHandler.cs#L36) 使用 Serilog，GameAnalytics SDK 依赖 NLog。后者只有间接依赖关系，未据此认定存在两套业务日志。 |
| 序列化 | [JsonCommand.cs 第 32 行](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/JsonCommand.cs#L32) 使用 System.Text.Json。Newtonsoft.Json 受上游依赖约束，内嵌 Protobuf 承担二进制协议。三者没有统一的替换契约。 |
| 随机 | [RandomHelper.cs 第 129 行](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/RandomHelper.cs#L129) 等处调用 ConcurrentCryptoRandom.Next。与 .NET RandomNumberGenerator.GetInt32 对比时需验证空权重、相等上下界与上界排除语义。 |
| 哈希 | [StateHash.cs 第 41 行](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L41) 依赖 128 位结果，[CacheStateTypeManager.cs 第 36 行](../../../Server/FuFramework.Apps/CacheStateTypeManager.cs#L36) 生成类型键。替代实现须核对字符串编码、位宽、种子、字节序及旧值。 |
| 调度与 ID | [ServerComponentAgent.cs 第 28 行](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L28) 使用午夜 Cron，[QuartzTimer.cs 第 288 行](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L288) 使用 Quartz。固定周期计时不能直接复现日历语义。[IdGenerator.cs 第 75 行](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IdGenerator.cs#L75) 还涉及跨进程实例编号。 |
| 嵌入网络源码 | [FuFramework.StartUp.csproj 第 11 行](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L11) 引用 UDP，[FuFramework.Hotfix.csproj 第 31 行](../../../Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj#L31) 引用 ClientEngine。网关示例里的 AsyncTcpSession 位于停用代码。WebSocket.Server 中仍有 Command 的编译引用，见 [WebSocketServerExtensions.cs 第 43 行](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketServerExtensions.cs#L43)。不能将整组网络子项目视作可删。 |
| 生成与工具 | [FuFramework.Hotfix.csproj 第 26 行](../../../Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj#L26) 引用编译分析器。生产包不含 Roslyn 和 NUnit，删除它们不会因此降低现有服务端包体。 |

## 待验证与已排除的判断

- **只关闭分析开关就能缩包，不成立。** [Program.cs 第 25 行](../../../Server/FuFramework.Launcher/Program.cs#L25) 的条件控制 SDK 初始化，[FuFramework.Launcher.csproj 第 38 行](../../../Server/FuFramework.Launcher/FuFramework.Launcher.csproj#L38) 的项目引用未受该条件限制。
- **Grafana 和 Prometheus 完全重复，不成立。** [PlayerComponentAgent.cs 第 75 行](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L75) 有业务计数器，另有 OpenTelemetry 的日志、指标和追踪路径。定向检索到的 MetricsHelper.Start 显式调用位于 [OpsTests.cs 第 169 行](../../../Server/FuFramework.Tests/OpsTests.cs#L169) 等测试位置。默认游戏服是否暴露该抓取端点、与其他出口是否重复，需在指定运行配置下比对实际端点、指标名及标签。不能从本地测试启动过监听推断正式宿主已开启。
- **没有直接程序集引用就能安全移除，不成立。** 传递编译输入、版本约束、动态装载以及测试均可能依赖它。旧驱动仅提升压缩库的失败样例见 [依赖变更记录](../../Server/服务器后续演进建议.md)。SharpZipLib、资源监测包、UDP 及 ClientEngine 的删除兼容性均未验证。`AppStartUpHotfixGameByGateWay.cs 第 66 行`（[精简时移除](../../Server/服务器依赖精简与发布验收.md)，可从 1bfffa73 查看） 位于块注释内。未在启用的业务代码中找到 UDP 与客户端引擎的直接使用证据。
- **用 .NET 8 内置功能替代现有库的边界。** Zlib 已有实际替代证据。Mapster 对应配置缺省映射，需核对缺失字段及两个超时值。随机、哈希、JSON、定时器需分别验证前表契约。内嵌网络和协议库还涉及外部接入、现有适配、帧格式以及生成代码。没有二进制兼容、性能或删除实验结论。
- **动态加载边界。** @docker-entrypoint.sh:6 支持使用外部热更 DLL 并按摘要校验。[HotfixModule.cs 第 161 行](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs#L161) 还会读取热更程序集的引用，尝试从工作目录装载尚未加载的同名 DLL。外部部署文件没有包含在本次依赖统计中。
- **环境依赖。** [Dockerfile 第 10 行](../../../Server/Dockerfile#L10) 使用 ASP.NET 8 运行镜像，@docker-compose.yml:3 的 Mongo 镜像未指定版本。Server 目录未跟踪 packages.lock.json。当前可复核的是此次还原和发布清单，换环境后的完整版本组合未证明相同。

## 覆盖与复核口径

审查对象为 Server 内外部引用和功能重叠。33 个项目逐项核对，包含测试、分析器与嵌入源码。检查 33 份 project.assets.json，两份生产 deps.json、31 个 FuFramework 程序集的 AssemblyReferences、实际发布文件、启动和运行调用点。项目引用和包声明按 XML 元素独立计数。未逐行重审第三方库内部算法。未重新运行服务、删包重编、替换源码或验收容器。下列操作可核对主要数字。

```powershell
git ls-files -- Server | Measure-Object
git log -50 --format="%as %s" -- Server
$pub = 'Unity/.unity/server-b/final1/published'
Get-ChildItem $pub -File -Recurse | Measure-Object Length -Sum
Get-ChildItem $pub -File -Recurse -Filter '*e_sqlite3*' | Measure-Object Length -Sum
Get-ChildItem $pub -File -Recurse -Filter 'FuFramework*.deps.json' | ForEach-Object {
    $libs = (Get-Content $_.FullName -Raw | ConvertFrom-Json -AsHashtable).libraries
    $_.Name
    $libs.Values | Group-Object type | Select-Object Name, Count
}
```

本地快照不纳入 Git。复建步骤见 [自动化测试说明](../../Server/服务器自动化测试说明.md)。目录体积以字节计，包含调试符号，不等于内存占用或压缩传输体积。

## 逐工程结论

| 项目 | 包声明数 | 核查情况 |
|---|---:|---|
| [Core](../../../Server/Framework/FuFramework.Core/FuFramework.Core.csproj) | 1 | QuartzTimer.cs 第 288 行使用 StdSchedulerFactory，存在实际调度契约。 |
| [Core.Config](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config.csproj) | 0 | 未声明外部包，配置表运行逻辑在项目内。 |
| [DataBase](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.csproj) | 2 | MongoDbService.cs 第 55–56 行使用 Entities 和驱动，驱动显式固定版本。 |
| [Foundation.Hash](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash.csproj) | 1 | XxHashHelper.cs 第 22 行使用 xxHash。 |
| [Foundation.Http.Normalization](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization.csproj) | 0 | 无直接包声明。 |
| [Foundation.Json](../../../Server/Framework/FuFramework.Foundation.Json/FuFramework.Foundation.Json.csproj) | 0 | 无直接包声明。不能按命名推断使用 Newtonsoft.Json。 |
| [Foundation.Logger](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger.csproj) | 3 | LogHandler.cs 第 36、46 行使用 Serilog 输出端。 |
| [GameAnalytics](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics.csproj) | 2 | GameAnalyticsHelper.cs 第 29–30 行调用 SDK，原生 SQLite 另有版本固定。 |
| [Monitor](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj) | 4 | MetricsHelper.cs 第 49 行使用 KestrelMetricServer，两个 Diagnostics 声明未见本程序集直接引用。 |
| [NetWork](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.csproj) | 0 | 直接依赖内嵌协议与 WebSocket 服务。 |
| [NetWork.Abstractions](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions.csproj) | 0 | 引用 SuperSocket.Server.Abstractions。 |
| [NetWork.HTTP](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj) | 4 | 直接使用 SwaggerGen，声明与宿主版本不同。 |
| [NetWork.Message](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message.csproj) | 0 | DefaultMessageEncoderHandler.cs 第 18 行使用传递的 ObjectPool。 |
| [ProtoBuf.Net](../../../Server/Framework/FuFramework.ProtoBuf.Net/FuFramework.ProtoBuf.Net.csproj) | 0 | 本地源码编译，无外部包声明。 |
| [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj) | 15 | 宿主实现遥测、Web API、配置映射，部分包用于约束传递版本。 |
| [SuperSocket.ClientEngine](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.csproj) | 0 | 仅热更依赖清单包含；网关示例不代表已启用。 |
| [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj) | 5 | JsonCommand.cs 第 32 行使用 System.Text.Json。 |
| [SuperSocket.Connection](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.csproj) | 3 | 使用 Pipelines 与日志抽象，Options 未见直接程序集引用。 |
| [SuperSocket.Primitives](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives.csproj) | 2 | 日志抽象有引用，依赖注入抽象也有传递路径。 |
| [SuperSocket.ProtoBase](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.csproj) | 1 | ObjectPool 提供给下游项目，自身未见直接程序集引用。 |
| [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj) | 10 | 十项声明中配置、Binder、日志、控制台日志、System.Text.Json 未见自身直接程序集引用。 |
| [SuperSocket.Server.Abstractions](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.csproj) | 1 | 使用 Hosting.Abstractions，声明与发布解析版本不同。 |
| [SuperSocket.Udp](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp.csproj) | 0 | 启动工程直接引用，核对实际监听启用条件。 |
| [SuperSocket.WebSocket](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.csproj) | 0 | WebSocket 服务的底层协议项目。 |
| [SuperSocket.WebSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server.csproj) | 1 | 使用 Hosting.Abstractions，另在 WebSocketServerExtensions.cs 第 70 行调用 Binder。 |
| [Utility](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj) | 4 | Tedd、Yitter 有调用；Mapster 及 SharpZipLib 的调用者在其他工程。 |
| [Apps](../../../Server/FuFramework.Apps/FuFramework.Apps.csproj) | 1 | 重复声明 Mapster，未见本程序集直接调用。 |
| [CodeGenerator](../../../Server/FuFramework.CodeGenerator/FuFramework.CodeGenerator.csproj) | 2 | 分析器和 CSharp 用于生成代理，不随生产包分发。 |
| [Config](../../../Server/FuFramework.Config/FuFramework.Config.csproj) | 0 | 配置数据及类型，无直接包声明。 |
| [Hotfix](../../../Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj) | 0 | 包含生成器引用与 ClientEngine 项目引用。 |
| [Launcher](../../../Server/FuFramework.Launcher/FuFramework.Launcher.csproj) | 0 | Program.cs 第 25 行使用 GameAnalytics 项目。 |
| [Proto](../../../Server/FuFramework.Proto/FuFramework.Proto.csproj) | 0 | 协议类型，无直接包声明。 |
| [Tests](../../../Server/FuFramework.Tests/FuFramework.Tests.csproj) | 3 | Test SDK、NUnit、适配器不进入生产清单，另间接使用 SharpZipLib。 |

## 附表一 · 51 种直接引用

项目名省略 FuFramework 前缀。左侧为项目文件中的声明，右侧为本次发布清单实际选择的版本。大小为两份清单中 Launcher 对应的运行资产映射到发布目录的字节数，0 只表示未匹配到单独的运行文件。

| 包 | 声明项目及版本 | 发布版本 | 字节 |
|---|---|---|---:|
| CommandLineParser | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L12) 2.9.1 | 2.9.1 | 225280 |
| GameAnalytics.Net.Core.SDK | [GameAnalytics](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics.csproj#L4) 3.4.0 | 3.4.0 | 117248 |
| Grafana.OpenTelemetry | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L13) 1.2.0 | 1.2.0 | 6144 |
| Mapster | [Utility](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L7) 7.4.0、[Apps](../../../Server/FuFramework.Apps/FuFramework.Apps.csproj#L20) 7.4.0 | 7.4.0 | 170496 |
| Microsoft.AspNetCore.OpenApi | [NetWork.HTTP](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj#L11) 8.0.12、[StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L17) 8.0.12 | 8.0.12 | 65808 |
| Microsoft.CodeAnalysis.Analyzers | [CodeGenerator](../../../Server/FuFramework.CodeGenerator/FuFramework.CodeGenerator.csproj#L21) 3.3.3 | 未发布 | — |
| Microsoft.CodeAnalysis.CSharp | [CodeGenerator](../../../Server/FuFramework.CodeGenerator/FuFramework.CodeGenerator.csproj#L25) 4.1.0 | 未发布 | — |
| Microsoft.Extensions.Configuration | [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj#L6) 8.0.0、[SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L5) 8.0.0 | 9.0.3 | 44312 |
| Microsoft.Extensions.Configuration.Binder | [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L6) 8.0.0 | 9.0.3 | 43800 |
| Microsoft.Extensions.DependencyInjection | [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L7) 8.0.0 | 9.0.0 | 92424 |
| Microsoft.Extensions.DependencyInjection.Abstractions | [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj#L7) 8.0.0、[SuperSocket.Primitives](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives.csproj#L5) 8.0.0 | 9.0.3 | 65288 |
| Microsoft.Extensions.Diagnostics | [Monitor](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj#L4) 9.0.3 | 9.0.3 | 36120 |
| Microsoft.Extensions.Diagnostics.ResourceMonitoring | [Monitor](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj#L5) 9.3.0 | 9.3.0 | 131144 |
| Microsoft.Extensions.Hosting | [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L8) 8.0.0 | 8.0.0 | 0 |
| Microsoft.Extensions.Hosting.Abstractions | [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj#L8) 8.0.0、[SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L9) 8.0.0、[SuperSocket.Server.Abstractions](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.csproj#L7) 8.0.0、[SuperSocket.WebSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server.csproj#L8) 8.0.0 | 9.0.0 | 52488 |
| Microsoft.Extensions.Logging | [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L10) 8.0.0 | 9.0.0 | 51480 |
| Microsoft.Extensions.Logging.Abstractions | [SuperSocket.Connection](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.csproj#L5) 8.0.0、[SuperSocket.Primitives](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives.csproj#L6) 8.0.0 | 9.0.0 | 66336 |
| Microsoft.Extensions.Logging.Console | [SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L11) 8.0.0 | 8.0.0 | 0 |
| Microsoft.Extensions.ObjectPool | [SuperSocket.ProtoBase](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.csproj#L3) 8.0.15 | 8.0.15 | 22824 |
| Microsoft.Extensions.Options | [SuperSocket.Connection](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.csproj#L6) 8.0.0、[SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L12) 8.0.0 | 9.0.3 | 65320 |
| Microsoft.Extensions.Options.ConfigurationExtensions | [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj#L9) 8.0.0、[SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L13) 8.0.0 | 9.0.3 | 22824 |
| Microsoft.NET.Test.Sdk | [Tests](../../../Server/FuFramework.Tests/FuFramework.Tests.csproj#L10) 17.8.0 | 未发布 | — |
| MongoDB.Driver | [DataBase](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.csproj#L9) 3.9.0 | 3.9.0 | 2716160 |
| MongoDB.Entities | [DataBase](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.csproj#L7) 24.1.1 | 24.1.1 | 213504 |
| Newtonsoft.Json | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L15) 13.0.1 | 13.0.1 | 695336 |
| NUnit | [Tests](../../../Server/FuFramework.Tests/FuFramework.Tests.csproj#L11) 3.14.0 | 未发布 | — |
| NUnit3TestAdapter | [Tests](../../../Server/FuFramework.Tests/FuFramework.Tests.csproj#L12) 4.5.0 | 未发布 | — |
| OpenTelemetry.Api | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L18) 1.15.3 | 1.15.3 | 68608 |
| OpenTelemetry.Exporter.Console | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L19) 1.11.2 | 1.11.2 | 35840 |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L20) 1.15.3 | 1.15.3 | 159232 |
| OpenTelemetry.Exporter.Prometheus.AspNetCore | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L21) 1.11.2-beta.1 | 1.11.2-beta.1 | 38400 |
| OpenTelemetry.Extensions.Hosting | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L22) 1.11.2 | 1.11.2 | 11264 |
| OpenTelemetry.Instrumentation.AspNetCore | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L23) 1.11.1 | 1.11.1 | 60416 |
| OpenTelemetry.Instrumentation.Http | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L24) 1.11.1 | 1.11.1 | 59392 |
| prometheus-net | [Monitor](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj#L6) 8.2.1 | 8.2.1 | 197632 |
| prometheus-net.AspNetCore | [Monitor](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj#L7) 8.2.1 | 8.2.1 | 47104 |
| Quartz | [Core](../../../Server/Framework/FuFramework.Core/FuFramework.Core.csproj#L8) 3.14.0 | 3.14.0 | 952320 |
| Serilog.AspNetCore | [Foundation.Logger](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger.csproj#L5) 9.0.0 | 9.0.0 | 17920 |
| Serilog.Sinks.Console | [Foundation.Logger](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger.csproj#L6) 6.0.0 | 6.0.0 | 38400 |
| Serilog.Sinks.File | [Foundation.Logger](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger.csproj#L7) 6.0.0 | 6.0.0 | 30720 |
| SharpZipLib | [Utility](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L8) 1.4.2 | 1.4.2 | 258048 |
| SQLitePCLRaw.lib.e_sqlite3 | [GameAnalytics](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics.csproj#L6) 2.1.12 | 2.1.12 | 33956640 |
| Standart.Hash.xxHash | [Foundation.Hash](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash.csproj#L4) 4.0.5 | 4.0.5 | 36864 |
| Swashbuckle.AspNetCore.Swagger | [NetWork.HTTP](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj#L12) 7.3.1、[StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L25) 8.1.1 | 8.1.1 | 17920 |
| Swashbuckle.AspNetCore.SwaggerGen | [NetWork.HTTP](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj#L13) 7.3.1、[StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L26) 8.1.1 | 8.1.1 | 156672 |
| Swashbuckle.AspNetCore.SwaggerUI | [NetWork.HTTP](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj#L14) 7.3.1、[StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L27) 8.1.1 | 8.1.1 | 2305536 |
| System.Drawing.Common | [StartUp](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj#L16) 4.7.2 | 4.7.2 | 923792 |
| System.IO.Pipelines | [SuperSocket.Connection](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.csproj#L7) 8.0.0 | 9.0.0 | 77608 |
| System.Text.Json | [SuperSocket.Command](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj#L10) 8.0.5、[SuperSocket.Server](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj#L15) 8.0.5 | 9.0.0 | 643872 |
| Tedd.RandomUtils | [Utility](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L9) 1.0.6 | 1.0.6 | 16384 |
| Yitter.IdGenerator | [Utility](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj#L10) 1.0.14 | 1.0.14 | 14336 |

## 附表二 · 142 种仅间接引入的包

上游列取 Launcher 依赖清单中全部直接父节点，项目名前缀同上。

| 包 | 发布版本 | 上游 | 字节 |
|---|---|---|---:|
| Amazon.Lambda.APIGatewayEvents | 2.7.0 | OpenTelemetry.Instrumentation.AWSLambda | 44144 |
| Amazon.Lambda.ApplicationLoadBalancerEvents | 2.2.0 | OpenTelemetry.Instrumentation.AWSLambda | 19568 |
| Amazon.Lambda.Core | 2.2.0 | OpenTelemetry.Instrumentation.AWSLambda | 20080 |
| Amazon.Lambda.SNSEvents | 2.1.0 | OpenTelemetry.Instrumentation.AWSLambda | 20080 |
| Amazon.Lambda.SQSEvents | 2.2.0 | OpenTelemetry.Instrumentation.AWSLambda | 21104 |
| AWSSDK.Core | 3.7.400 | AWSSDK.SimpleNotificationService、AWSSDK.SQS、OpenTelemetry.Instrumentation.AWS | 2142320 |
| AWSSDK.SimpleNotificationService | 3.7.400 | OpenTelemetry.Instrumentation.AWS | 220272 |
| AWSSDK.SQS | 3.7.400 | OpenTelemetry.Instrumentation.AWS | 161904 |
| CassandraCSharpDriver | 3.17.0 | Grafana.OpenTelemetry、OpenTelemetry.Instrumentation.Cassandra | 1089536 |
| DnsClient | 1.6.1 | MongoDB.Driver | 154112 |
| Grafana.OpenTelemetry.Base | 1.2.0 | Grafana.OpenTelemetry | 33280 |
| Hangfire.Core | 1.7.0 | OpenTelemetry.Instrumentation.Hangfire | 1382400 |
| K4os.Compression.LZ4 | 1.1.11 | CassandraCSharpDriver | 40448 |
| Mapster.Core | 1.2.1 | Mapster | 32256 |
| Microsoft.Bcl.AsyncInterfaces | 1.1.1 | Microsoft.EntityFrameworkCore | 14720 |
| Microsoft.Bcl.HashCode | 1.1.0 | Microsoft.EntityFrameworkCore | 14440 |
| Microsoft.Bcl.TimeProvider | 8.0.1 | Microsoft.Extensions.Diagnostics.ResourceMonitoring | 17696 |
| Microsoft.Data.Sqlite.Core | 3.1.4 | Microsoft.EntityFrameworkCore.Sqlite.Core | 149584 |
| Microsoft.DotNet.PlatformAbstractions | 3.1.4 | Microsoft.EntityFrameworkCore.Sqlite.Core | 23432 |
| Microsoft.EntityFrameworkCore | 3.1.4 | Microsoft.EntityFrameworkCore.Relational | 1556048 |
| Microsoft.EntityFrameworkCore.Abstractions | 3.1.4 | Microsoft.EntityFrameworkCore | 21072 |
| Microsoft.EntityFrameworkCore.Analyzers | 3.1.4 | Microsoft.EntityFrameworkCore | 0 |
| Microsoft.EntityFrameworkCore.Relational | 3.1.4 | Microsoft.EntityFrameworkCore.Sqlite.Core | 859008 |
| Microsoft.EntityFrameworkCore.Sqlite | 3.1.4 | GameAnalytics.Net.Core.SDK | 0 |
| Microsoft.EntityFrameworkCore.Sqlite.Core | 3.1.4 | Microsoft.EntityFrameworkCore.Sqlite | 147024 |
| Microsoft.Extensions.Caching.Abstractions | 3.1.4 | Microsoft.Extensions.Caching.Memory | 0 |
| Microsoft.Extensions.Caching.Memory | 3.1.4 | Microsoft.EntityFrameworkCore | 0 |
| Microsoft.Extensions.Compliance.Abstractions | 9.3.0 | Microsoft.Extensions.Telemetry.Abstractions | 42040 |
| Microsoft.Extensions.Configuration.Abstractions | 9.0.3 | Microsoft.Extensions.Configuration、Microsoft.Extensions.Configuration.Binder、Microsoft.Extensions.Configuration.CommandLine、Microsoft.Extensions.Configuration.EnvironmentVariables、Microsoft.Extensions.Configuration.FileExtensions、Microsoft.Extensions.Configuration.Json、Microsoft.Extensions.Configuration.UserSecrets、Microsoft.Extensions.Hosting、Microsoft.Extensions.Hosting.Abstractions、Microsoft.Extensions.Logging.Configuration、Microsoft.Extensions.Options.ConfigurationExtensions | 28440 |
| Microsoft.Extensions.Configuration.CommandLine | 8.0.0 | Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Configuration.EnvironmentVariables | 8.0.0 | Grafana.OpenTelemetry.Base、Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Configuration.FileExtensions | 8.0.0 | Microsoft.Extensions.Configuration.Json、Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Configuration.Json | 8.0.0 | Microsoft.Extensions.Configuration.UserSecrets、Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Configuration.UserSecrets | 8.0.0 | Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.DependencyInjection.AutoActivation | 9.3.0 | Microsoft.Extensions.Diagnostics.ResourceMonitoring | 33848 |
| Microsoft.Extensions.DependencyModel | 9.0.0 | Microsoft.EntityFrameworkCore.Sqlite.Core、Serilog.Settings.Configuration | 84232 |
| Microsoft.Extensions.Diagnostics.Abstractions | 9.0.3 | Microsoft.Extensions.Diagnostics、Microsoft.Extensions.Hosting.Abstractions、OpenTelemetry | 31008 |
| Microsoft.Extensions.FileProviders.Abstractions | 9.0.0 | Microsoft.Extensions.Configuration.FileExtensions、Microsoft.Extensions.Configuration.Json、Microsoft.Extensions.Configuration.UserSecrets、Microsoft.Extensions.FileProviders.Physical、Microsoft.Extensions.Hosting、Microsoft.Extensions.Hosting.Abstractions | 22808 |
| Microsoft.Extensions.FileProviders.Physical | 8.0.0 | Microsoft.Extensions.Configuration.FileExtensions、Microsoft.Extensions.Configuration.UserSecrets、Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.FileSystemGlobbing | 8.0.0 | Microsoft.Extensions.FileProviders.Physical | 0 |
| Microsoft.Extensions.Http | 3.1.0 | prometheus-net | 0 |
| Microsoft.Extensions.Logging.Configuration | 8.0.0 | Microsoft.Extensions.Hosting、Microsoft.Extensions.Logging.Console、OpenTelemetry | 0 |
| Microsoft.Extensions.Logging.Debug | 8.0.0 | Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Logging.EventLog | 8.0.0 | Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Logging.EventSource | 8.0.0 | Microsoft.Extensions.Hosting | 0 |
| Microsoft.Extensions.Primitives | 9.0.3 | Microsoft.Extensions.Caching.Abstractions、Microsoft.Extensions.Configuration、Microsoft.Extensions.Configuration.Abstractions、Microsoft.Extensions.Configuration.FileExtensions、Microsoft.Extensions.FileProviders.Abstractions、Microsoft.Extensions.FileProviders.Physical、Microsoft.Extensions.Logging.EventSource、Microsoft.Extensions.Options、Microsoft.Extensions.Options.ConfigurationExtensions | 44344 |
| Microsoft.Extensions.Telemetry.Abstractions | 9.3.0 | Microsoft.Extensions.Diagnostics.ResourceMonitoring | 55352 |
| Microsoft.NETCore.Platforms | 5.0.0 | Microsoft.Win32.SystemEvents、runtime.native.System、System.Collections、System.Diagnostics.Debug、System.Diagnostics.Tracing、System.Drawing.Common、System.Globalization、System.IO、System.Management、System.Reflection、System.Reflection.Extensions、System.Reflection.Primitives、System.Resources.ResourceManager、System.Runtime、System.Runtime.Extensions、System.Runtime.Handles、System.Runtime.InteropServices、System.Runtime.InteropServices.RuntimeInformation、System.Security.AccessControl、System.Text.Encoding、System.Text.Encoding.CodePages、System.Threading.Tasks | 0 |
| Microsoft.NETCore.Targets | 1.0.1 | runtime.native.System、System.Collections、System.Diagnostics.Debug、System.Diagnostics.Tracing、System.Globalization、System.IO、System.Reflection、System.Reflection.Extensions、System.Reflection.Primitives、System.Resources.ResourceManager、System.Runtime、System.Runtime.Extensions、System.Runtime.Handles、System.Runtime.InteropServices、System.Text.Encoding、System.Threading.Tasks | 0 |
| Microsoft.OpenApi | 1.6.23 | Microsoft.AspNetCore.OpenApi、Swashbuckle.AspNetCore.Swagger | 243784 |
| Microsoft.Win32.Registry | 5.0.0 | DnsClient、System.Management | 0 |
| Microsoft.Win32.SystemEvents | 4.7.0 | System.Drawing.Common | 73360 |
| MongoDB.Bson | 3.9.0 | MongoDB.Driver | 569344 |
| MySql.Data | 6.10.7 | OpenTelemetry.Instrumentation.MySqlData | 397312 |
| NLog | 4.7.2 | GameAnalytics.Net.Core.SDK | 813568 |
| OpenTelemetry | 1.15.3 | Grafana.OpenTelemetry.Base、OpenTelemetry.Exporter.Console、OpenTelemetry.Exporter.OpenTelemetryProtocol、OpenTelemetry.Exporter.Prometheus.AspNetCore、OpenTelemetry.Extensions.AWS、OpenTelemetry.Extensions.Hosting、OpenTelemetry.Instrumentation.ElasticsearchClient、OpenTelemetry.Instrumentation.GrpcNetClient、OpenTelemetry.Instrumentation.Wcf、OpenTelemetry.Resources.Container、OpenTelemetry.Resources.Host、OpenTelemetry.Resources.OperatingSystem、OpenTelemetry.Resources.Process、OpenTelemetry.Resources.ProcessRuntime | 251904 |
| OpenTelemetry.Api.ProviderBuilderExtensions | 1.15.3 | OpenTelemetry、OpenTelemetry.Instrumentation.AspNetCore、OpenTelemetry.Instrumentation.EntityFrameworkCore、OpenTelemetry.Instrumentation.Hangfire、OpenTelemetry.Instrumentation.Http、OpenTelemetry.Instrumentation.SqlClient、OpenTelemetry.Instrumentation.StackExchangeRedis | 23552 |
| OpenTelemetry.Extensions.AWS | 1.10.0-beta.1 | OpenTelemetry.Instrumentation.AWS、OpenTelemetry.Instrumentation.AWSLambda | 15872 |
| OpenTelemetry.Instrumentation.AWS | 1.10.0-beta.1 | Grafana.OpenTelemetry | 39424 |
| OpenTelemetry.Instrumentation.AWSLambda | 1.10.0-beta.1 | Grafana.OpenTelemetry | 56320 |
| OpenTelemetry.Instrumentation.Cassandra | 1.0.0-beta.1 | Grafana.OpenTelemetry | 11776 |
| OpenTelemetry.Instrumentation.ElasticsearchClient | 1.0.0-beta.5 | Grafana.OpenTelemetry | 32256 |
| OpenTelemetry.Instrumentation.EntityFrameworkCore | 1.0.0-beta.12 | Grafana.OpenTelemetry | 27648 |
| OpenTelemetry.Instrumentation.GrpcNetClient | 1.9.0-beta.1 | Grafana.OpenTelemetry.Base | 37376 |
| OpenTelemetry.Instrumentation.Hangfire | 1.6.0-beta.1 | Grafana.OpenTelemetry | 15360 |
| OpenTelemetry.Instrumentation.MySqlData | 1.0.0-beta.7 | Grafana.OpenTelemetry | 23040 |
| OpenTelemetry.Instrumentation.Process | 0.5.0-beta.7 | Grafana.OpenTelemetry.Base | 12800 |
| OpenTelemetry.Instrumentation.Quartz | 1.0.0-beta.3 | Grafana.OpenTelemetry | 23552 |
| OpenTelemetry.Instrumentation.Runtime | 1.9.0 | Grafana.OpenTelemetry.Base | 24064 |
| OpenTelemetry.Instrumentation.SqlClient | 1.9.0-beta.1 | Grafana.OpenTelemetry.Base | 36352 |
| OpenTelemetry.Instrumentation.StackExchangeRedis | 1.9.0-beta.1 | Grafana.OpenTelemetry | 36352 |
| OpenTelemetry.Instrumentation.Wcf | 1.0.0-rc.17 | Grafana.OpenTelemetry | 46592 |
| OpenTelemetry.Resources.Container | 1.0.0-beta.9 | Grafana.OpenTelemetry.Base | 13312 |
| OpenTelemetry.Resources.Host | 0.1.0-beta.3 | Grafana.OpenTelemetry.Base | 16384 |
| OpenTelemetry.Resources.OperatingSystem | 0.1.0-alpha.4 | Grafana.OpenTelemetry.Base | 17408 |
| OpenTelemetry.Resources.Process | 0.1.0-beta.3 | Grafana.OpenTelemetry.Base | 9728 |
| OpenTelemetry.Resources.ProcessRuntime | 0.1.0-beta.2 | Grafana.OpenTelemetry.Base | 10752 |
| Pipelines.Sockets.Unofficial | 2.2.8 | StackExchange.Redis | 167424 |
| runtime.native.System | 4.0.0 | System.Runtime.InteropServices.RuntimeInformation | 0 |
| Serilog | 4.2.0 | Serilog.AspNetCore、Serilog.Extensions.Hosting、Serilog.Extensions.Logging、Serilog.Formatting.Compact、Serilog.Settings.Configuration、Serilog.Sinks.Console、Serilog.Sinks.Debug、Serilog.Sinks.File | 161280 |
| Serilog.Extensions.Hosting | 9.0.0 | Serilog.AspNetCore | 35840 |
| Serilog.Extensions.Logging | 9.0.0 | Serilog.Extensions.Hosting | 27648 |
| Serilog.Formatting.Compact | 3.0.0 | Serilog.AspNetCore | 9728 |
| Serilog.Settings.Configuration | 9.0.0 | Serilog.AspNetCore | 70144 |
| Serilog.Sinks.Debug | 3.0.0 | Serilog.AspNetCore | 7168 |
| SharpCompress | 0.48.1 | MongoDB.Driver | 2297856 |
| Snappier | 1.3.1 | MongoDB.Driver | 48640 |
| SQLitePCLRaw.bundle_e_sqlite3 | 2.0.2 | Microsoft.EntityFrameworkCore.Sqlite | 11776 |
| SQLitePCLRaw.core | 2.0.2 | Microsoft.Data.Sqlite.Core、SQLitePCLRaw.bundle_e_sqlite3、SQLitePCLRaw.provider.dynamic_cdecl | 46080 |
| SQLitePCLRaw.provider.dynamic_cdecl | 2.0.2 | SQLitePCLRaw.bundle_e_sqlite3 | 56832 |
| StackExchange.Redis | 2.6.122 | OpenTelemetry.Instrumentation.StackExchangeRedis | 819200 |
| System.Buffers | 4.6.1 | MongoDB.Driver | 0 |
| System.CodeDom | 4.7.0 | System.Management | 181832 |
| System.Collections | 4.0.11 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq、System.Linq.Expressions、System.ObjectModel、System.Text.Encoding.CodePages、System.Threading.Tasks.Dataflow | 0 |
| System.Collections.Concurrent | 4.0.12 | System.Threading.Tasks.Dataflow | 0 |
| System.Collections.Immutable | 1.7.1 | Microsoft.EntityFrameworkCore | 0 |
| System.ComponentModel.Annotations | 4.7.0 | Microsoft.EntityFrameworkCore | 0 |
| System.Configuration.ConfigurationManager | 4.4.0 | MySql.Data | 380360 |
| System.Diagnostics.Debug | 4.0.11 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq、System.Linq.Expressions、System.ObjectModel、System.Threading.Tasks.Dataflow | 0 |
| System.Diagnostics.DiagnosticSource | 10.0.0 | Microsoft.EntityFrameworkCore、Microsoft.Extensions.Diagnostics.Abstractions、Microsoft.Extensions.Logging.Abstractions、OpenTelemetry.Api | 192272 |
| System.Diagnostics.EventLog | 8.0.0 | Microsoft.Extensions.Logging.EventLog | 0 |
| System.Diagnostics.Tracing | 4.1.0 | System.Collections.Concurrent、System.Threading.Tasks.Dataflow | 0 |
| System.Dynamic.Runtime | 4.0.11 | System.Threading.Tasks.Dataflow | 0 |
| System.Globalization | 4.0.11 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq.Expressions、System.Resources.ResourceManager、System.Text.Encoding.CodePages | 0 |
| System.IO | 4.1.0 | System.Linq.Expressions、System.Reflection、System.Reflection.Emit、System.Text.Encoding.CodePages | 0 |
| System.Linq | 4.1.0 | System.Dynamic.Runtime、System.Linq.Expressions、System.Threading.Tasks.Dataflow | 0 |
| System.Linq.Expressions | 4.1.0 | System.Dynamic.Runtime | 0 |
| System.Management | 4.7.0 | CassandraCSharpDriver | 363152 |
| System.Memory | 4.5.5 | K4os.Compression.LZ4、MongoDB.Bson、SQLitePCLRaw.core | 0 |
| System.ObjectModel | 4.0.12 | System.Dynamic.Runtime、System.Linq.Expressions | 0 |
| System.Private.ServiceModel | 4.7.0 | System.ServiceModel.Primitives | 2318920 |
| System.Reflection | 4.1.0 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq.Expressions、System.Reflection.Emit、System.Reflection.Emit.ILGeneration、System.Reflection.Extensions、System.Reflection.TypeExtensions、System.Resources.ResourceManager、System.Runtime.InteropServices、System.Runtime.InteropServices.RuntimeInformation、System.Text.Encoding.CodePages | 0 |
| System.Reflection.DispatchProxy | 4.5.0 | System.Private.ServiceModel | 0 |
| System.Reflection.Emit | 4.0.1 | System.Dynamic.Runtime、System.Linq.Expressions | 0 |
| System.Reflection.Emit.ILGeneration | 4.0.1 | System.Dynamic.Runtime、System.Linq.Expressions、System.Reflection.Emit | 0 |
| System.Reflection.Emit.Lightweight | 4.7.0 | OpenTelemetry.Instrumentation.StackExchangeRedis、System.Linq.Expressions | 0 |
| System.Reflection.Extensions | 4.0.1 | System.Linq.Expressions | 0 |
| System.Reflection.Primitives | 4.0.1 | System.Dynamic.Runtime、System.Linq.Expressions、System.Reflection、System.Reflection.Emit、System.Reflection.Emit.ILGeneration、System.Runtime.InteropServices | 0 |
| System.Reflection.TypeExtensions | 4.1.0 | System.Dynamic.Runtime、System.Linq.Expressions | 0 |
| System.Resources.ResourceManager | 4.0.1 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq、System.Linq.Expressions、System.ObjectModel、System.Runtime.InteropServices.RuntimeInformation、System.Text.Encoding.CodePages、System.Threading.Tasks.Dataflow | 0 |
| System.Runtime | 4.1.0 | System.Collections、System.Collections.Concurrent、System.Diagnostics.Debug、System.Diagnostics.Tracing、System.Dynamic.Runtime、System.Globalization、System.IO、System.Linq、System.Linq.Expressions、System.ObjectModel、System.Reflection、System.Reflection.Emit、System.Reflection.Emit.ILGeneration、System.Reflection.Extensions、System.Reflection.Primitives、System.Reflection.TypeExtensions、System.Resources.ResourceManager、System.Runtime.Extensions、System.Runtime.Handles、System.Runtime.InteropServices、System.Runtime.InteropServices.RuntimeInformation、System.Text.Encoding、System.Text.Encoding.CodePages、System.Threading、System.Threading.Tasks、System.Threading.Tasks.Dataflow | 0 |
| System.Runtime.CompilerServices.Unsafe | 5.0.0 | MongoDB.Bson | 0 |
| System.Runtime.Extensions | 4.1.0 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq、System.Linq.Expressions、System.Text.Encoding.CodePages、System.Threading.Tasks.Dataflow | 0 |
| System.Runtime.Handles | 4.0.1 | System.Runtime.InteropServices、System.Text.Encoding.CodePages | 0 |
| System.Runtime.InteropServices | 4.1.0 | System.Runtime.InteropServices.RuntimeInformation、System.Text.Encoding.CodePages | 0 |
| System.Runtime.InteropServices.RuntimeInformation | 4.0.0 | CassandraCSharpDriver | 0 |
| System.Security.AccessControl | 5.0.0 | Microsoft.Win32.Registry、System.Security.Permissions | 0 |
| System.Security.Cryptography.Cng | 4.7.0 | System.Security.Cryptography.Pkcs | 0 |
| System.Security.Cryptography.Pkcs | 4.7.0 | System.Security.Cryptography.Xml | 0 |
| System.Security.Cryptography.ProtectedData | 4.4.0 | System.Configuration.ConfigurationManager | 56568 |
| System.Security.Cryptography.Xml | 4.7.1 | OpenTelemetry.Instrumentation.Wcf、System.Private.ServiceModel | 0 |
| System.Security.Permissions | 4.7.0 | MySql.Data、System.Security.Cryptography.Xml | 92536 |
| System.Security.Principal.Windows | 5.0.0 | Microsoft.Win32.Registry、System.Private.ServiceModel、System.Security.AccessControl | 0 |
| System.ServiceModel.Primitives | 4.7.0 | OpenTelemetry.Instrumentation.Wcf | 45200 |
| System.Text.Encoding | 4.0.11 | System.IO、System.Text.Encoding.CodePages | 0 |
| System.Text.Encoding.CodePages | 4.0.1 | MySql.Data | 0 |
| System.Text.Encodings.Web | 9.0.0 | Microsoft.Extensions.DependencyModel、System.Text.Json | 141928 |
| System.Threading | 4.0.11 | System.Collections.Concurrent、System.Dynamic.Runtime、System.Linq.Expressions、System.ObjectModel、System.Runtime.InteropServices.RuntimeInformation、System.Text.Encoding.CodePages、System.Threading.Tasks.Dataflow | 0 |
| System.Threading.Tasks | 4.0.11 | System.Collections.Concurrent、System.IO、System.Threading、System.Threading.Tasks.Dataflow | 0 |
| System.Threading.Tasks.Dataflow | 4.6.0 | CassandraCSharpDriver | 0 |
| System.Windows.Extensions | 4.7.0 | System.Security.Permissions | 82160 |
| ZstdSharp.Port | 0.7.3 | MongoDB.Driver | 406016 |
