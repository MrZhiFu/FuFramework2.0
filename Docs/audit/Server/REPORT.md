# Server 全量代码审查报告

> **以下是整改前的基线记录。** 文件编号、行号、风险描述和构建数据均对应 `9b5a6993`。工作区后续已完成分层整改和本机复测。直接跳到 [84 项整改索引](../../Server/服务器整改记录.md)、[最终验收与保留项](../../Server/服务器验收报告.md)、[架构说明](../../Server/服务器架构说明.md)、[自动化测试](../../Server/服务器自动化测试说明.md) 或 [迁移建议](../../Server/服务器后续演进建议.md)。Q02 仍未完全满足。

审查基线为 `9b5a6993`，本地日期为 2026-12-26。首轮审查开始时工作区干净，最近一次触及 Server 的提交为 `41039ddf5`。本报告包含静态审查、独立复核、覆盖复核和隔离环境的构建证据。未修改服务端、配置、客户端或 Git 历史。

## 结论与处置顺序

**不建议仅凭当前构建结果批准上线。** Debug 和 Release 均能生成 32 个项目，但玩家数据、会话切换和停服回存都存在可触发的错误路径。例如服务端收到移除 3 件的请求，库存只有 2 件时会返回错误，查询响应却可能包含 −1，后续回存还可能写入该值。当前 Unity 的使用按钮走另一条请求路径，见 [D01](#d01) 和 [D02](#d02)。另一个例子是成功热更后新桥没有初始化设置，停服时可能在最终保存前抛错。

| 首轮要阻止的结果 | 关键证据 | 可执行的验收标准 |
|---|---|---|
| 扣减失败仍改库存，奖励成功却未到账 | [D01](#d01)、[D03](#d03)、[D04](#d04)、[D05](#d05) | 失败时库存原样保留。离线并发发放 +1、+2 后，10 件应变为 13 件，立即重连和再次读库均一致。 |
| 保存没有成功，业务却继续确认 | [D09](#d09) 至 [D13](#d13)、[O01](#o01) | 首读失败能重试，零命中和批写失败均可见。首次启动、成功热更、停服后回读最终版本。 |
| 并发撞号，队列失去串行保障 | [A01](#a01) 至 [A06](#a06) | 同类 ID 无重复。每项已接收的工作都有完成结果，超时后旧工作不能改写下一项的上下文。 |
| 正常拆包导致断开，大消息不能完整解压 | [N01](#n01) 至 [N03](#n03) | 对相同帧逐字节拆分后只得到一条完整消息。压缩阈值两侧均可往返。 |
| 重登后丢失在线状态，满员或重连路径异常 | [N04](#n04) 至 [N09](#n09)、[N15](#n15)、[N16](#n16) | 两个连接交替登录及断开后只保留新会话，在线统计与实际一致。原生和 WebGL 各自连接正确端点。 |
| 部署显示成功却缺少必需服务，配置内容进入日志 | [O02](#o02) 至 [O09](#o09) | 空目录部署有确定结论，必需依赖失败不能就绪，日志只出现允许字段，已暴露的有效凭据完成轮换。 |

### 结果怎样读

共 **80 组已确认事项**，其中 77 组为行为、契约或运维问题，3 组为规范及工程一致性问题。另有 **4 个待验证问题**。分组按可共同验收的主题，相关调用方不重复计数。一组可能包含多个相近表现。**确认的是写明条件下的代码行为，不代表生产已发生 80 次事故。** 下文把未被现有业务调用的公共接口、实测产物和依赖环境的后果分别标出。

| 领域 | S0 | S1 | S2 | S3 | 待验证 | 合计 |
|---|---:|---:|---:|---:|---:|---:|
| [玩家数据与业务一致性](#group1) | 0 | 11 | 2 | 0 | 0 | 13 |
| [Actor、异步与调度](#group2) | 0 | 6 | 6 | 1 | 0 | 13 |
| [会话、网络与协议](#group3) | 0 | 7 | 7 | 2 | 0 | 16 |
| [启动、热更、部署与运维](#group4) | 0 | 8 | 5 | 1 | 0 | 14 |
| [通用工具与基础库](#group5) | 0 | 0 | 18 | 3 | 0 | 21 |
| [规范与工程一致性](#group6) | 0 | 1 | 1 | 1 | 0 | 3 |
| [待验证事项](#group7) | 0 | 0 | 0 | 0 | 4 | 4 |
| **合计** | 0 | 33 | 39 | 8 | 4 | 84 |

- S0 指已能证明的整体不可用或大范围不可恢复损坏。此次没有足够证据认定此级别。S1 为关键路径错误、数据风险或生命周期失效。S2 为有条件的局部故障、通用接口错误或可维护性问题。S3 为诊断、规范和低影响问题。等级是本文的工程判断，与仓库规范是否阻塞提交分别记录。
- 建议按风险分批处理。第一批覆盖 D01–D07、D09–D12、A01–A06、N01–N02、N04–N06、N08、O01–O03、O05、O06、O08–O10 以及 Q01，为每项留下最小回归用例。WebGL 是交付目标时将 N16 同批验证。
- 第二批统一协议和配置契约，补齐回收、容量、监控及数据回读。最后按实际调用关系处理工具库和未接入接口，数值库先建边界测试再改实现。不得将通用库的静态例子直接当成正在发生的游戏故障。
- 可先看 [33 组 S1 的触发条件](#s1-paths)，再按编号查证据。每项末尾的建议及验收场景均列作后续工作。本次没有实施修复或运行这些新场景。可从[全量清单](#coverage)按文件或编号反查。证据链接指向仓库相对位置，行号以本次基线为准。

<a id="s1-paths"></a>

## S1 触发条件速查

本轮按原清单重新核对 694 个文件的路径及内容摘要，均与 `9b5a6993` 基线一致。下表把 33 组 S1 各列一次。点击编号可查看源码和验收场景。表中条件来自静态调用链，未统计线上发生频率。复核补充的证据归入原问题组，未重复计数。

| 入口或场景 | 编号 | 什么情况下会出问题 | 验证时看什么 |
|---|---|---|---|
| 背包移除 | [D01](#d01) | 服务端收到不足额扣减或批量中途失败。未见当前 Unity 业务主动发送移除请求。 | 失败前后的完整背包、下一次回存和重新读库 |
| 背包使用 | [D02](#d02) | 界面按整堆使用，刚好用尽会留下零值。客户端数量过期等情况才可能超量。 | 服务端字典的键和值，不能只看图标消失 |
| HTTP 道具发放 | [D03](#d03)、[D04](#d04)、[D05](#d05) | 会话与 Actor 存活状态不同步，或两个离线请求交错读写。 | 见下方[四种组合](#delivery-states)，同时核对回执、缓存和数据库 |
| 登录与注册 | [D06](#d06)、[D07](#d07) | 角色查无记录，或同名账户与本次口令不匹配。实际能否写入重复账号取决于索引。 | 请求、会话、回包、在线集中的 ID 及实际记录数 |
| 状态加载和保存 | [D09](#d09)、[D10](#d10)、[D12](#d12) | 首读异常、写入异常或更新已确认但命中零条。新状态第一次写入就可能零命中。 | 空背包与读取失败能否区分，成功响应后立即回读 |
| 首次判定数据是否改变 | [D11](#d11) | 未建立加载快照的对象被修改后才首次判定。当前账户查询只读。 | 区分普通组件加载与无快照对象更新已有记录 |
| 注册或建角并发 | [A01](#a01) | 同类 ID 在锁内递增、锁外取值，两个分配过程交错。 | 在写库前先查分配结果是否重复 |
| 午夜跨天 | [A02](#a02) | 定时器成功触发，驱动 Actor 等待自己队尾的工作。 | 驱动队列、同队列的回存和停服等待耗时 |
| 队列取消或拒收 | [A03](#a03) | 入队时令牌已取消或队列拒收。未见现有业务主动传入预取消令牌。 | 调用方拿到的任务最终有无结果 |
| 消息处理与异常 | [A04](#a04)、[A05](#a05)、[A06](#a06) | 组件消息超时、已入队工作抛错、首条消息等待异步初始化。 | 旧工作是否仍写状态，外层何时完成，后包能否先入队 |
| TCP 收包 | [N01](#n01) | 过滤器拿到不足 4 字节的长度头，或有完整长度头却缺少剩余帧数据。 | 控制过滤器每次实际可读的字节数，不能只控制发送次数 |
| 长连接压缩 | [N02](#n02) | 序列化正文大于 512 字节。服务端输出未收尾，双端封装也不一致。 | 分别从客户端和服务端发起，逐字节比对对端解压结果 |
| 登录替换与踢下线 | [N04](#n04)、[N05](#n05)、[N06](#n06) | 重复绑定、旧连接退出事件迟到，或会话被移除后连接仍在发心跳。 | 同时查看会话表、在线角色集合和底层连接 |
| 并发心跳 | [N08](#n08) | 不同连接在编码前交错修改共享回复对象。 | 逐连接核对心跳编号与时间戳 |
| WebGL 或强制 WebSocket | [N16](#n16) | 选服与重连沿用 TCP 地址。原生 TCP 不受此项影响。 | 登录及重连最终传入的协议和端口 |
| 热更与停服 | [O01](#o01)、[O02](#o02) | 成功换桥后停服可能中断。加载返回失败时旧桥仍在，接口却报成功。 | 分别核对当前模块版本、退出顺序及最终存档 |
| 启动和发布 | [O03](#o03)、[O05](#o05)、[O06](#o06) | 数据库返回失败、端口预检失败、要求指定地址，或只带入口发布物且未提供热更模块。 | 实际就绪的服务、监听地址与挂载后的文件 |
| 账户与配置 | [O08](#o08)、[O09](#o09) | 源码和部署文件有固定配置值，注册时原值进入实体，启停日志可带出配置内容。 | 只检查字段流向和脱敏结果，未核实生产凭据及日志留存 |
| 异常处理 | [O10](#o10) | 含未配对花括号的异常文本进入字符串格式化重载。 | 原异常是否可见，后续排队工作能否完成 |
| 连接关闭与热更清理 | [Q01](#q01) | 发送中关闭连接，或旧模块的延迟清理尚未执行就退出。 | 发送有局部超时，仍需分别检查关闭取消和清理任务的归属 |

<a id="delivery-states"></a>

### 同一条发奖请求，为什么需要检查四种组合

以给角色增加 1 件有效道具为例。[发放入口](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L28)先查会话，再按会话是否为空选择执行路径。[会话查询](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L63)即使发现角色 Actor 已不存在，仍会返回会话。下表假定检查期间状态没有再次切换。

| 角色会话 | 玩家 Actor | 实际路径 | 回执之外还需核对 |
|---|---|---|---|
| 有 | 有 | [在线投递](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L50)后修改背包，先通知再保存。 | 执行抛错或保存失败可能仍返回成功。必须回读，见 [A05](#a05)、[D10](#d10)。 |
| 有 | 无 | [投递返回 false](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L124)，[处理器直接回成功](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L57)，未走离线写库。 | 在没有其他写入时，原有 10 件仍是 10 件，见 [D03](#d03)。 |
| 无 | 有 | [离线写库](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L65)绕过已加载的背包。 | 数据库已变为 11 件，缓存仍可能是 10 件。再查回存后的数量，见 [D05](#d05)。 |
| 无 | 无 | 从库里读完整背包，修改后整份保存。 | 再并发发 2 件，若两次均读到 10 件，最后可能为 11 或 12 件，期望为 13 件，见 [D04](#d04)。 |

**最小回归顺序**　每轮先把库存重置为 10 件，记录角色、会话、Actor 与背包是否已加载。每次只改变一个条件，分别采集发放响应、内存数量、立即读库值、一次定时回存后的读库值。对首次没有背包文档的角色另做一次断线发放，覆盖 [D05](#d05) 的空缓存情形。以上均为待执行的验收场景。

## 范围与架构

共有 2,136 个物理文件。排除 bin 737 个、obj 697 个、.idea 7 个及本机用户设置 1 个，余下 **694 个**与 Git 清单逐项一致。共 690 份文本、139,168 个物理行，计入没有末尾换行的最后一行。3 份配置二进制和 1 张图片单列。C# 共 651 个文件、138,380 行。

| 分类 | C# 文件 | 物理行 | 方法与边界 |
|---|---:|---:|---|
| 顶层六工程非生成部分 | 66 | 3,855 | 业务、启动、代理生成、配置接入、协议接入。含 6 个全文被注释的文件。 |
| 框架核心及服务 | 171 | 19,302 | Actor、网络、持久化、监控、启动、日志等逐文件审查。 |
| Utility | 52 | 81,037 | 工具类与算法入口。FP.cs 占 63,154 行，三张表各 205,887 项，核对数量、端点及单调性，未逐值校准精度。 |
| 协议及表生成物 | 22 | 1,842 | 16 份表代码、5 份协议、1 份 ID 常量。检查生成结构、输入数据和调用契约。 |
| 内嵌 ProtoBuf.Net 及 SuperSocket | 340 | 32,344 | 分别 104 和 236 个文件。逐文件清点、机械扫描，追踪实际序列化、分帧、收发和关闭边界。未逐方法审计第三方内部算法。 |
| 工程及其他 | — | 788 | 32 个项目文件、7 个其他文本文件。配置数据和图片不计文本行。 |

“手写”是上述前三行合计 289 份非生成、非内嵌代码的统计标签，包含引入后在仓库维护的框架，不判断原创归属。`git log -50 -- Server` 实得 24 次提交，覆盖 2025-05-23 至 2026-11-26，其中 2026 年 10 月 10 次、11 月 7 次。按标题前缀 `fix` 或 `[AI]fix` 及中英文冒号计 6 次，占 25%。历史包括框架引入和重命名，缺少同口径的历史缺陷数，因此不能用这个比例推断本次 80 组发现是否异常。

### 依赖与调用路径

- 32 个项目均面向 .NET 8。63 条 ProjectReference 包含 1 条分析器引用，静态项目图没有环。按名称去重有 45 个直接包引用。框架没有静态反向引用上层业务项目。Launcher 引用 Apps、Config、Proto、GameAnalytics 和 StartUp，Apps 再引用 Core、Proto 与 Monitor。Hotfix 编译时依赖 Launcher，运行时由入口加载热更 DLL，这层动态关系影响部署和停服。
- 启动从 [Program.cs](../../../Server/FuFramework.Launcher/Program.cs#L9) 到 GameApp.Entry，经过数据库、组件注册、热更桥、配置、网络与全局组件。消息由 SuperSocket 交给分帧器和解码器，热更处理器转交 Actor 队列。玩家数据经 StateComponent、GameDb 和 MongoDbService 落库，定时回存和退出回存使用批写。观察重点是每次交接时谁能报告失败、谁仍持有可写状态。
- 配置和协议输入由 [配置生成脚本](../../../Config/gen-server-bin.bat#L32)及[协议导出脚本](../../../Protobuf/Proto2CsExport-All.bat#L34)提供。客户端仅作为契约对照。未对整个 Unity 客户端作审查，也没有重新导出生成物。
- 审查合并了业务、运行时、工具与接入三批记录，独立复核按候选清单重走调用链，另行核对覆盖盲区。检查覆盖架构、业务、并发、数据、通信、防护规范、容错、性能、生命周期、扩展性、代码规范、工程与运维。防护部分限于常规代码及配置管理，未连接真实服务、验证凭据或进行主动安全测试。

## 验证证据

在忽略目录 `Unity/.unity/server-audit-9b5a6993/` 内复制 694 个文件做隔离验证，未复用原 Server 的 bin 或 obj。使用 .NET SDK 8.0.401 和本地 NuGet 缓存。日志及临时清单只保存在本机，未写入版本库。核验后在隔离副本中分别执行了 Debug 和 Release 的 dotnet clean。该目录仍保留本地源码副本、发布结果、临时检查文件、部分构建缓存和生成器输出样本，按原始源码的访问范围管理。未启动 Unity、游戏服、数据库或容器。未进行握手、负载、故障注入、真实停服回存或长稳测试。

| 项目 | 观察结果 | 本机证据 |
|---|---|---|
| 清单与内容一致性 | 694 份输入，报告生成时重新检查 SHA-256 与磁盘文件对应 | inventory.tsv |
| 离线还原 | 32 个项目，使用本机包缓存，未作在线包审计 | restore.log |
| Debug / Release | 各有 32 个构建输出、21 个警告、0 个错误。两组警告类型相同，未重复计数。 | Debug.log、Release.log |
| 现有测试 | dotnet test Server/Server.sln --no-restore --no-build 返回 0，仅执行 VSTest 目标。未发现测试工程、常用用例声明或 TRX 结果，**没有可报告的已通过用例**。TestHttpHandler 是 HTTP 处理器。 | test.log |
| 编译与生成器 | 保存实际编译器参数，再按每项目引用与条件编译符号重建 Debug 语义模型。651 个源文件均绑定，未出现绑定错误。生成了背包、宠物、玩家、服务器 4 个代理包装类。 | capture.log、binding.log、mechanical.tsv，wrappers/ 中保留的四个代理文件 |
| 独立发布 | 以 Release 发布 Launcher 且 UseAppHost=false。published/Data 有 3 个 bytes，published 内未找到热更 DLL，完整解决方案另在 Server/bin/app/hotfix 下生成该 DLL。 | publish.log、artifacts.tsv |
| 契约比对 | 23 条消息 ID 表达式、25 个协议类的 55 个 ProtoMember 字段及 HTTP 信封三字段一致。按生成字段读取配置数据至文件末尾，成就 2 行、全局 1 行、物品 12 行，ID 10001 至 10012。 | 仓库内两端生成物与 Server/FuFramework.Config/Data/ |
| 依赖契约 | [客户端 SharpZipLib](../../../Unity/Assets/3rdPlugins/Plugins/ICSharpCode.SharpZipLib.dll) 与本机 1.4.2 包的 netstandard2.0 程序集 SHA-256 一致。该包 XML 第 2256–2259、2274–2277 行说明 GZip 收尾，第 4935–4939、5736–5739 行说明 Zlib 封装选项和默认解压要求。另核对无参构造传入的封装选项。MongoDB.Entities 24.1.1 本地 XML 文档 3054–3058 行描述整实体保存。 | 本机 NuGet 包缓存，结合 N02 和 D04 的源码 |

编译警告分布为 CS8632 × 6、CS0618 × 4、NETSDK1206 × 3、CS0108 × 3，CS0675、CS0809、CS0219、CS0649、CS4014 各 1。CS0675 对应 U01，CS4014 对应 Q01。三张生成表的 `_loadFunc` 隐藏基类成员。NETSDK1206 指向 SQLitePCLRaw 的 alpine-x64 资源，仅作目标运行时兼容性提示，不据此认定容器启动失败。

### 复核后排除或收窄的判断

| 原判断 | 裁决与反证 |
|---|---|
| 测试命令为零退出，所以业务测试已通过 | 不成立。只有解决方案目标完成记录，没有测试运行结果。 |
| 线上定时保存必漏每批第 1001 个角色 | 不成立。A09 涉及旧接口，GlobalTimer 第 58 行调用的是 StateComponent.TimerSave。 |
| 每次热更都会清空配置 | 不成立。O07 的二次加载缺陷成立，但当前重载分支在启动加载前返回。 |
| 数据库首次更新零命中意味着永久丢档 | 证据不足。定时批量 upsert 仍可能补写，实际持久化窗口列入 V04。 |
| 构建产物全部缺失热更 DLL | 不成立。完整解决方案会产出，单独发布 Launcher 才存在 O06 的交付条件。 |
| RPC 停止后永远无法完成 | 仅能确认 N11 未即时结算。RpcData 终结器可能晚些取消。 |
| 相同协议 ID 就能保证业务消费 | 不成立。N15 检查了类型注册和业务绑定两条路径。 |

<a id="findings"></a>

## 已确认事项与验收建议

各条依次给出证据、成立条件及影响、建议与验收方法。小节中的行号链接可以直接定位源码。

<a id="group1"></a>

## 1 玩家数据与业务一致性

<a id="d01"></a>

### D01 · S1　扣减失败仍然修改库存

[BagComponentAgent.cs:86–122](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L86)、[ReqRemoveItemHandler.cs:19–31](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqRemoveItemHandler.cs#L19)、[BagComponentAgent.cs:181–186](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L181)、[BagState.cs:12–27](../../../Server/FuFramework.Apps/Player/Bag/Entity/BagState.cs#L12)

先执行减法，再检查余量。以物品 10001 为例，库存 2 扣 3 会返回错误，紧接着读取同一份服务端背包可见 −1。批量操作前几项也不会回滚。

**错误能持续多久**　[扣减分支](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L107)在负数时提前返回，跳过本次写入，缓存里却已留下 −1。[同一个状态对象](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L158)仍由组件保管。若下次检查前没有修正，且[内容变化被识别](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L37)，[定时回存](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L58)可在 Actor 存活时[对整份状态拍快照](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L250)，正常停服也有[独立的保存分支](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L228)。[批写](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L293)成功后，负值可以留在数据库。当前 Unity 业务未见主动发出 `ReqRemoveItem`，不能据此断言玩家已经遇到负库存。

**建议与验收**　先核对全部物品、数量和余量，再统一提交。单项不足、第二项不足和第二项缺失时，断言失败前后整包一致。

<a id="d02"></a>

### D02 · S1　超量使用返回成功，用尽却留下零值

[BagComponentAgent.cs:132–172](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L132)、[ReqUseItemHandler.cs:17–30](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqUseItemHandler.cs#L17)、[BagComponentAgent.cs:186](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L186)

库存 2 使用 3 时删除物品、返回 0，未设置失败码。恰好使用 2 时跳过删除分支，查询仍含数量为 0 的键。

**实际界面路径**　[使用按钮](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompBagItemInfo.cs#L86)检查数量为正并防止重复点击，按所选整堆数量[发送使用请求](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L90)。两端均为 2 件时会走“恰好用尽”分支。服务端只有 2 件但客户端仍保留 3 件时才会走上述超量示例。客户端[按通知移除非正数](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L43)，[全量刷新也只保留正数](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L71)，所以界面看不到该物品，并不能证明服务端已删除键。

**建议与验收**　统一扣减语义。分别覆盖数量 1、2、3，校验回包、通知、缓存与存档。

<a id="d03"></a>

### D03 · S1　道具没有投递也进入成功列表

[ReqPlayerSendItemHttpHandler.cs:28–59](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L28)、[SessionManager.cs:63–71](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L63)、[ActorManager.cs:122–131](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L122)

会话尚在但 Actor 已回收时，查找的两个分支都返回会话。投递返回 false，HTTP 仍把通过配置检查的物品放进成功结果，没有进入离线写库分支。

**会话仍在的例子**　玩家 Actor [默认开启空闲回收](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L71)。客户端默认[每 5 秒](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.Const.cs#L49)尝试[发送心跳](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.HeartBeat.cs#L39)，服务端[在心跳分支直接返回](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L71)，仅[更新连接时间并回应](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByHeart.cs#L20)。若没有其他业务刷新 [Actor 活跃时间](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L176)，超过 15 分钟且[组件状态已保存](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L108)，[下一次空闲检查](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L252)就可能移除 Actor。测试时应先确认连接仍在且 Actor 已移除，再发放。15 分钟是检查条件，实际回收由[定时循环](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L58)调度。

**建议与验收**　把未接收、执行失败和已保存分开。让 Actor 在会话查找后退出，核对回执和实际库存。

<a id="d04"></a>

### D04 · S1　离线发放并发覆盖，创建时间被重写

[ReqPlayerSendItemHttpHandler.cs:65–91](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L65)、[GameDb.cs:183–186](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/GameDb.cs#L183)、[MongoDbService.cs:111–115](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L111)

两个请求均读到 10，分别加 1 和 2 后各保存整份状态。后一次若写 12，先一次的 1 就丢了。保存入口还会重设 CreateTime。

**建议与验收**　按角色串行发放，或做原子增量与并发冲突检测。用同步屏障让两次读取都完成再保存，预期为 13 且创建时间不变。

<a id="d05"></a>

### D05 · S1　掉线后发放绕过仍存活的背包缓存

[SessionManager.cs:110–115](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L110)、[PlayerComponentAgent.cs:16–23](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L16)、[ActorManager.cs:252–265](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L252)、[ReqPlayerSendItemHttpHandler.cs:65–88](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L65)、[Actor.cs:141–147](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L141)、[StateComponent.cs:171–177](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L171)、[BagComponentAgent.cs:183–186](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L183)

先打开背包再断线，组件在回收前仍保有旧对象。离线发放改了数据库，立即重连会复用已激活的组件，读到旧值。后续整包写回还可能覆盖奖励。

**无需重连也可能覆盖**　已有角色首次查背包时没有文档。[按 ID 查询](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L506)新建空对象，记录为新状态，[首次检查会判为需要保存](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L24)。若玩家此时断线，离线发放先把 1 件奖励写入库，原 Actor 仍持有空背包。[定时循环先保存再检查回收](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L58)，[按 ID 整份替换](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L257)并[成功写入](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L293)后，库存可能从 1 回到 0。此前缓存已保存且没有再改变时，判定可跳过旧对象，不能把每次断线都算作覆盖。

**建议与验收**　为同一角色保留单一写入顺序。验收包含断线、离线发放、立即重连、查询、再保存和重新读库。

<a id="d06"></a>

### D06 · S1　找不到角色时仍可组装登录成功响应

[PlayerComponent.cs:15–18](../../../Server/FuFramework.Apps/Player/Player/Component/PlayerComponent.cs#L15)、[GameDb.cs:159–162](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/GameDb.cs#L159)、[MongoDbService.cs:527–545](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L527)、[ReqPlayerLoginHandler.cs:13–21](../../../Server/FuFramework.Hotfix/Logic/Player/Login/ReqPlayerLoginHandler.cs#L13)、[PlayerComponentAgent.cs:31–60](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L31)

按条件查询默认创建临时状态并重新分配 ID。登录处理器先将请求 ID 设为 Actor 和频道标识，后续会话及 PlayerInfo 使用返回 ID，在线集仍用 ActorId，三处可能指向不同角色。

**两个查询的差别**　例如列表中的角色在登录前已不存在。首次激活组件时，[按请求 ID 读取](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L158)会[用原 ID 创建空状态](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L506)并缓存。随后登录逻辑[按条件再次查询](../../../Server/FuFramework.Apps/Player/Player/Component/PlayerComponent.cs#L18)，再次未命中会[分配新 ID](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L535)。即使登录响应使用新 ID，原 ID 的空状态仍可能经[批量回存](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L263)写回原 ID。此处只推演数据库中确实没有该记录的情况。[选角界面](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerList.cs#L104)校验当前列表，[重连](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ReconnectManager.cs#L136)复用上次 ID，[接收端](../../../Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs#L68)检查错误码及角色信息是否为空，未比较请求和返回的 ID。

**建议与验收**　登录只读查询，未命中返回明确失败并清理暂存绑定。验证已存在与已删除角色，成功时所有标识一致。

<a id="d07"></a>

### D07 · S1　已有同名账号也可能进入注册分支

[ReqUserLoginHttpHandler.cs:25–38](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L25)、[ReqUserLoginHttpHandler.cs:49–60](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L49)、[MongoDbService.cs:478–485](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L478)、[MongoDbService.cs:527–535](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L527)

查询同时匹配账号及口令，未匹配就分配新 ID 并尝试创建。两次并发首次登录也没有按用户名串行。单结果查询遇到多条匹配会抛错。实际索引影响见 V01。

**建议与验收**　按账号唯一键区分登录失败和创建，原子创建并处理唯一冲突。测试同名未匹配及两个首次请求。

<a id="d08"></a>

### D08 · S2　增减道具响应字段未填，扣减未发变更通知

[BagComponentAgent.cs:24–38](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L24)、[BagComponentAgent.cs:86–123](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L86)、[ReqAddItemHandler.cs:19–32](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqAddItemHandler.cs#L19)、[ReqRemoveItemHandler.cs:19–31](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqRemoveItemHandler.cs#L19)、[Bag.cs:144–149](../../../Server/FuFramework.Proto/Proto/Bag.cs#L144)、[Bag.cs:185–190](../../../Server/FuFramework.Proto/Proto/Bag.cs#L185)

两个响应声明 ItemDic，成功路径未赋值。增加时另发通知，移除时没有同等通知。尚无证据证明现有 UI 一定显示错误。

**建议与验收**　明确增量或最终值的契约。对添加和移除分别比对响应、推送与随后全量查询。

<a id="d09"></a>

### D09 · S1　组件读取失败后仍被视为已激活

[BaseComponent.cs:68–71](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/BaseComponent.cs#L68)、[StateComponent.cs:145–177](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L145)、[Actor.cs:139–175](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L139)

父类先置 IsActive，子类再读数据。读取抛错后 Actor 记录异常并继续调用代理，随后直接返回。再次获取时会跳过激活，State 仍可为空。

**玩家看到什么**　[查询背包](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqBagInfoHandler.cs#L16)在组件状态为空时[直接跳过字典赋值](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L183)，[响应默认字典为空、错误码为 0](../../../Server/FuFramework.Proto/Proto/Bag.cs#L55)。如果响应正常送达，[客户端会清空本地背包](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L68)。这能解释读取失败后界面变空，尚无证据说明库里的物品被删除。

**建议与验收**　在读库成功后发布可用状态，失败回滚并向等待方报告。模拟首读失败、第二次读成功及两个并发获取。

<a id="d10"></a>

### D10 · S1　保存失败缺少可观察的失败结果

[StateComponent.cs:194–215](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L194)、[BagComponentAgent.cs:72–77](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L72)、[ReqAddItemHandler.cs:19–32](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqAddItemHandler.cs#L19)、[StateComponent.cs:228–233](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L228)、[StateComponent.cs:290–315](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L290)、[GlobalTimer.cs:89–96](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L89)

增加库存先发通知，单笔保存异常仅写日志，外层仍可能回成功。停服传入 force=true，关服分支仍按脏标记跳过对象，批写异常也不阻止关闭数据库、记录完成。跳过未改变对象本身不证明丢失数据。

**建议与验收**　区分已受理与已持久化，保存失败保留待写状态并报告失败。模拟单笔失败、批次失败和强制停服，核对重试与成功日志。

<a id="d11"></a>

### D11 · S1　未建立原始快照时首次修改可被跳过

[MongoDbService.cs:478–485](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L478)、[MongoDbService.cs:498–515](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L498)、[MongoDbService.cs:527–544](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L527)、[BaseCacheState.cs:81–84](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/BaseCacheState.cs#L81)、[BaseCacheState.cs:117–122](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/BaseCacheState.cs#L117)、[StateHash.cs:24–43](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L24)、[MongoDbService.cs:721–733](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L721)

查询参数 isCreateIfNotExists=false 直接返回，缺少加载回调。修改后首次检查才用当前对象生成基线，再与同一份内容比较，稳定且非零时跳过写入。新建同 ID 对象更新已有记录也有此条件。当前账号查询仅作读取。

**建议与验收**　查询命中即初始化基线，显式更新不依赖未知基线。分别测试两种查询参数及新对象覆盖已有 ID 后的回读。

<a id="d12"></a>

### D12 · S1　更新只检查数据库确认，未核对实际命中

[MongoDbService.cs:721–733](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L721)、[MongoDbService.cs:741–766](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L741)、[StateComponent.cs:238–240](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L238)、[StateComponent.cs:266–269](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L266)、[ServerComponentAgent.cs:16–20](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L16)

按 ID 的更新只看 IsAcknowledged，零匹配仍可调用保存回调。批量方法返回入队数量。新状态首次写入可能要等定时批量 upsert 才真正插入。

**建议与验收**　新建与更新采用明确语义，检查命中及插入数量。对空集合首次写、记录已删除和批量部分匹配做立即回读。

<a id="d13"></a>

### D13 · S2　成功写入后可能立即再次判脏

[MongoDbService.cs:723–730](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L723)、[MongoDbService.cs:750–764](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L750)、[BaseCacheState.cs:45–50](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/BaseCacheState.cs#L45)、[CacheState.cs:16–18](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/CacheState.cs#L16)、[StateHash.cs:37–55](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L37)

先计算待保存摘要，再改更新时间和更新次数。完整 BSON 包含这些字段，保存后登记的仍是修改前的摘要。没有新业务写入也会再次进入保存路径。

**建议与验收**　把摘要与实际提交版本对应。单笔和批量保存后马上判脏应为假，写入期间的新变更仍需保留。

<a id="group2"></a>

## 2 Actor、异步与调度

<a id="a01"></a>

### A01 · S1　并发分配可能得到相同 ID

[ActorIdGenerator.cs:108–128](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L108)、[ActorIdGenerator.cs:136–161](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L136)、[ActorIdGenerator.cs:169–198](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L169)、[ReqPlayerCreateHttpHandler.cs:45–53](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerCreateHttpHandler.cs#L45)、[ReqUserLoginHttpHandler.cs:36–37](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L36)

甲线程在锁中递增后暂停。乙线程分配同类 ID，甲随后在锁外读取乙的秒值和序号。两者可以返回相同 ID，影响建角和注册。最终写库结果取决于写入顺序。

**建议与验收**　锁内一次性取值并形成结果。用两个同模块调用交错执行，验证唯一性及跨秒边界。

<a id="a02"></a>

### A02 · S1　午夜跨天向正在等待的单线程队列再次投递

[ServerComponentAgent.cs:16](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L16)、[ServerComponentAgent.cs:166–170](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L166)、[QuartzTimer.cs:49–52](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L49)、[BaseComponentAgent.cs:115–118](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs#L115)、[WorkerActor.cs:58–61](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L58)、[ActorManager.cs:373–427](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L373)、[GlobalConst.cs:121](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalConst.cs#L121)

驱动 Actor 的类型为 129。先直接执行驱动的跨天逻辑，第一轮遍历其他全局对象，第二轮选中全部类型大于 128 的对象，包含驱动自己。当前回调占着队列等计数，正常空载下可等到约 120 秒上限。未见具体跨天奖励实现。

**启动与等待范围**　[首次启动](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByEntry.cs#L19)会[激活全局组件](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/ComponentRegister.cs#L103)。[定时回调](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L49)经 `Tell` [生成新调用链并入队](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L252)。当已加载的全局 Actor 只有一个且类型为 129 时，第二轮等待的工作数为 1，完成数为 0，当前回调没有结束，队尾的自己就无法执行。两轮都从[同一时刻](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L375)计时，第二轮阈值为 120 秒，不能再加上第一轮的 60 秒。[玩家跨天已先投递](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L353)。会跟着等待的是排在同一队列后面的工作，例如[定时回存取快照](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L252)和[停服等待队列清空](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L217)。未证明全服阻塞或重复发奖。

**建议与验收**　每个类型仅进入一轮，避免等待自身队尾。用虚拟时钟和单个驱动验证次数及完成耗时。

<a id="a03"></a>

### A03 · S1　取消入队后返回的任务可能一直等待

[WorkerActor.cs:148–149](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L148)、[WorkerActor.cs:174–175](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L174)、[WorkerActor.cs:199–200](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L199)、[WorkerActor.cs:225–226](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L225)、[WorkerActor.cs:286–287](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L286)、[WorkerActor.cs:316–317](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L316)、[WorkerActor.cs:357–358](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L357)、[WorkerActor.cs:386–387](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L386)

八处忽略 ActionBlock.SendAsync 的接收结果，另行返回包装器的完成任务。入队前令牌已经取消时工作不会执行，完成源也没有其他结算路径。

**调用边界**　未见现有业务主动传入预取消令牌。另一个需验证的条件是队列因异常停止接收。若 [O10](#o10) 中的二次异常从[异步包装器](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L43)抛出，[队列执行入口](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L99)只捕获超时异常。此后若队列拒绝[新工作](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L357)，调用方仍可能一直等待。验收时应分别观察前一项的完成状态、队列故障和下一项的完成状态。

**建议与验收**　把取消、拒收与异常传递至同一完成源。各重载传预取消令牌，在限定时间内断言取消完成。

<a id="a04"></a>

### A04 · S1　超时放行下一项，旧任务仍能修改同一 Actor

[WorkerActor.cs:99–110](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L99)、[ActionAsyncWrapper.cs:36–50](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L36)、[WorkWrapper.cs:46–57](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkWrapper.cs#L46)、[WorkerActor.cs:70–92](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L70)、[BaseComponentHandler.cs:58–61](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L58)

WaitAsync 到期仅停止等待并强制完成外层。旧工作仍可运行，其 finally 还会把新工作使用的 CurrentChainId 清零，破坏串行与同链判断。组件消息默认超时 30 秒。

**30 秒的适用范围**　[消息入口](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L526)向组件传入该默认值。例如[角色登录查库](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L33)超时后若继续完成，仍可能更新会话、发送响应并登记在线。直接经 [ActorManager 投递](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L130)使用的是 [Actor.TimeOut](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L24)，不能将 30 秒用于所有队列操作。

**建议与验收**　让工作协作取消并完成清理后交接，迟到清理先确认归属。挂起甲直至超时，再启动乙并放行甲，核对写入顺序及链 ID。

<a id="a05"></a>

### A05 · S1　入队执行抛错仍以成功或默认值完成

[ActionAsyncWrapper.cs:41–50](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L41)、[ActionWrapper.cs:41–50](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionWrapper.cs#L41)、[FuncAsyncWrapper.cs:43–52](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncAsyncWrapper.cs#L43)、[FuncWrapper.cs:43–52](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncWrapper.cs#L43)、[WorkerActor.cs:286–290](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L286)、[ActorManager.cs:122–131](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L122)

包装器记录异常后设置成功或默认结果，ActorManager 还会返回 true。同链直接调用却会抛出异常。道具发放调用方无法据此区分异常与完成。

**发奖路径**　[在线发放](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L50)已成功投递，若遇到 [D09](#d09) 留下的空状态，[读取物品字典](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L54)会抛错。日志记录正常时，[包装器仍完成任务](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L43)，[投递方返回 true](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L130)，[HTTP 返回成功](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L91)。这和 [D03](#d03) 的差别是工作已开始执行。

**建议与验收**　区分入队成功和工作完成，统一两条路径异常语义。让同一委托分别直接执行和排队抛错。

<a id="a06"></a>

### A06 · S1　消息处理入口等待不到异步初始化结束

[AppStartUpHotfixGameByMain.cs:89–97](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L89)、[AppStartUpBase.cs:526–533](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L526)、[BaseComponentHandler.cs:42–61](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L42)、[AppExitHandler.cs:49–56](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppExitHandler.cs#L49)

Task.Run 接到 Action，内部为 async void。首次组件加载遇到未完成的等待时，外层就能返回，后续异常也不在返回任务内。处理器内部仍是先 Init 后 InnerAction。

[同一连接的收包循环](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SuperSocketService.cs#L368)等待的是外层任务。若第一条消息在[加载组件](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L48)时挂起，第二条消息的初始化先完成，就可能先入队。即便初始化同步完成，[投递入口](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L58)也不会等待 Actor 内部工作执行完毕。

**建议与验收**　使用可等待委托，明确等待到初始化还是处理完成。让 Init 延迟再抛错，验证调用方能观察到错误。

<a id="a07"></a>

### A07 · S2　角色回收没有同步删除活动时间

[ActorManager.cs:176–184](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L176)、[ActorManager.cs:252–269](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L252)、[ActorManager.cs:452–458](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L452)

常规移除和空闲回收均只删除 ActorMap 项，ActiveTimeDic 保留历史 ID。内存随不同角色数增长，未测量增长速度。

**建议与验收**　在相同生命周期保护下移除匹配代次的时间戳。多轮创建、回收并重建同 ID，比较两张表的键。

<a id="a08"></a>

### A08 · S2　ID 编解码的可用范围不一致

[ActorIdGenerator.cs:29–58](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L29)、[ActorIdGenerator.cs:68–105](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L68)、[ActorIdGenerator.cs:128](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs#L128)、[GlobalSettings.cs:57–61](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalSettings.cs#L57)

多实例类型 16 解码只保留低四位，得到 0。允许的服号 9999 和全局类型 129 组合为 9999129，被另一分支解成服 0、类型 0。

**建议与验收**　明确兼容范围并拒绝不可往返的输入。对 15、16 和服号 9998、9999 做往返测试，保留旧 ID 兼容性。

<a id="a09"></a>

### A09 · S2　旧保存接口早退并跳过批次边界

[ActorManager.cs:282–297](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L282)、[ActorManager.cs:311–339](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L311)、[GlobalTimer.cs:54–63](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L54)、[GlobalTimer.cs:89–96](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L89)

SaveAll 和 TimerSave 把 async void 当 Action 投递。满 1000 后的下一项只触发清批，尾批也未等待。当前全局定时器走 StateComponent，未见该旧入口被调用。

**建议与验收**　确认废弃后删除，或按可等待委托逐批处理。验证 999、1000、1001、1002 个对象各完成一次。

<a id="a10"></a>

### A10 · S3　禁止新建的参数只传到 Actor 层

[ActorManager.cs:55–66](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L55)、[ActorManager.cs:97–108](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L97)、[Actor.cs:102–104](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L102)、[Actor.cs:134–151](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L134)

已有 Actor 但缺组件时，管理器调用默认允许新建的重载。若使用方预期只查组件，仍会产生组件。未见业务传 false。

**建议与验收**　说明参数作用范围，纯查询路径显式透传。验证查询前后组件数。

<a id="a11"></a>

### A11 · S2　定时任务登记与回收不对称

[BaseComponentAgent.cs:194–198](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs#L194)、[BaseComponentAgent.cs:226–247](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs#L226)、[QuartzTimer.cs:35–63](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L35)、[QuartzTimer.cs:179–195](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L179)、[QuartzTimer.cs:277–315](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs#L277)、[PlayerComponentAgent.cs:22–23](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L22)

调度和删除的返回任务没有等待。单次任务执行后不从 ScheduleIdSet 删除，登出批量删除也未清集合。手动单个撤销有删除动作。

**建议与验收**　等待调度结果并对失败、执行结束及注销统一回收。反复调度单次任务后检查集合大小。

<a id="a12"></a>

### A12 · S2　生成器漏读合写特性，未专门等待 ValueTask

[AgentGenerator.cs:115–149](../../../Server/FuFramework.CodeGenerator/Agent/AgentGenerator.cs#L115)、[AgentInfo.cs:86](../../../Server/FuFramework.CodeGenerator/Agent/AgentInfo.cs#L86)、[AgentTemplate.cs:29–68](../../../Server/FuFramework.CodeGenerator/Agent/AgentTemplate.cs#L29)、[IWorkerActor.cs:30–68](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IWorkerActor.cs#L30)、[ServerComponentAgent.cs:24–37](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L24)

同一个特性列表只走一个分支，合写 Service 与 TimeOut 会漏掉超时。若跨队列委托返回未完成的 ValueTask，可被当作普通结果提前放行。当前增删在线角色方法同步完成，特性也分行。

**建议与验收**　逐项解析特性并为异步返回类型生成匹配的等待逻辑。对分行与合写输出比对，再用真正挂起的代理验证串行性。

<a id="a13"></a>

### A13 · S2　耗时判断读取时间分量

[BaseMessageHandler.cs:93–100](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseMessageHandler.cs#L93)、[TimeOutAttribute.cs:29–30](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/TimeOutAttribute.cs#L29)

60.2 秒的 Elapsed.Seconds 为 0，阈值 1 秒时慢日志漏报。TimeSpan 重载把 2 秒取成 0 毫秒，未见该重载已被使用。

**建议与验收**　用总时长并明确单位。断言 999 毫秒、2 秒和 60.2 秒的判定，命令行配置另见 V03。

<a id="group3"></a>

## 3 会话、网络与协议

<a id="n01"></a>

### N01 · S1　正常 TCP 分片会丢失长度头或关闭连接

[MessageObjectPipelineFilter.cs:20–36](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/MessageObjectPipelineFilter.cs#L20)、[SequenceReaderExtension.cs:86–98](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/SequenceReaderExtension.cs#L86)、[PipeConnectionBase.cs:381–398](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/PipeConnectionBase.cs#L381)、[PipeConnectionBase.cs:423–435](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/PipeConnectionBase.cs#L423)、[AppStartUpBase.cs:550–553](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L550)

仅收到长度头的 1 至 3 字节时，读取返回 false 且值为 0，过滤器仍消费全部字节。头完整、正文未齐时先切片再检查，越界异常被连接层按协议错误关闭。

**建议与验收**　确认头和完整帧都齐备后再切片和推进。将同一合法帧在每个位置拆成两段，再验证连帧和半个下一帧。

<a id="n02"></a>

### N02 · S1　大消息压缩未收尾，客户端与服务端封装格式不一致

[AppStartUpHotfixGameByMain.cs:21](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L21)、[MessageHelper.cs:39–43](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageHelper.cs#L39)、[ClientMessageEncoderHandler.cs:32–39](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs#L32)、[BaseMessageEncoderHandler.cs:88–98](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/BaseMessageEncoderHandler.cs#L88)、[DefaultMessageCompressHandler.cs:16–18](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageCompressHandler.cs#L16)、[CompressionHelper.cs:19–29](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/CompressionHelper.cs#L19)

序列化正文超过 512 字节时进入压缩。写入后立刻复制 MemoryStream，using 的释放发生在返回值求值之后，收尾输出不在副本中，编码层仍标记为压缩。

**两端还使用了不同的封装格式**　服务端[在启动时注册编解码器](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L452)，读写 GZip，Unity 使用 SharpZipLib 的默认 `Deflater` 和 `Inflater`，保留 Zlib 头尾。即使服务端写完 GZip 再复制，下面两条链路仍有格式差异。

| 方向 | 发送方 | 接收方 |
|---|---|---|
| 服务端 → Unity | [序列化后决定压缩](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs#L32)，[写 GZip](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/CompressionHelper.cs#L26) | [TCP](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/SystemTcpNetworkChannel.cs#L279) 和 [WebSocket](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/WebSocketNetworkChannel.cs#L314) 都调用[默认 Inflater](../../../Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Zip.cs#L263)，期望 Zlib |
| Unity → 服务端 | [客户端判定长度](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelHelper.cs#L111)，[默认 Deflater](../../../Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Zip.cs#L217) 输出 Zlib | [读取压缩标志](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageDecoderHandler.cs#L43)，经[解压处理器](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageDecompressHandler.cs#L18)交给 [GZipInputStream](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/CompressionHelper.cs#L46) |

**适用范围**　[服务端](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/BaseMessageEncoderHandler.cs#L22)和[客户端](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.Const.cs#L34)都以序列化后的未压缩正文为准，正好 512 字节不压缩，513 字节开始压缩。14 字节包头不参与判断。[打开背包](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Main/WinMain.cs#L96)会请求[全量数据](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L181)，这是可检查的入口，尚未测出当前真实背包是否达到阈值。HTTP 接口不经过上述压缩链。

**建议与验收**　两端约定同一种封装，输出流收尾后再复制。用序列化正文恰好 512、513 字节及多块数据分别做双向收发。检查压缩标志、对端解压后的字节与原文相等，并能还原原消息。仅用同一端压缩再解压无法覆盖格式差异。

<a id="n03"></a>

### N03 · S2　帧总长被缩窄为 16 位

[ClientMessageEncoderHandler.cs:35–46](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs#L35)、[BaseMessageEncoderHandler.cs:68–79](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/BaseMessageEncoderHandler.cs#L68)、[DefaultMessageEncoderHandler.cs:35–45](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageEncoderHandler.cs#L35)、[ByteExtension.cs:446–455](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ByteExtension.cs#L446)

外层以四字节写长度，实际先转 ushort 再租数组。压缩处理后总长 65536 会变为 0，后续写入无法容纳原消息。异常时也未保证归还租用数组。

**建议与验收**　统一长度类型和允许上限，超限明确失败，归还放入 finally。覆盖 65535 与 65536 两侧。

<a id="n04"></a>

### N04 · S1　更新会话不可等待，重复登录可能移除自身

[SessionManager.cs:166–191](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L166)、[PlayerComponentAgent.cs:41–60](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L41)、[Session.cs:12–55](../../../Server/FuFramework.Apps/Common/Session/Session.cs#L12)

同一会话再次绑定同一角色时，旧会话就是当前会话。移除后再查得到 null，随后调用 SetRoleId。等待旧连接写入期间新连接断开也有相同窗口，登录方可先回成功。

**界面边界**　[登录事务](../../../Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs#L58)会拒绝重入，不能用“连续点两下登录”代替对服务端重复绑定的验证。应分别覆盖同一会话再次绑定、两个连接接替、旧连接发送期间新连接断开。

**建议与验收**　同代绑定幂等，异步返回可等待结果，恢复后核对身份。验证重复登录、切换设备和等待中断线。

<a id="n05"></a>

### N05 · S1　旧会话的退出事件会清除新登录的在线标记

[SessionManager.cs:110–115](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L110)、[SessionManager.cs:179–191](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L179)、[EventDispatcher.cs:25–50](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Events/EventDispatcher.cs#L25)、[SessionRemoveEventListener.cs:13–18](../../../Server/FuFramework.Hotfix/Logic/Player/Login/SessionRemoveEventListener.cs#L13)、[PlayerComponentAgent.cs:16–23](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L16)、[PlayerComponentAgent.cs:59–60](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L59)、[ServerComponentAgent.cs:24–37](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L24)

替换旧连接会排队发出只含角色身份的退出事件。若新登录先登记 OnlineSet，旧事件随后执行 OnLogout，就会移除该角色并取消定时器。新会话字典项仍可能存在。

**为什么在线人数看起来可能正常**　原审查的生成物 `Unity/.unity/server-audit-9b5a6993/wrappers/ServerComponentAgentWrapper.gen.cs` 第 14–25 行显示，增删在线标记都只负责投递。旧退出事件在当前登录之后执行时，可能形成先加后删。[在线人数接口](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerHttpHandler.cs#L30)取[会话表数量](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L20)，[按在线角色转发事件](../../../Server/FuFramework.Hotfix/Common/Events/EventDispatcherExtensions.cs#L21)却遍历 [OnlineSet](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L40)。因此只检查 HTTP 人数可能漏掉问题。

**建议与验收**　退出携带会话代次并确认仍拥有该角色。交换两条事件的顺序，断言新会话、在线标记和定时器一致。

<a id="n06"></a>

### N06 · S1　移除会话未同步关闭底层连接

[KickOffLineByUserIdPlayerHttpHandler.cs:26–32](../../../Server/FuFramework.Hotfix/Logic/Http/Player/KickOffLineByUserIdPlayerHttpHandler.cs#L26)、[SessionManager.cs:45–53](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L45)、[BaseNetWorkChannel.cs:139–151](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L139)、[SessionManager.cs:143–146](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L143)、[AppStartUpHotfixGameByMain.cs:71–80](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L71)、[AppStartUpHotfixGameByHeart.cs:15–23](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByHeart.cs#L15)

踢除路径仅移除登记。频道 Close 只清数据和取消自身令牌。若老连接仍有正常心跳，通道查询已返回 null，async void 回调随即访问空引用。

**建议与验收**　让会话移除与实际连接关闭幂等，丢弃失效会话剩余消息。核对踢除后连接状态及迟到心跳。

<a id="n07"></a>

### N07 · S2　容量检查晚一位，检查与登记分离

[AppStartUpHotfixGameByMain.cs:45–59](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L45)、[AppSetting.cs:279](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs#L279)、[SessionManager.cs:20–23](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L20)、[SessionManager.cs:153–156](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L153)

默认上限 3000，恰有 3000 条时大于判断不成立，仍能加入第 3001 条。多个连接还可同时通过同一次余量检查。

**建议与验收**　原子预占名额，关闭或失败释放。覆盖满额及最后一个名额的并发接入。

<a id="n08"></a>

### N08 · S1　心跳回复共用可变消息

[AppStartUpHotfixGameByHeart.cs:5–23](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByHeart.cs#L5)、[SuperSocketService.cs:347–372](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SuperSocketService.cs#L347)、[AppStartUpHotfixGameByMain.cs:67–81](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L67)、[BaseNetWorkChannel.cs:87–94](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L87)、[ClientMessageEncoderHandler.cs:32–44](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs#L32)

多个连接进入同一实例。甲写完 UniqueId 后、编码读取前，乙可覆盖该字段与时间戳，导致串号。编码在网络发送等待之前完成，竞争窗口位于编码前。

**影响范围**　[客户端接收循环](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Receive.cs#L89)在查找 RPC 前处理心跳并跳过后续匹配，[心跳通知](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ReconnectManager.cs#L101)读取时间戳。已确认共享对象存在竞争，不能从心跳编号被覆盖推断普通 RPC 会错配。

**建议与验收**　每次回复独占消息对象。两条连接用不同请求号交错执行，校验各自回包。

<a id="n09"></a>

### N09 · S2　在线人数和在线列表口径不同

[GetOnlinePlayerHttpHandler.cs:26–32](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerHttpHandler.cs#L26)、[GetOnlinePlayerListHttpHandler.cs:27–32](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerListHttpHandler.cs#L27)、[SessionManager.cs:20–37](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L20)、[Actor.cs:66–76](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L66)、[ActorManager.cs:241–269](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs#L241)、[StateComponent.cs:108–116](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L108)、[PlayerComponentAgent.cs:31–60](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs#L31)、[AppStartUpHotfixGameByHeart.cs:20](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByHeart.cs#L20)

连接即计数，分页却要求角色 Actor 存在。仅建立连接即可令两者不同。登录没有关闭默认回收，心跳只更新时间，长期空闲且无脏状态的 Actor 可能被回收。

**建议与验收**　区分连接数与登录角色数，约定在线持有条件。分别核对连而未登、登录、静置超过 15 分钟并触发回收后的结果。

<a id="n10"></a>

### N10 · S2　按角色查询反复复制并扫描会话

[SessionManager.cs:33–37](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L33)、[SessionManager.cs:63–71](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L63)、[SessionManager.cs:90–92](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L90)、[ReqPlayerSendItemHttpHandler.cs:28](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs#L28)、[ServerComponent.cs:17](../../../Server/FuFramework.Apps/Server/Component/ServerComponent.cs#L17)、[ServerComponentAgent.cs:105–115](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs#L105)

发放及换端登录查找会话依赖字典 Values 快照与线性查找，分页先对全部连接排序。另一个 IsOnline 对 HashSet 逐项查找。未测延迟，未确认后者在用。

**建议与验收**　维护角色索引并随会话切换更新，集合判定使用 Contains。按连接规模比较分配量及查询耗时。

<a id="n11"></a>

### N11 · S2　RPC 停止未即时结算等待者

[RpcSession.cs:44–48](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcSession.cs#L44)、[RpcSession.cs:78–86](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcSession.cs#L78)、[RpcSession.cs:138–143](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcSession.cs#L138)、[RpcData.cs:79–86](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcData.cs#L79)、[RpcData.cs:133–136](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcData.cs#L133)

清空排队和已发字典时未通知请求，重复 ID 的 TryAdd 结果也被忽略。终结器可能稍后取消，不能保证 Stop 返回时等待完成。当前未见游戏服实例化。

**建议与验收**　逐个取消并处理重复 ID。分别放入待发、已发、重复请求，停止后逐个检查状态。

<a id="n12"></a>

### N12 · S2　HTTP 响应正文、类型和文档不一致

[ReqUserLoginHttpHandler.cs:25–28](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L25)、[HttpHandler.cs:50](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpHandler.cs#L50)、[HttpHandler.cs:126–141](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpHandler.cs#L126)、[SwaggerOperationFilter.cs:118–126](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/SwaggerOperationFilter.cs#L118)、[HttpJsonResult.cs:39–48](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResult.cs#L39)、[HttpJsonResult.cs:242–260](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResult.cs#L242)、[GetOnlinePlayerListHttpHandler.cs:27–38](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerListHttpHandler.cs#L27)

登录参数为空时构造了错误码却返回 null，HTTP 层不写正文。成功的 Protobuf 仍标为 JSON。在线列表文档声明对象，实际 data 是已序列化的数组字符串。

**建议与验收**　先固化现有客户端兼容样例，再同步返回体、类型及文档。覆盖成功、参数错误、空列表与多条记录。

<a id="n13"></a>

### N13 · S3　协议重复检查可能掩盖原始错误

[MessageProtoHelper.cs:144–147](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageProtoHelper.cs#L144)、[MessageProtoHelper.cs:161–172](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageProtoHelper.cs#L161)、[BidirectionalDictionary.cs:42–44](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/BidirectionalDictionary.cs#L42)、[MessageIds.gen.cs:20–56](../../../Server/FuFramework.Proto/MessageIds/MessageIds.gen.cs#L20)

已登记类型为响应或推送时，全量表查重失败却从请求表取旧类型，访问空值的 FullName。当前双端常量未见冲突。

**建议与验收**　用全量字典取得原类型。用同 ID 的两种测试消息验证诊断包含双方类型。

<a id="n14"></a>

### N14 · S3　未接入的 RPC 特性与重复校验不匹配

[HotfixModule.cs:58](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs#L58)、[HotfixModule.cs:243–256](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs#L243)、[MessageRpcMappingAttribute.cs:15–32](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageRpcMappingAttribute.cs#L15)、[AppStartUpHotfixGameByMain.cs:48](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L48)、[AppStartUpHotfixGameByMain.cs:89](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L89)

特性构造函数使用消息接口实例，不能作为普通 C# 特性实参。字典的值已是 Type，重复校验再次取 GetType，随后忽略 TryAdd 的失败。未见业务标注或映射读取。

**建议与验收**　确认是否保留该入口。保留时使用可标注的类型参数并验证重复注册结果，当前 TCP 分发单独验收。

<a id="n15"></a>

### N15 · S2　满员通知有编号，未找到对应客户端消费者

[AppStartUpHotfixGameByMain.cs:49–55](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L49)、[Basic.cs:44–49](../../../Server/FuFramework.Proto/Proto/Basic.cs#L44)、[BaseNetWorkChannel.cs:87–94](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L87)

NotifyServerFullyLoaded 是空通知，额外传入的错误码仅写入响应类型。客户端登记了类型，但业务绑定仅见背包、顶号提示和心跳。即便正常派发也会进入未绑定分支。不能据此断言没有通用断线提示。

**建议与验收**　在客户端接入明确的满员处理，验证先收通知后断开和直接断开两种顺序。跨端位置见下文。

<a id="n16"></a>

### N16 · S1　WebGL 选用 WebSocket 频道，实际仍传入 TCP 地址

[docker-compose.yml:21–34](../../../Server/docker-compose.yml#L21)、[AppStartUpBase.cs:549–563](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L549)、[AppStartUpBase.cs:574–590](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L574)

服务端配置 TCP 29100 和 WS 29110。客户端 6 条长连接地址均为 tcp，选服只接受 tcp。WebGL 登录与重连保留原地址传到浏览器，仓库内未见转为 WS 端点的步骤。仅判定静态契约不匹配，未实测握手。

**建议与验收**　按平台选择明确的 WS 或 WSS 地址，保留原生 TCP。用同一服号分别验证浏览器和原生端的首次连接、重连与心跳。

<a id="group4"></a>

## 4 启动、热更、部署与运维

<a id="o01"></a>

### O01 · S1　成功热更后停服可在保存前中断

[HotfixModule.cs:195–205](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs#L195)、[HotfixManager.cs:106–121](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs#L106)、[AppStartUpHotfixGameByEntry.cs:7–26](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByEntry.cs#L7)、[AppStartUpGame.cs:53–55](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs#L53)、[AppStartUpHotfixGameByMain.cs:101–114](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L101)、[AppStartUpBase.cs:73–93](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L73)、[AppStartUpBase.cs:106–112](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L106)

热更创建并切换到新桥，reload 分支清理代理后直接返回，跳过实例 Init。退出改由新桥处理，基类记录 Setting.ServerType 时 Setting 为空，后面的会话清理与 GlobalTimer.Stop 无法继续。

**区分两次停止调用**　[退出入口](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppEnter.cs#L48)先停止 Launcher 实例，随后[主循环退出](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs#L45)再停止当前热更桥。前一次成功不能证明后一次完成。另一条路径是[新模块初始化返回 false](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs#L75)，此时尚未换桥，应按 [O02](#o02) 核实实际版本。

**建议与验收**　让长期宿主持有服务及停服职责，切换桥时显式移交必要状态。验证启动、成功热更、停服、回存及释放各执行一次。

<a id="o02"></a>

### O02 · S1　热更加载失败仍返回成功

[ReloadHttpHandler.cs:23–31](../../../Server/FuFramework.Hotfix/Logic/Http/ReloadHttpHandler.cs#L23)、[HotfixManager.cs:65–79](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs#L65)、[HotfixModule.cs:118–141](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs#L118)

已有模块时，新模块初始化异常转为 false，HTTP 忽略结果并返回成功。首次启动会重新抛错，不能套用这一结论。

**建议与验收**　透传加载结果，并记录实际生效版本。用测试替身返回 false，核对响应失败且旧版本仍可用。

<a id="o03"></a>

### O03 · S1　依赖未就绪仍可能宣布启动完成

[MongoDbService.cs:139–156](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L139)、[GameDb.cs:26–32](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/GameDb.cs#L26)、[AppStartUpGame.cs:26–45](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs#L26)、[AppStartUpBase.cs:259](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L259)、[AppStartUpBase.cs:372–378](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L372)、[AppStartUpBase.cs:454–456](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L454)、[AppStartUpBase.cs:547–598](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L547)

数据库 Open 返回 false 未阻止注册和热更。端口预检查未通过时仅写日志，其他步骤成功即可置运行中。实际绑定过程抛异常是另一条路径。

**建议与验收**　将必需依赖纳入就绪判断，可选入口明确降级状态。分别模拟数据库失败和端口占用，核对就绪标志与退出结果。

<a id="o04"></a>

### O04 · S2　程序内停服未显式停止 HTTP 主机

[AppStartUpBase.cs:335–372](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L335)、[AppStartUpBase.cs:462–469](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L462)、[AppStartUpBase.cs:598](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L598)、[AppStartUpBase.cs:660–661](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L660)

HTTP WebApplication 只保存在局部变量，停止方法只处理游戏 IHost。没有证明进程退出后仍占端口。

**建议与验收**　持有并停止所有已启动宿主。进程不退出时停止再启动，验证端口释放及旧请求收尾。

<a id="o05"></a>

### O05 · S1　TCP 实际监听地址与配置、日志不一致

[AppStartUpBase.cs:549–563](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L549)、[ListenOptions.cs:27–32](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ListenOptions.cs#L27)、[quick_start-game.bat:2](../../../Server/FuFramework.Launcher/quick_start-game.bat#L2)

启动日志写出 InnerIp，构造监听器却固定使用 Any，底层解析为 IPAddress.Any。当最终生效的配置要求回环或指定地址时，两者不符。若生效值本来就是 Any，则没有地址差异。

**建议与验收**　同一个经过校验的地址用于监听及日志。用回环和指定本地接口分别验证最终端点。

<a id="o06"></a>

### O06 · S1　只发布入口项目不能独立完成首次部署

[Dockerfile:9–26](../../../Server/Dockerfile#L9)、[FuFramework.Launcher.csproj:31–40](../../../Server/FuFramework.Launcher/FuFramework.Launcher.csproj#L31)、[FuFramework.Hotfix.csproj:15–26](../../../Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj#L15)、[docker-compose.yml:44–46](../../../Server/docker-compose.yml#L44)、[HotfixManager.cs:65–75](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs#L65)、[AppStartUpGame.cs:16–38](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs#L16)

Dockerfile 仅发布 Launcher，项目引用方向是 Hotfix 指向 Launcher。隔离发布产物含三份 bytes，不含必需的热更 DLL。Compose 把外部目录挂到 hotfix，已预置时可补齐。

**建议与验收**　将热更产物纳入交付并在启动前核对目录与版本。用空挂载目录和已预置版本分别验收，不能只检查应用镜像构建成功。

<a id="o07"></a>

### O07 · S2　重复调用加载配置会把有效表清空

[ConfigComponent.cs:20–26](../../../Server/FuFramework.Config/ConfigComponent.cs#L20)、[TableManager.cs:30–33](../../../Server/FuFramework.Config/Config/TableManager.cs#L30)、[TableManager.cs:45–71](../../../Server/FuFramework.Config/Config/TableManager.cs#L45)、[AppStartUpHotfixGameByEntry.cs:9–17](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByEntry.cs#L9)、[AppStartUpHotfixGameByMain.cs:24–35](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs#L24)

第一次成功后 IsLoaded 为真。第二次先清空注册表，再因标志为真直接返回，仍记录成功。现有 reload 分支提前返回，不会每次热更都走到这里。

**建议与验收**　重复调用应幂等，真正重载应在成功后替换旧表。连续加载两次检查三张表和物品 10001，失败时保留旧表。

<a id="o08"></a>

### O08 · S1　源码及部署文件含固定凭据，账号口令原值进入实体

[Program.cs:11](../../../Server/FuFramework.Launcher/Program.cs#L11)、[GameAnalyticsHelper.cs:21–28](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics/GameAnalyticsHelper.cs#L21)、[quick_start-game.bat:2](../../../Server/FuFramework.Launcher/quick_start-game.bat#L2)、[docker-compose.yml:11](../../../Server/docker-compose.yml#L11)、[docker-compose.yml:39](../../../Server/docker-compose.yml#L39)、[LoginState.cs:20](../../../Server/FuFramework.Apps/Account/Login/Entity/LoginState.cs#L20)、[ReqUserLoginHttpHandler.cs:49–59](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L49)

分析服务初始化参数和连接配置存在凭据类字面量。账号注册直接把请求值赋给 Password 并交给存储层。未校验凭据有效性，也未读取运行库。

**建议与验收**　先核对使用范围并轮换仍有效的值，改用受控注入和标准口令存储。用虚构值核对配置来源、存储和迁移兼容性。

<a id="o09"></a>

### O09 · S1　启动、连接和停止日志包含未脱敏配置

[MongoDbService.cs:149–155](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L149)、[GameApp.cs:36](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/GameApp.cs#L36)、[GameApp.cs:180](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/GameApp.cs#L180)、[AppStartUpBase.cs:109](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L109)、[AppSetting.cs:229](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs#L229)、[AppSetting.cs:322–324](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs#L322)、[JsonHelper.cs:59–72](../../../Server/Framework/FuFramework.Foundation.Json/FuFramework.Foundation.Json/JsonHelper.cs#L59)

数据库成功及失败分支都拼接原连接串，启动还记录原参数，启停会格式化整个配置。若配置带凭据，日志字符串也包含这些值。未检查生产采集与保留策略。

**建议与验收**　改为允许清单，仅记录诊断必需字段。用合成标记检查成功、失败和停服各日志目标。

<a id="o10"></a>

### O10 · S1　错误日志可二次抛错并遮蔽原异常

[LogHelper.cs:242–244](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs#L242)、[LogHelper.cs:268–273](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs#L268)、[LogHelper.cs:346–350](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs#L346)、[ActionAsyncWrapper.cs:43–50](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L43)、[ActionWrapper.cs:45](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionWrapper.cs#L45)、[FuncAsyncWrapper.cs:47](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncAsyncWrapper.cs#L47)、[FuncWrapper.cs:47](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncWrapper.cs#L47)、[HttpHandler.cs:178–181](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpHandler.cs#L178)

包装器将异常文本当格式模板。文本包含未配对左花括号时，string.Format 会再抛格式异常。HTTP 捕获分支还会匹配带 tag 的重载，把异常消息当模板。

**建议与验收**　使用异常对象重载，把外部文本当参数。验证普通异常、带 JSON 的异常及单花括号都能保留原始错误。

<a id="o11"></a>

### O11 · S3　日志目标与对齐宽度未按参数生效

[LogHelper.cs:516–531](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs#L516)、[LogHelper.cs:565–578](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs#L565)、[StringExtension.cs:48–55](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/StringExtension.cs#L48)、[MessageObject.cs:99–101](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.Messages/MessageObject.cs#L99)

两个 Info 异常重载接收 ILogger 却转发给默认日志器。居中函数左右都向下取整，宽 4 的单字符结果仅 3 个字符。

**建议与验收**　沿用指定日志器，余数补至一侧。用两个日志目标和奇偶宽度断言。

<a id="o12"></a>

### O12 · S2　指标服务停止后后台循环仍运行

[MetricsHelper.cs:18–20](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor/MetricsHelper.cs#L18)、[MetricsHelper.cs:27–54](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor/MetricsHelper.cs#L27)

Start(0) 直接返回，首次 Stop 将解引用空实例。正常启动创建无限样例循环，停止只处理 Kestrel。未见主流程使用此入口。

**建议与验收**　去除样例循环或持有可取消的生命周期。验证未启动即停、连续启停和后台任务数。

<a id="o13"></a>

### O13 · S2　业务计数器未形成观测闭环

[MetricsAccountHelper.cs:8](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Account/MetricsAccountHelper.cs#L8)、[MetricsDataBaseHelper.cs:8](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.DataBase/MetricsDataBaseHelper.cs#L8)、[MetricsDiscoveryHelper.cs:8](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Discovery/MetricsDiscoveryHelper.cs#L8)、[MetricsNetWorkHelper.cs:5](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.NetWork/MetricsNetWorkHelper.cs#L5)、[MetricsPlayerHelper.cs:8](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Player/MetricsPlayerHelper.cs#L8)、[ReqPlayerCreateHttpHandler.cs:52](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerCreateHttpHandler.cs#L52)、[ReqPlayerListHttpHandler.cs:58](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerListHttpHandler.cs#L58)、[ReqUserLoginHttpHandler.cs:31](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L31)、[AppStartUpBase.cs:291–304](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs#L291)

账号、数据库、服务发现、网络及玩家指标有定义，在服务端源码中未见这些类型的外部调用。登录和建角的多处埋点已注释。框架仍有 HTTP 与运行时采集集成。

**建议与验收**　选取登录、建角、保存等真实业务结果计数。对一次成功和一次失败核对增量，另查运行环境的外部采集。

<a id="o14"></a>

### O14 · S2　按服务类型筛选时几个枚举值含义相反

[ServerType.cs:14–90](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/ServerType.cs#L14)、[GlobalSettings.cs:109–119](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalSettings.cs#L109)、[GlobalSettings.cs:187–196](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalSettings.cs#L187)

按位与非零判断令 None 匹配所有非零值，Client 不匹配任何值。All 漏掉 Router、Login、Match。无参 GetSettings 不受这条过滤影响。

**建议与验收**　显式处理特殊值，保持已有枚举数值兼容，按每种角色核对完整筛选矩阵。

<a id="group5"></a>

## 5 通用工具与基础库

<a id="u01"></a>

### U01 · S2　固定宽度长整型和文本转换存在往返差异

[ByteBuf.cs:890–914](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ByteBuf.cs#L890)、[ByteBuf.cs:1632–1639](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ByteBuf.cs#L1632)、[ByteBuf.cs:1696–1704](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ByteBuf.cs#L1696)

低 32 位作为有符号整数参与合并，写入 2147483648 会读成 −2147483648，对应 CS0675。另一个文本接口输出点分十六进制，读取逗号分十进制，单字节 16 会转为文本 10 再读成 10。当前未见配置表依赖此固定宽度接口。

**建议与验收**　低位按无符号合并，明确文本语法。覆盖低位符号边界与多字节往返。

<a id="u02"></a>

### U02 · S3　字典格式化缺少左括号

[StringUtil.cs:86–95](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/StringUtil.cs#L86)

StringBuilder(123) 指定容量，空字典只得到右括号。列表重载不受影响。

**建议与验收**　显式追加边界符并统一分隔符，核对空集合和单条记录。

<a id="u03"></a>

### U03 · S2　双向字典插入失败后仍有单边数据

[BidirectionalDictionary.cs:62–69](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/BidirectionalDictionary.cs#L62)、[MessageProtoHelper.cs:144](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageProtoHelper.cs#L144)

已有 (1,A)，再加入 (2,A) 时先写正表，逆表抛错。正查 2 仍得到 A，反查 A 却是 1。未见当前消息清单触发此冲突。

**建议与验收**　预检两侧键及空值，失败保持原状。验证反向重复、空值、删除和重试。

<a id="u04"></a>

### U04 · S2　空列表构造的限长队列首次入队不返回

[ConcurrentLimitedQueue.cs:16–34](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ConcurrentLimitedQueue.cs#L16)、[ConcurrentLimitedQueue.cs:51–57](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ConcurrentLimitedQueue.cs#L51)

容量取列表长度 0，循环条件 Count 大于或等于 0 恒真。并发生产者的容量检查和入队也相互独立。

**建议与验收**　规定正容量并保护检查与写入。验证空列表、容量 1 和双生产者。

<a id="u05"></a>

### U05 · S2　内层 JSON 解码失败后仍标成功

[HttpJsonResultHelper.cs:13–32](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResultHelper.cs#L13)

外层 code 为 0 时先设置 IsSuccess，随后解析 data 才可能抛错。捕获后返回带成功标志的空结果。

**建议与验收**　完整解码成功后再置位。用合法外层和截断的内部数据验证失败返回。

<a id="u06"></a>

### U06 · S2　部分 UTC 时间转换带入本地时区偏移

[TimeHelper.cs:13–18](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/TimeHelper.cs#L13)、[TimeHelper.cs:132–153](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/TimeHelper.cs#L132)、[TimeHelper.cs:411–413](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/TimeHelper.cs#L411)

未指定 Kind 的纪元被按机器本地时间转为 UTC。在 UTC+8 下，TimestampToDateTime(0,true) 给出 1969-12-31 16:00Z，与同文件标准转换相差 8 小时。

**建议与验收**　统一采用明确的 UTC 纪元。分别在 UTC 与 UTC+8 检查秒和毫秒的 0 值与往返。

<a id="u07"></a>

### U07 · S2　并行扩展可能把失败操作视作完成

[IEnumerableExtensions.cs:452–476](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IEnumerableExtensions.cs#L452)、[IEnumerableExtensions.cs:594–621](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IEnumerableExtensions.cs#L594)

未挂调试器时，并行度 1 的首项先挂起后抛错。WhenAny 之后删除全部已完成项，末尾 WhenAll 可只等到空列表。取消分支还会提前返回。

**建议与验收**　逐项观察完成结果，取消时收尾在途任务。让首项异步失败，断言外层能观察到异常。

<a id="u08"></a>

### U08 · S2　异步分组会丢失同键元素

[IDictionaryExtensions.cs:1190–1212](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IDictionaryExtensions.cs#L1190)、[IDictionaryExtensions.cs:722–732](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IDictionaryExtensions.cs#L722)、[IEnumerableExtensions.cs:487–494](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IEnumerableExtensions.cs#L487)

两个同键元素在等待前都未找到分组，恢复后分别建列表，第二次 TryAdd 失败未处理。已有分组也会并发修改同一 List。另有普通字典并发写。

**建议与验收**　独立计算后按顺序汇总。挂起两个同键选择器再同时放行，检查元素数和内容。

<a id="u09"></a>

### U09 · S2　组合查询条件会替换嵌套参数

[ExpressionExtension.cs:19–27](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ExpressionExtension.cs#L19)、[ExpressionVisitorCustom.cs:29–31](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ExpressionVisitorCustom.cs#L29)、[MongoDbService.cs:694–699](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L694)

访问器把所有参数表达式替换成同一根参数。子项与实体类型不同时，含子集合 Any 的表达式会失去正确类型。当前简单过滤器未见该场景。

**建议与验收**　仅替换目标参数实例。分别验证简单过滤和不同类型子项的嵌套查询。

<a id="u10"></a>

### U10 · S2　词表未就绪时访问空缓冲，全量匹配返回值不符

[IllegalWordDetection.cs:89–104](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IllegalWordDetection.cs#L89)、[IllegalWordDetection.cs:218–220](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IllegalWordDetection.cs#L218)、[IllegalWordDetection.cs:354–365](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IllegalWordDetection.cs#L354)、[IllegalWordDetection.cs:412–432](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IllegalWordDetection.cs#L412)

首次空词表或后台初始化尚未完成时，非空文本会读取未初始化缓冲区的长度。全量模式已收集命中后仍返回 false，直接读取字典的调用方另论。

**建议与验收**　发布完整可用的词表快照，按命中集合返回结果。覆盖空表、未就绪和多处命中。

<a id="u11"></a>

### U11 · S2　校验工具共享可变实例与读缓冲

[CrcHelper.cs:547–557](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/CrcHelper.cs#L547)、[CrcHelper.cs:564–580](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/CrcHelper.cs#L564)、[CrcHelper.cs:635–647](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/CrcHelper.cs#L635)

重叠调用会相互重置状态或覆盖对方刚读入的流数据。流异常也能跳过末尾清理。未确证游戏链路正在并发使用。

**建议与验收**　各次调用独占上下文并确保清理。对两份固定输入比较并行与串行结果，再验证中断后下一次调用。

<a id="u12"></a>

### U12 · S2　字节数组重载与其输出契约不符

[Md5Helper.cs:65–74](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Md5Helper.cs#L65)、[Md5Helper.cs:121–140](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Md5Helper.cs#L121)、[BaseHttpHandler.cs:78–81](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/BaseHttpHandler.cs#L78)

注释约定 32 字符，字节数组重载只将原始字节转为十六进制，单字节得到 2 个字符。当前 HTTP 调用使用字符串重载。

**建议与验收**　将编码与摘要接口分开并明确命名，验证同一内容在不同重载下的结果契约。

<a id="u13"></a>

### U13 · S2　读取浮点数会原地改写输入

[ByteExtension.cs:552–555](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ByteExtension.cs#L552)、[ByteExtension.cs:573–576](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ByteExtension.cs#L573)、[SpanExtension.cs:230–233](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/SpanExtension.cs#L230)、[SpanExtension.cs:252–255](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/SpanExtension.cs#L252)、[ReadOnlySpanExtension.cs:131–149](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ReadOnlySpanExtension.cs#L131)

小端环境把转换后的整数字节写回原缓冲。相同偏移再次读取会再交换一次，所得值可能不同。

**建议与验收**　只在局部变量转换，参照只读 Span 实现。复读同一偏移并比较原始字节。

<a id="u14"></a>

### U14 · S2　字典终结器调用托管对象的 Dispose

[DisposableConcurrentDictionary.cs:67–80](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/DisposableConcurrentDictionary.cs#L67)、[DisposableDictionary.cs:66–79](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/DisposableDictionary.cs#L66)

两个实现都忽略 disposing=false，终结路径仍枚举并释放托管值，异常也没有隔离。具体后果依赖值类型。

**建议与验收**　仅在显式释放时处理托管值。用可记录释放次数的替身核对显式释放与回收。

<a id="u15"></a>

### U15 · S3　比较接口未处理空值和异型值

[NullObject.cs:11](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullObject.cs#L11)、[NullObject.cs:18–26](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullObject.cs#L18)、[NullObject.cs:36–42](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullObject.cs#L36)、[BigInteger.cs:803–805](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/BigInteger.cs#L803)、[BigInteger.cs:832–845](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/BigInteger.cs#L832)

`NullObject<string>.Null` 与普通字符串比较会对空对象调用方法。BigInteger.Equals(null) 访问空对象，传字符串则强转失败，左操作数为空时比较运算也会抛错。

**建议与验收**　定义空值次序，判断类型后比较。覆盖双空、单空、异型与同值。

<a id="u16"></a>

### U16 · S2　前导零计数遇零不返回，向上取整没有取整

[FP.cs:62461–62474](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FP.cs#L62461)、[FP.cs:62497–62499](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FP.cs#L62497)、[FPMath.cs:238–240](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMath.cs#L238)、[FP.cs:62193–62199](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FP.cs#L62193)

直接调用 CountLeadingZeroes(0) 时移位后仍是零。内部除法已有非零保护。FPMath.Ceiling(1.5) 原样返回 1.5。

**建议与验收**　明确零输入结果，复用 FP 已有取整实现。验证零、最高位及正负小数。

<a id="u17"></a>

### U17 · S2　四元数比较与同向插值错误

[FPQuaternion.cs:628–653](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPQuaternion.cs#L628)、[FPQuaternion.cs:170–180](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPQuaternion.cs#L170)、[FP.cs:62484–62486](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FP.cs#L62484)

只有 w 不同时，相等与不等运算都返回假。单位四元数和自身做中点插值时分子为零，得到零四元数。

**建议与验收**　不等由相等取反，同向时走稳定分支。覆盖逐分量差异、相同旋转及单位长度。

<a id="u18"></a>

### U18 · S2　向量限幅放大短向量，非截断插值仍受限

[FPVector2.cs:457–459](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector2.cs#L457)、[FPVector3.cs:141–143](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector3.cs#L141)、[FPVector4.cs:107–109](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector4.cs#L107)、[FPVector2.cs:492–494](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector2.cs#L492)、[FPMath.cs:348–350](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMath.cs#L348)

二维至四维向量将单位向量按上限 2 放大为 2。二维从 0 到 1 的 LerpUnclamped 在参数 2 时走 Clamp01，仍得 1。

**建议与验收**　仅超限时缩短，非截断版本直接外推。分别验证界内、界外和超出区间的参数。

<a id="u19"></a>

### U19 · S2　中心缩放与变换使用不同矩阵约定

[FPMatrix4x4.cs:685–706](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMatrix4x4.cs#L685)、[FPVector4.cs:402–407](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector4.cs#L402)

缩放矩阵将平移写入 M41 至 M43，变换却取 M14 至 M34。中心 (1,0,0) 放大两倍得到 (2,0,0,0)，中心未保持不动。

**建议与验收**　统一行列约定，断言中心点不动且齐次坐标为 1。

<a id="u20"></a>

### U20 · S2　负除数导致定点结果偏一位

[LNumber.cs:12–20](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/LNumber.cs#L12)、[LNumber.cs:285–317](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/LNumber.cs#L285)

1 除以 −1 时，原始值 (−32768−1) 右移 1 位得到 −16385，预期 −16384。

**建议与验收**　统一有符号舍入，验证四种符号组合、整除和半单位边界。

<a id="u21"></a>

### U21 · S3　随机数静态入口缺少默认实例

[FPRandom.cs:25–41](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPRandom.cs#L25)、[FPRandom.cs:79–91](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPRandom.cs#L79)

未显式设置 instance 时访问 value 会解引用空值。New 返回对象但不设置静态实例，当前未见业务使用该入口。

**建议与验收**　明确初始化责任或去掉无主的静态入口，验证首次访问与固定种子重现。

<a id="group6"></a>

## 6 规范与工程一致性

<a id="q01"></a>

### Q01 · S1　网络发送缺少调用方取消契约，延迟清理没有生命周期归属

[INetWorkChannel.cs:33](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INetWorkChannel.cs#L33)、[BaseNetWorkChannel.cs:87–94](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L87)、[BaseNetWorkChannel.cs:113–123](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L113)、[BaseNetWorkChannel.cs:139–142](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs#L139)、[HotfixManager.cs:98–104](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs#L98)

WriteAsync 不接受调用方令牌。发送使用局部超时源，Close 取消的是另一个源。热更安排十分钟后卸载旧模块，调用任务无等待和失败观察，对应 CS4014。

**建议与验收**　为发送关联调用、连接与超时三个终止条件，给热更清理安排宿主。验证关闭时的在途发送和卸载失败上报。

<a id="q02"></a>

### Q02 · S2　服务端手写代码与仓库硬规则存在系统性差异

[INetWorkChannel.cs:33](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INetWorkChannel.cs#L33)、[SessionManager.cs:31–37](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs#L31)、[ComponentRegister.cs:69–88](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/ComponentRegister.cs#L69)、[AppStartUpGame.cs:34](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs#L34)、[MessageProtoHelper.cs:127–144](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageProtoHelper.cs#L127)

规则作用于全部 C#。网络接口返回 Task，分页使用 LINQ，启动时扫描程序集注册组件和消息。它们是规范阻塞项，单凭这些用法不能推导运行故障。

**建议与验收**　先明确 .NET 8 服务端与 Unity 的规则适用范围，对必须遵循的部分按边界回归。分别统计第三方接口、生成器和运行时代码。

<a id="q03"></a>

### Q03 · S3　命名、注释、文件大小及脚本编码有偏差

[BaseMessageHandler.cs:17](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseMessageHandler.cs#L17)、[ActorLimit.cs:17](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActorLimit.cs#L17)、[GlobalUsings.cs:32](../../../Server/FuFramework.Hotfix/GlobalUsings.cs#L32)、[ReqAddItemHandler.cs:7](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqAddItemHandler.cs#L7)、[ReqBagInfoHandler.cs:7](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqBagInfoHandler.cs#L7)、[ReqRemoveItemHandler.cs:7](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqRemoveItemHandler.cs#L7)、[quick_start-game.bat:1](../../../Server/FuFramework.Launcher/quick_start-game.bat#L1)、[ByteBuf.cs:1–13](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ByteBuf.cs#L1)

手写字段与枚举未统一前缀。三个背包处理器重复导入全局命名空间。启动批处理首行有非 ASCII 注释。最长文件主要是定点数查找表。

**建议与验收**　独立整理规范问题，先处理实际影响构建与维护的部分。复查重复导入、脚本编码和逐文件标记，避免批量重排。

<a id="group7"></a>

## 7 待验证事项

<a id="v01"></a>

### V01 · 待验证　重复账号是否能落库

[ReqUserLoginHttpHandler.cs:32–59](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs#L32)、[MongoDbService.cs:527–535](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L527)

D07 的分支确定存在。仓库无法证明部署中的唯一索引、大小写策略和历史数据形态。

**验证方法**　在隔离数据库检查索引并执行两次并发首次创建。只保留一条记录，失败方应得到确定的业务结果。

<a id="v02"></a>

### V02 · 待验证　多实例节点号是否共享同一键空间

[IdGenerator.cs:39–41](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IdGenerator.cs#L39)、[IdGenerator.cs:57–61](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IdGenerator.cs#L57)、[MongoDbService.cs:535–544](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L535)

Yitter 初始化使用固定节点号 0，条件查询缺失时会调用该生成器。尚缺部署拓扑、时钟和集合分配信息。与 A01 的进程内问题独立。

**验证方法**　检查实际节点分配和写入集合，再用两个隔离实例对比生成结果，不能仅凭固定参数断言已经撞号。

<a id="v03"></a>

### V03 · 待验证　命令行慢消息配置能否映射到运行设置

[LauncherOptions.cs:52–59](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.Options/LauncherOptions.cs#L52)、[AppSetting.cs:114–119](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs#L114)、[GameApp.cs:88–98](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/GameApp.cs#L88)、[BaseMessageHandler.cs:93–100](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseMessageHandler.cs#L93)

启动参数使用 IsMonitorMessageTimeOut 等名称，AppSetting 属性为 IsMonitorTimeOut 等。指定可识别的服务类型、找到对应启动项且没有匹配该类型的文件配置时，才进入这里的 Adapt 分支。最终绑定值尚未验证。

**验证方法**　只用命令行提供开关和非默认阈值，核对最终设置及慢日志。配置文件路径与命令行回退路径分别验证。

<a id="v04"></a>

### V04 · 待验证　首次写入和批量回存之间的持久化窗口有多大

[MongoDbService.cs:725–731](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L725)、[StateComponent.cs:228–245](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L228)、[StateComponent.cs:286–315](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L286)、[BagComponentAgent.cs:72–77](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L72)

D10 至 D13 已确认控制流和快照差异。实际匹配、批写顺序、定时周期及中断后的值未通过数据库实测。

**静态可确定的时间条件**　[保存间隔默认值](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs#L169)为 300000 毫秒。[设置生效时](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalSettings.cs#L80)，4999 毫秒会被重置为 300000 毫秒，5000 毫秒则保留。[定时循环](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L41)每 5 秒检查一次，在本轮保存及调用空闲检查后才[重新计算下一次时间](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs#L81)。排队、写库耗时及写入失败都会影响数据何时真正落库，默认 5 分钟不能当作持久化时限。

**需要区分的两次写入**　[定时快照在 Actor 队列内生成](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L257)，[批写和按 ID 回调在队列外执行](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs#L293)。若快照数量为 10，玩家随后使用 1 件并[单笔写入 9](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs#L723)，旧批次再写 10，就可能出现回退。[待保存摘要](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs#L37)由对象持有，回调没有携带本批快照的版本。实际顺序、是否被后续回存纠正、重启后读到的值仍需验证。

**验证方法**　对新背包立即回读，在定时保存前后各做一次受控重启。另以已有背包固定两种写入顺序，记录快照、命中数、单笔与批写完成时间、回调后是否仍需保存，以及重载数量。

## 跨端证据和规范口径

### N15 和 N16 的客户端证据

以下路径只用于核对服务端行为的下游影响。

- 满员通知编号 655372 在 [生成注册表第 58 行](../../../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Network/MessageRegistry.gen.cs#L58) 注册。第 87–102 行只绑定背包、NotifyPrompt 和心跳。[分发注册表](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Register/NotifyMessageHandlerRegistry.cs#L199) 未命中时返回 false，[接收入口](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Receive.cs#L113) 记录警告。未见单独消费该通知的其他业务代码。
- [选服表数据](../../../Unity/Assets/Bundles/Config/Data/tbserver.bytes) 有 6 条 tcp 地址。本地服 ID 6 的长连接地址为 `tcp://127.0.0.1:29100`。[选服检查](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ServerSelection.cs#L181) 只接受 tcp。[首次登录](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerList.cs#L262) 和 [重连](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ReconnectManager.cs#L118) 都使用这一地址。
- [频道工厂](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.API.cs#L39) 在 WebGL 或强制 WebSocket 时选择 WS 频道。[频道连接](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/WebSocketNetworkChannel.cs#L46) 保留原 URI，[套接字包装](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Socket/WebSocketNetSocket.cs#L86) 直接使用该 URL，直至 [WebGL 实现](../../../Unity/Assets/3rdPlugins/WebSocket/Plugins/WebGL/WebSocket.jslib#L165) 调用浏览器构造函数。这是两个端点的契约差异，未覆盖仓库外网关或外部定制配置。

### 逐文件机械检查的解释

[编码规范](../../../.claude/rules/coding/coding-standards.md#L3) 和 [异步规则](../../../.claude/rules/framework/uni-task-async.md#L3) 作用于全部 C#，未列出整个 Server 的豁免。服务端使用 .NET 8、ASP.NET Core、Dataflow、Quartz 和 MongoDB。下表按仓库规则记录偏差，不据此要求盲目替换平台接口。生成和内嵌文件按约定仅评估接入，标记供追溯。

| 标志 | 非生成、非内嵌文件数 | 判定口径 |
|---|---:|---|
| T | 87 | 语义绑定至 System.Threading.Tasks.Task 或对应泛型，包括签名。 |
| L | 24 | 调用绑定至 System.Linq.Enumerable 或 Queryable。未将仅导入命名空间算入。 |
| R | 19 | 选定 Type 元数据方法、Activator.CreateInstance 或 System.Reflection 调用。含编译工具，不能全视为运行时反射。 |
| F / E | 29 / 8 | 私有实例字段不以 m_ 开头、枚举不以 E 开头。 |
| D / P / V | 109 / 46 / 64 | 声明缺少 summary 或同一行开闭，参数文档名称未匹配，非 void 方法缺 returns。按语法和前导注释筛查，包含重写及接口成员，属复查线索。 |
| H / S / Z | 21 / 57 / 65 | 超过 500 物理行、存在行首恰四个空格后接非空白字符、末尾没有换行。S 可能是对齐，Z 含旧文件。 |
| A | 0 | 未发现需检查 Async 后缀的手写 UniTask 入口，也未见 Unity 的 StartCoroutine。 |

这些数字按命中文件计，同一文件可出现多个标记。Q02 中 87、24、19 三类合并去重共有 108 份手写文件。排除编译期 CodeGenerator 后，分别为 86、21、18 个文件。语义检查按 Debug 对应的条件编译符号执行，Release 单独构建。没有对每个可能的编译宏组合、注释语义或未使用导入作穷尽证明。

<a id="coverage"></a>

## 全量清单

以下按 `git -c core.quotepath=false ls-files Server` 的顺序从 001 编号，根目录文件合并显示，**每个文件一行**。路径相对 Server，分组标题注明所在工程。行数为文本物理行，二进制改列字节。问题列同时包含主要位置与相关调用方。“未见单项”仅表示在对应范围内未形成独立发现，不能作为运行验收结论。运行证据与后续验收建议见上文。标志后的数字为第一处命中行，H、Z 除外。每组折叠表可展开。


<details>
<summary>Server　｜　7 个文件，369 文本行</summary>

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 001 | [.config/dotnet-tools.json](../../../Server/.config/dotnet-tools.json) | 5 | 工程 | 工具清单 | — |
| 002 | [.dockerignore](../../../Server/.dockerignore) | 24 | 工程 | 构建上下文 | — |
| 003 | [.gitignore](../../../Server/.gitignore) | 11 | 工程 | 忽略规则 | — |
| 004 | [Dockerfile](../../../Server/Dockerfile) | 26 | 工程 | [O06](#o06)、入口发布 | — |
| 692 | [Server.sln](../../../Server/Server.sln) | 248 | 工程 | 32 项均匹配 | — |
| 693 | [docker-compose.yml](../../../Server/docker-compose.yml) | 55 | 工程 | [N16](#n16)、[O06](#o06)、[O08](#o08)、外部挂载 | — |
| 694 | [logo.png](../../../Server/logo.png) | 602362 B | 资源 | PNG 头已核对 | — |

</details>

<details>
<summary>Server/Framework/FuFramework.Core.Config　｜　11 个文件，2,236 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 005 | [FuFramework.Core.Config.csproj](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config.csproj) | 4 | 工程引用 | 未见单项 | — |
| 006 | [FuFramework.Core.Config/BaseDataTable.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/BaseDataTable.cs) | 163 | 源码 | 未见单项 | T18 L66 |
| 007 | [FuFramework.Core.Config/BeanBase.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/BeanBase.cs) | 12 | 源码 | 未见单项 | — |
| 008 | [FuFramework.Core.Config/ByteBuf.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ByteBuf.cs) | 1728 | 源码 | [U01](#u01)、[Q03](#q03) | F13 D13 P234 V234 H |
| 009 | [FuFramework.Core.Config/EDeserializeError.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/EDeserializeError.cs) | 20 | 源码 | 未见单项 | — |
| 010 | [FuFramework.Core.Config/IConfigManager.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/IConfigManager.cs) | 46 | 源码 | 未见单项 | — |
| 011 | [FuFramework.Core.Config/IDataTable.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/IDataTable.cs) | 94 | 源码 | 未见单项 | T21 |
| 012 | [FuFramework.Core.Config/ITypeId.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/ITypeId.cs) | 13 | 源码 | 未见单项 | — |
| 013 | [FuFramework.Core.Config/SegmentSaveState.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/SegmentSaveState.cs) | 28 | 源码 | 未见单项 | — |
| 014 | [FuFramework.Core.Config/SerializationException.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/SerializationException.cs) | 31 | 源码 | 未见单项 | — |
| 015 | [FuFramework.Core.Config/StringUtil.cs](../../../Server/Framework/FuFramework.Core.Config/FuFramework.Core.Config/StringUtil.cs) | 97 | 源码 | [U02](#u02) | R30 |

</details>

<details>
<summary>Server/Framework/FuFramework.Core　｜　55 个文件，5,835 文本行</summary>

直接项目引用　DataBase、NetWork.HTTP、NetWork、Utility。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 016 | [FuFramework.Core.Abstractions.Agent/IComponentAgent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Agent/IComponentAgent.cs) | 82 | 源码 | 未见单项 | T50 V50 |
| 017 | [FuFramework.Core.Abstractions.Attribute/ComponentTypeAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/ComponentTypeAttribute.cs) | 29 | 源码 | 未见单项 | — |
| 018 | [FuFramework.Core.Abstractions.Attribute/DiscardAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/DiscardAttribute.cs) | 11 | 源码 | 未见单项 | — |
| 019 | [FuFramework.Core.Abstractions.Attribute/FuncAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/FuncAttribute.cs) | 24 | 源码 | 未见单项 | — |
| 020 | [FuFramework.Core.Abstractions.Attribute/ServiceAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/ServiceAttribute.cs) | 11 | 源码 | 未见单项 | — |
| 021 | [FuFramework.Core.Abstractions.Attribute/ThreadSafeAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/ThreadSafeAttribute.cs) | 11 | 源码 | 未见单项 | — |
| 022 | [FuFramework.Core.Abstractions.Attribute/TimeOutAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Attribute/TimeOutAttribute.cs) | 33 | 源码 | [A13](#a13) | — |
| 023 | [FuFramework.Core.Abstractions.Events/EventInfoAttribute.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Events/EventInfoAttribute.cs) | 24 | 源码 | 未见单项 | — |
| 024 | [FuFramework.Core.Abstractions.Events/GameEventArgs.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Events/GameEventArgs.cs) | 10 | 源码 | 未见单项 | — |
| 025 | [FuFramework.Core.Abstractions.Events/IEventListener.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Events/IEventListener.cs) | 37 | 源码 | 未见单项 | T28 |
| 026 | [FuFramework.Core.Abstractions.Exception/AssertionArgumentException.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Exception/AssertionArgumentException.cs) | 25 | 源码 | 未见单项 | — |
| 027 | [FuFramework.Core.Abstractions.Timer/ICrossDay.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Timer/ICrossDay.cs) | 16 | 源码 | 未见单项 | T15 |
| 028 | [FuFramework.Core.Abstractions.Timer/ICrossHour.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions.Timer/ICrossHour.cs) | 16 | 源码 | 未见单项 | T15 |
| 029 | [FuFramework.Core.Abstractions/IActor.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IActor.cs) | 99 | 源码 | 未见单项 | T55 |
| 030 | [FuFramework.Core.Abstractions/IComponent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IComponent.cs) | 12 | 源码 | 未见单项 | — |
| 031 | [FuFramework.Core.Abstractions/IState.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IState.cs) | 41 | 源码 | 未见单项 | T21 |
| 032 | [FuFramework.Core.Abstractions/IWorker.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IWorker.cs) | 73 | 源码 | 未见单项 | T29 |
| 033 | [FuFramework.Core.Abstractions/IWorkerActor.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/IWorkerActor.cs) | 69 | 源码 | [A12](#a12) | T30 |
| 034 | [FuFramework.Core.Abstractions/RuntimeContext.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/RuntimeContext.cs) | 52 | 源码 | 未见单项 | — |
| 035 | [FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs) | 71 | 源码 | [A03](#a03)、[A04](#a04)、[A05](#a05)、[O10](#o10) | T15 |
| 036 | [FuFramework.Core.Actors.Impl/ActionWrapper.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionWrapper.cs) | 72 | 源码 | [A05](#a05)、[O10](#o10) | T36 |
| 037 | [FuFramework.Core.Actors.Impl/ActorLimit.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActorLimit.cs) | 128 | 源码 | [Q03](#q03) | F61 E17 D29 P31 V31 |
| 038 | [FuFramework.Core.Actors.Impl/FuncAsyncWrapper.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncAsyncWrapper.cs) | 73 | 源码 | [A05](#a05)、[O10](#o10) | T16 |
| 039 | [FuFramework.Core.Actors.Impl/FuncWrapper.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/FuncWrapper.cs) | 74 | 源码 | [A05](#a05)、[O10](#o10) | T37 |
| 040 | [FuFramework.Core.Actors.Impl/WorkWrapper.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkWrapper.cs) | 59 | 源码 | [A04](#a04) | T30 |
| 041 | [FuFramework.Core.Actors.Impl/WorkerActor.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs) | 391 | 源码 | [A02](#a02)、[A03](#a03)、[A04](#a04)、[A05](#a05) | T58 V99 |
| 042 | [FuFramework.Core.Actors/Actor.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs) | 369 | 源码 | [D03](#d03)、[D05](#d05)、[D09](#d09)、[A04](#a04)、[A10](#a10)、[N09](#n09) | T102 L34 R136 F29 V203 |
| 043 | [FuFramework.Core.Actors/ActorManager.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/ActorManager.cs) | 536 | 源码 | [D03](#d03)、[D05](#d05)、[A02](#a02)、[A04](#a04)、[A05](#a05)、[A07](#a07)、[A09](#a09)、[A10](#a10)、[N09](#n09) | T55 D23 H |
| 044 | [FuFramework.Core.BaseHandler/BaseComponentHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs) | 73 | 源码 | [A04](#a04)、[A06](#a06) | T34 |
| 045 | [FuFramework.Core.BaseHandler/BaseMessageHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseMessageHandler.cs) | 115 | 源码 | [A13](#a13)、[Q03](#q03)、[V03](#v03) | T41 F17 D17 |
| 046 | [FuFramework.Core.BaseHandler/GlobalComponentHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/GlobalComponentHandler.cs) | 43 | 源码 | 未见单项 | T18 R22 |
| 047 | [FuFramework.Core.BaseHandler/PlayerComponentHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/PlayerComponentHandler.cs) | 45 | 源码 | 未见单项 | T17 |
| 048 | [FuFramework.Core.Components/BaseComponent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/BaseComponent.cs) | 106 | 源码 | [D09](#d09) | T68 F14 D14 |
| 049 | [FuFramework.Core.Components/ComponentRegister.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/ComponentRegister.cs) | 200 | 源码 | [A02](#a02)、[Q02](#q02) | T69 R73 |
| 050 | [FuFramework.Core.Components/StateComponent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Components/StateComponent.cs) | 317 | 源码 | [D01](#d01)、[D03](#d03)、[D05](#d05)、[D06](#d06)、[D09](#d09)、[D10](#d10)、[D12](#d12)、[A02](#a02)、[N09](#n09)、[V04](#v04) | T22 D22 V66 |
| 051 | [FuFramework.Core.Events/EventDispatcher.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Events/EventDispatcher.cs) | 82 | 源码 | [N05](#n05) | T30 |
| 052 | [FuFramework.Core.Events/EventListener.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Events/EventListener.cs) | 59 | 源码 | 未见单项 | T31 |
| 053 | [FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs) | 368 | 源码 | [A02](#a02)、[A11](#a11) | T62 V62 |
| 054 | [FuFramework.Core.Hotfix.Agent/FuncComponentAgent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/FuncComponentAgent.cs) | 11 | 源码 | 未见单项 | — |
| 055 | [FuFramework.Core.Hotfix.Agent/StateComponentAgent.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/StateComponentAgent.cs) | 17 | 源码 | 未见单项 | — |
| 056 | [FuFramework.Core.Hotfix/DllLoader.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/DllLoader.cs) | 65 | 源码 | 未见单项 | — |
| 057 | [FuFramework.Core.Hotfix/HotfixManager.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixManager.cs) | 271 | 源码 | [O01](#o01)、[O02](#o02)、[O06](#o06)、[Q01](#q01) | T65 P127 V127 |
| 058 | [FuFramework.Core.Hotfix/HotfixModule.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/HotfixModule.cs) | 525 | 源码 | [N14](#n14)、[O01](#o01)、[O02](#o02) | T158 L330 R109 F28 H |
| 059 | [FuFramework.Core.Hotfix/IHotfixBridge.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/IHotfixBridge.cs) | 25 | 源码 | 未见单项 | T17 |
| 060 | [FuFramework.Core.Hotfix/MultiAgentImpException.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix/MultiAgentImpException.cs) | 11 | 源码 | 未见单项 | D5 P7 |
| 061 | [FuFramework.Core.Timer.Handler/ITimerHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer.Handler/ITimerHandler.cs) | 19 | 源码 | 未见单项 | T18 |
| 062 | [FuFramework.Core.Timer.Handler/NotHotfixTimerHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer.Handler/NotHotfixTimerHandler.cs) | 29 | 源码 | 未见单项 | T17 |
| 063 | [FuFramework.Core.Timer.Handler/TimerHandler.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer.Handler/TimerHandler.cs) | 31 | 源码 | 未见单项 | T19 |
| 064 | [FuFramework.Core.Timer/GlobalTimer.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/GlobalTimer.cs) | 98 | 源码 | [D01](#d01)、[D03](#d03)、[D05](#d05)、[D10](#d10)、[A09](#a09)、[V04](#v04) | T20 V41 |
| 065 | [FuFramework.Core.Timer/QuartzTimer.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Timer/QuartzTimer.cs) | 504 | 源码 | [A02](#a02)、[A11](#a11) | T35 V427 H |
| 066 | [FuFramework.Core.Utility/ActorIdGenerator.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/ActorIdGenerator.cs) | 200 | 源码 | [A01](#a01)、[A08](#a08) | D18 P108 V108 |
| 067 | [FuFramework.Core.Utility/AgentCallback.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/AgentCallback.cs) | 40 | 源码 | 未见单项 | T28 |
| 068 | [FuFramework.Core.Utility/IAgentCallback.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/IAgentCallback.cs) | 26 | 源码 | 未见单项 | T19 |
| 069 | [FuFramework.Core.Utility/StatisticsTool.cs](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Utility/StatisticsTool.cs) | 97 | 源码 | 未见单项 | T27 F18 D16 |
| 070 | [FuFramework.Core.csproj](../../../Server/Framework/FuFramework.Core/FuFramework.Core.csproj) | 10 | 工程引用 | 未见单项 | — |

</details>

<details>
<summary>Server/Framework/FuFramework.DataBase　｜　14 个文件，1,615 文本行</summary>

直接项目引用　Utility、Foundation.Hash。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 071 | [FuFramework.DataBase.Abstractions/DbOptions.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/DbOptions.cs) | 22 | 源码 | 未见单项 | — |
| 072 | [FuFramework.DataBase.Abstractions/ICacheState.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/ICacheState.cs) | 34 | 源码 | 未见单项 | V16 |
| 073 | [FuFramework.DataBase.Abstractions/IDatabaseService.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/IDatabaseService.cs) | 178 | 源码 | 未见单项 | T18 |
| 074 | [FuFramework.DataBase.Abstractions/ISafeCreate.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/ISafeCreate.cs) | 17 | 源码 | 未见单项 | — |
| 075 | [FuFramework.DataBase.Abstractions/ISafeDelete.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/ISafeDelete.cs) | 17 | 源码 | 未见单项 | — |
| 076 | [FuFramework.DataBase.Abstractions/ISafeUpdate.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Abstractions/ISafeUpdate.cs) | 17 | 源码 | 未见单项 | — |
| 077 | [FuFramework.DataBase.Mongo/CacheState.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/CacheState.cs) | 20 | 源码 | [D13](#d13) | — |
| 078 | [FuFramework.DataBase.Mongo/MongoDbContext.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbContext.cs) | 11 | 源码 | 未见单项 | D5 |
| 079 | [FuFramework.DataBase.Mongo/MongoDbService.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoDbService.cs) | 768 | 源码 | [D04](#d04)、[D05](#d05)、[D06](#d06)、[D07](#d07)、[D11](#d11)、[D12](#d12)、[D13](#d13)、[O03](#o03)、[O09](#o09)、[U09](#u09)、[V01](#v01)、[V02](#v02)、[V04](#v04) | T111 L125 R295 F96 D71 P77 V123 H |
| 080 | [FuFramework.DataBase.Mongo/MongoIndexAttribute.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Mongo/MongoIndexAttribute.cs) | 25 | 源码 | 未见单项 | — |
| 081 | [FuFramework.DataBase.Storage/StateHash.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.Storage/StateHash.cs) | 63 | 源码 | [D01](#d01)、[D05](#d05)、[D11](#d11)、[D13](#d13)、[V04](#v04) | D12 P24 V58 |
| 082 | [FuFramework.DataBase.csproj](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase.csproj) | 8 | 工程引用 | 未见单项 | — |
| 083 | [FuFramework.DataBase/BaseCacheState.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/BaseCacheState.cs) | 151 | 源码 | [D11](#d11)、[D13](#d13) | F15 D15 V55 |
| 084 | [FuFramework.DataBase/GameDb.cs](../../../Server/Framework/FuFramework.DataBase/FuFramework.DataBase/GameDb.cs) | 284 | 源码 | [D04](#d04)、[D06](#d06)、[O03](#o03) | T26 |

</details>

<details>
<summary>Server/Framework/FuFramework.Foundation.Hash　｜　9 个文件，1,756 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 085 | [FuFramework.Foundation.Hash.csproj](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash.csproj) | 5 | 工程引用 | 未见单项 | — |
| 086 | [FuFramework.Foundation.Hash/CrcHelper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/CrcHelper.cs) | 753 | 源码 | [U11](#u11) | F110 D21 P38 V55 H |
| 087 | [FuFramework.Foundation.Hash/HmacSha256Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/HmacSha256Helper.cs) | 30 | 源码 | 未见单项 | — |
| 088 | [FuFramework.Foundation.Hash/Md5Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Md5Helper.cs) | 155 | 源码 | [U12](#u12) | — |
| 089 | [FuFramework.Foundation.Hash/MurmurHash3Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/MurmurHash3Helper.cs) | 100 | 源码 | 未见单项 | — |
| 090 | [FuFramework.Foundation.Hash/Sha1Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Sha1Helper.cs) | 117 | 源码 | 未见单项 | — |
| 091 | [FuFramework.Foundation.Hash/Sha256Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Sha256Helper.cs) | 108 | 源码 | 未见单项 | — |
| 092 | [FuFramework.Foundation.Hash/Sha512Helper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/Sha512Helper.cs) | 108 | 源码 | 未见单项 | — |
| 093 | [FuFramework.Foundation.Hash/XxHashHelper.cs](../../../Server/Framework/FuFramework.Foundation.Hash/FuFramework.Foundation.Hash/XxHashHelper.cs) | 380 | 源码 | 未见单项 | P25 V25 |

</details>

<details>
<summary>Server/Framework/FuFramework.Foundation.Http.Normalization　｜　5 个文件，468 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 094 | [FuFramework.Foundation.Http.Normalization.csproj](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization.csproj) | 3 | 工程引用 | 未见单项 | — |
| 095 | [FuFramework.Foundation.Http.Normalization/HttpJsonCodeDescriptionAttribute.cs](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonCodeDescriptionAttribute.cs) | 26 | 源码 | 未见单项 | — |
| 096 | [FuFramework.Foundation.Http.Normalization/HttpJsonResult.cs](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResult.cs) | 377 | 源码 | [N12](#n12) | — |
| 097 | [FuFramework.Foundation.Http.Normalization/HttpJsonResultData.cs](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResultData.cs) | 28 | 源码 | 未见单项 | — |
| 098 | [FuFramework.Foundation.Http.Normalization/HttpJsonResultHelper.cs](../../../Server/Framework/FuFramework.Foundation.Http.Normalization/FuFramework.Foundation.Http.Normalization/HttpJsonResultHelper.cs) | 34 | 源码 | [U05](#u05) | D11 P11 V11 |

</details>

<details>
<summary>Server/Framework/FuFramework.Foundation.Json　｜　2 个文件，382 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 099 | [FuFramework.Foundation.Json.csproj](../../../Server/Framework/FuFramework.Foundation.Json/FuFramework.Foundation.Json.csproj) | 3 | 工程引用 | 未见单项 | — |
| 100 | [FuFramework.Foundation.Json/JsonHelper.cs](../../../Server/Framework/FuFramework.Foundation.Json/FuFramework.Foundation.Json/JsonHelper.cs) | 379 | 源码 | [O09](#o09) | — |

</details>

<details>
<summary>Server/Framework/FuFramework.Foundation.Logger　｜　4 个文件，1,149 文本行</summary>

直接项目引用　Foundation.Json。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 101 | [FuFramework.Foundation.Logger.csproj](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger.csproj) | 9 | 工程引用 | 未见单项 | — |
| 102 | [FuFramework.Foundation.Logger/LogHandler.cs](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHandler.cs) | 105 | 源码 | 未见单项 | D16 V41 |
| 103 | [FuFramework.Foundation.Logger/LogHelper.cs](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogHelper.cs) | 920 | 源码 | [O10](#o10)、[O11](#o11) | H |
| 104 | [FuFramework.Foundation.Logger/LogOptions.cs](../../../Server/Framework/FuFramework.Foundation.Logger/FuFramework.Foundation.Logger/LogOptions.cs) | 115 | 源码 | 未见单项 | P95 |

</details>

<details>
<summary>Server/Framework/FuFramework.GameAnalytics　｜　5 个文件，251 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 105 | [FuFramework.GameAnalytics.csproj](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics.csproj) | 4 | 工程引用 | 未见单项 | — |
| 106 | [FuFramework.GameAnalytics/ErrorLevel.cs](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics/ErrorLevel.cs) | 32 | 源码 | 未见单项 | — |
| 107 | [FuFramework.GameAnalytics/GameAnalyticsHelper.cs](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics/GameAnalyticsHelper.cs) | 171 | 源码 | [O08](#o08) | D12 |
| 108 | [FuFramework.GameAnalytics/ProgressionStatus.cs](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics/ProgressionStatus.cs) | 24 | 源码 | 未见单项 | E6 |
| 109 | [FuFramework.GameAnalytics/ResourceFlowType.cs](../../../Server/Framework/FuFramework.GameAnalytics/FuFramework.GameAnalytics/ResourceFlowType.cs) | 20 | 源码 | 未见单项 | E6 |

</details>

<details>
<summary>Server/Framework/FuFramework.Monitor　｜　7 个文件，443 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 110 | [FuFramework.Monitor.Account/MetricsAccountHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Account/MetricsAccountHelper.cs) | 23 | 源码 | [O13](#o13) | D10 |
| 111 | [FuFramework.Monitor.DataBase/MetricsDataBaseHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.DataBase/MetricsDataBaseHelper.cs) | 86 | 源码 | [O13](#o13) | D10 |
| 112 | [FuFramework.Monitor.Discovery/MetricsDiscoveryHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Discovery/MetricsDiscoveryHelper.cs) | 16 | 源码 | [O13](#o13) | D10 |
| 113 | [FuFramework.Monitor.NetWork/MetricsNetWorkHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.NetWork/MetricsNetWorkHelper.cs) | 209 | 源码 | [O13](#o13) | D5 |
| 114 | [FuFramework.Monitor.Player/MetricsPlayerHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.Player/MetricsPlayerHelper.cs) | 44 | 源码 | [O13](#o13) | D10 |
| 115 | [FuFramework.Monitor.csproj](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor.csproj) | 9 | 工程引用 | 未见单项 | — |
| 116 | [FuFramework.Monitor/MetricsHelper.cs](../../../Server/Framework/FuFramework.Monitor/FuFramework.Monitor/MetricsHelper.cs) | 56 | 源码 | [O12](#o12) | T42 D13 |

</details>

<details>
<summary>Server/Framework/FuFramework.NetWork.Abstractions　｜　26 个文件，928 文本行</summary>

直接项目引用　Utility、SuperSocket.Server.Abstractions。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 117 | [FuFramework.NetWork.Abstractions.csproj](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions.csproj) | 7 | 工程引用 | 未见单项 | — |
| 118 | [FuFramework.NetWork.Abstractions/ICommandInfo.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/ICommandInfo.cs) | 22 | 源码 | 未见单项 | — |
| 119 | [FuFramework.NetWork.Abstractions/IHeartBeatMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IHeartBeatMessage.cs) | 8 | 源码 | 未见单项 | — |
| 120 | [FuFramework.NetWork.Abstractions/IInnerNetworkMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IInnerNetworkMessage.cs) | 48 | 源码 | 未见单项 | — |
| 121 | [FuFramework.NetWork.Abstractions/IMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IMessage.cs) | 13 | 源码 | 未见单项 | — |
| 122 | [FuFramework.NetWork.Abstractions/IMessageCompressHandler.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IMessageCompressHandler.cs) | 14 | 源码 | 未见单项 | — |
| 123 | [FuFramework.NetWork.Abstractions/IMessageDecoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IMessageDecoderHandler.cs) | 34 | 源码 | 未见单项 | — |
| 124 | [FuFramework.NetWork.Abstractions/IMessageDecompressHandler.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IMessageDecompressHandler.cs) | 14 | 源码 | 未见单项 | — |
| 125 | [FuFramework.NetWork.Abstractions/IMessageEncoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IMessageEncoderHandler.cs) | 37 | 源码 | 未见单项 | — |
| 126 | [FuFramework.NetWork.Abstractions/INetWorkChannel.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INetWorkChannel.cs) | 86 | 源码 | [Q01](#q01)、[Q02](#q02) | T33 |
| 127 | [FuFramework.NetWork.Abstractions/INetworkMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INetworkMessage.cs) | 35 | 源码 | 未见单项 | — |
| 128 | [FuFramework.NetWork.Abstractions/INetworkMessageHeader.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INetworkMessageHeader.cs) | 27 | 源码 | 未见单项 | — |
| 129 | [FuFramework.NetWork.Abstractions/INotifyMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/INotifyMessage.cs) | 8 | 源码 | 未见单项 | — |
| 130 | [FuFramework.NetWork.Abstractions/IOuterNetworkMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IOuterNetworkMessage.cs) | 53 | 源码 | 未见单项 | — |
| 131 | [FuFramework.NetWork.Abstractions/IRequestMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IRequestMessage.cs) | 8 | 源码 | 未见单项 | — |
| 132 | [FuFramework.NetWork.Abstractions/IResponseMessage.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IResponseMessage.cs) | 12 | 源码 | 未见单项 | — |
| 133 | [FuFramework.NetWork.Abstractions/IRpcResult.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IRpcResult.cs) | 22 | 源码 | 未见单项 | — |
| 134 | [FuFramework.NetWork.Abstractions/IRpcSession.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/IRpcSession.cs) | 23 | 源码 | 未见单项 | T16 |
| 135 | [FuFramework.NetWork.Abstractions/MessageCodeDescriptionAttribute.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageCodeDescriptionAttribute.cs) | 24 | 源码 | 未见单项 | — |
| 136 | [FuFramework.NetWork.Abstractions/MessageHelper.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageHelper.cs) | 45 | 源码 | [N02](#n02) | — |
| 137 | [FuFramework.NetWork.Abstractions/MessageIdAttribute.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageIdAttribute.cs) | 43 | 源码 | 未见单项 | — |
| 138 | [FuFramework.NetWork.Abstractions/MessageIdUtility.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageIdUtility.cs) | 38 | 源码 | 未见单项 | — |
| 139 | [FuFramework.NetWork.Abstractions/MessageMappingAttribute.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageMappingAttribute.cs) | 24 | 源码 | 未见单项 | — |
| 140 | [FuFramework.NetWork.Abstractions/MessageOperationType.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageOperationType.cs) | 72 | 源码 | 未见单项 | E6 |
| 141 | [FuFramework.NetWork.Abstractions/MessageProtoHelper.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageProtoHelper.cs) | 177 | 源码 | [N13](#n13)、[U03](#u03)、[Q02](#q02) | R137 D15 |
| 142 | [FuFramework.NetWork.Abstractions/MessageRpcMappingAttribute.cs](../../../Server/Framework/FuFramework.NetWork.Abstractions/FuFramework.NetWork.Abstractions/MessageRpcMappingAttribute.cs) | 34 | 源码 | [N14](#n14) | — |

</details>

<details>
<summary>Server/Framework/FuFramework.NetWork.HTTP　｜　15 个文件，841 文本行</summary>

直接项目引用　NetWork.Abstractions、NetWork、ProtoBuf.Net、Utility、Foundation.Hash、Foundation.Http.Normalization。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 143 | [FuFramework.NetWork.HTTP.csproj](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP.csproj) | 16 | 工程引用 | 未见单项 | — |
| 144 | [FuFramework.NetWork.HTTP/BaseHttpHandler.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/BaseHttpHandler.cs) | 132 | 源码 | [U12](#u12) | T43 |
| 145 | [FuFramework.NetWork.HTTP/HttpHandler.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpHandler.cs) | 184 | 源码 | [N12](#n12)、[O10](#o10) | T36 R143 D26 V36 |
| 146 | [FuFramework.NetWork.HTTP/HttpMessageMappingAttribute.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpMessageMappingAttribute.cs) | 53 | 源码 | 未见单项 | — |
| 147 | [FuFramework.NetWork.HTTP/HttpMessageRequestAttribute.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpMessageRequestAttribute.cs) | 35 | 源码 | 未见单项 | — |
| 148 | [FuFramework.NetWork.HTTP/HttpMessageRequestBase.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpMessageRequestBase.cs) | 11 | 源码 | 未见单项 | — |
| 149 | [FuFramework.NetWork.HTTP/HttpMessageResponseAttribute.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpMessageResponseAttribute.cs) | 35 | 源码 | 未见单项 | — |
| 150 | [FuFramework.NetWork.HTTP/HttpMessageResponseBase.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpMessageResponseBase.cs) | 11 | 源码 | 未见单项 | — |
| 151 | [FuFramework.NetWork.HTTP/HttpStatusCode.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpStatusCode.cs) | 27 | 源码 | 未见单项 | — |
| 152 | [FuFramework.NetWork.HTTP/HttpStatusMessage.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/HttpStatusMessage.cs) | 37 | 源码 | 未见单项 | — |
| 153 | [FuFramework.NetWork.HTTP/IHttpAopHandler.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/IHttpAopHandler.cs) | 25 | 源码 | 未见单项 | — |
| 154 | [FuFramework.NetWork.HTTP/IHttpHandler.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/IHttpHandler.cs) | 35 | 源码 | 未见单项 | T24 |
| 155 | [FuFramework.NetWork.HTTP/MessageHttpObject.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/MessageHttpObject.cs) | 60 | 源码 | 未见单项 | — |
| 156 | [FuFramework.NetWork.HTTP/PreservePropertyCasingSchemaFilter.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/PreservePropertyCasingSchemaFilter.cs) | 35 | 源码 | 未见单项 | R24 |
| 157 | [FuFramework.NetWork.HTTP/SwaggerOperationFilter.cs](../../../Server/Framework/FuFramework.NetWork.HTTP/FuFramework.NetWork.HTTP/SwaggerOperationFilter.cs) | 145 | 源码 | [N12](#n12) | L44 R44 F20 D141 P141 V141 |

</details>

<details>
<summary>Server/Framework/FuFramework.NetWork.Message　｜　10 个文件，445 文本行</summary>

直接项目引用　NetWork。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 158 | [FuFramework.NetWork.Message.csproj](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message.csproj) | 6 | 工程引用 | 未见单项 | — |
| 159 | [FuFramework.NetWork.Message/BaseMessageDecoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/BaseMessageDecoderHandler.cs) | 47 | 源码 | 未见单项 | — |
| 160 | [FuFramework.NetWork.Message/BaseMessageEncoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/BaseMessageEncoderHandler.cs) | 101 | 源码 | [N02](#n02)、[N03](#n03) | — |
| 161 | [FuFramework.NetWork.Message/ClientMessageDecoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageDecoderHandler.cs) | 61 | 源码 | [N02](#n02) | — |
| 162 | [FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/ClientMessageEncoderHandler.cs) | 52 | 源码 | [N02](#n02)、[N03](#n03)、[N08](#n08) | — |
| 163 | [FuFramework.NetWork.Message/DefaultMessageCompressHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageCompressHandler.cs) | 20 | 源码 | [N02](#n02) | — |
| 164 | [FuFramework.NetWork.Message/DefaultMessageDecoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageDecoderHandler.cs) | 50 | 源码 | 未见单项 | — |
| 165 | [FuFramework.NetWork.Message/DefaultMessageDecompressHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageDecompressHandler.cs) | 20 | 源码 | [N02](#n02) | — |
| 166 | [FuFramework.NetWork.Message/DefaultMessageEncoderHandler.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/DefaultMessageEncoderHandler.cs) | 50 | 源码 | [N03](#n03) | F14 D14 |
| 167 | [FuFramework.NetWork.Message/MessageObjectPipelineFilter.cs](../../../Server/Framework/FuFramework.NetWork.Message/FuFramework.NetWork.Message/MessageObjectPipelineFilter.cs) | 38 | 源码 | [N01](#n01) | — |

</details>

<details>
<summary>Server/Framework/FuFramework.NetWork　｜　13 个文件，1,396 文本行</summary>

直接项目引用　NetWork.Abstractions、ProtoBuf.Net、Utility、SuperSocket.WebSocket.Server。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 168 | [FuFramework.NetWork.Messages/CommandInfo.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.Messages/CommandInfo.cs) | 68 | 源码 | 未见单项 | — |
| 169 | [FuFramework.NetWork.Messages/InnerMessageObjectHeader.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.Messages/InnerMessageObjectHeader.cs) | 16 | 源码 | 未见单项 | — |
| 170 | [FuFramework.NetWork.Messages/MessageObject.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.Messages/MessageObject.cs) | 165 | 源码 | [O11](#o11) | — |
| 171 | [FuFramework.NetWork.Messages/MessageObjectHeader.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.Messages/MessageObjectHeader.cs) | 35 | 源码 | 未见单项 | — |
| 172 | [FuFramework.NetWork.csproj](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork.csproj) | 9 | 工程引用 | 未见单项 | — |
| 173 | [FuFramework.NetWork/BaseNetWorkChannel.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/BaseNetWorkChannel.cs) | 221 | 源码 | [N06](#n06)、[N08](#n08)、[N15](#n15)、[Q01](#q01) | T87 F24 D36 P217 V217 |
| 174 | [FuFramework.NetWork/DefaultNetWorkChannel.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/DefaultNetWorkChannel.cs) | 23 | 源码 | 未见单项 | — |
| 175 | [FuFramework.NetWork/IMessageHandler.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/IMessageHandler.cs) | 38 | 源码 | 未见单项 | T29 |
| 176 | [FuFramework.NetWork/InnerNetworkMessage.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/InnerNetworkMessage.cs) | 224 | 源码 | 未见单项 | L196 F19 D19 V203 |
| 177 | [FuFramework.NetWork/OuterNetworkMessage.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/OuterNetworkMessage.cs) | 242 | 源码 | 未见单项 | L214 F19 D19 V221 |
| 178 | [FuFramework.NetWork/RpcData.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcData.cs) | 137 | 源码 | [N11](#n11) | T60 F13 D13 |
| 179 | [FuFramework.NetWork/RpcResult.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcResult.cs) | 66 | 源码 | 未见单项 | — |
| 180 | [FuFramework.NetWork/RpcSession.cs](../../../Server/Framework/FuFramework.NetWork/FuFramework.NetWork/RpcSession.cs) | 152 | 源码 | [N11](#n11) | T44 F17 |

</details>

<details>
<summary>Server/Framework/FuFramework.ProtoBuf.Net　｜　105 个文件，16,755 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 181 | [FuFramework.ProtoBuf.Net.csproj](../../../Server/Framework/FuFramework.ProtoBuf.Net/FuFramework.ProtoBuf.Net.csproj) | 4 | 工程引用 | 未见单项 | — |
| 182 | [FuFramework.ProtoBuf.Net/ProtoBufSerializerHelper.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/FuFramework.ProtoBuf.Net/ProtoBufSerializerHelper.cs) | 58 | 内嵌接入 | 接入未见单项 | — |
| 183 | [ProtoBuf.Meta/AttributeMap.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/AttributeMap.cs) | 94 | 内嵌接入 | 接入未见单项 | R30 F10 D6 P16 V21 |
| 184 | [ProtoBuf.Meta/BasicList.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/BasicList.cs) | 273 | 内嵌接入 | 接入未见单项 | F10 D6 P16 V27 |
| 185 | [ProtoBuf.Meta/CallbackSet.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/CallbackSet.cs) | 138 | 内嵌接入 | 接入未见单项 | R104 F11 D11 P97 V102 |
| 186 | [ProtoBuf.Meta/LockContentedEventArgs.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/LockContentedEventArgs.cs) | 19 | 内嵌接入 | 接入未见单项 | D15 P15 |
| 187 | [ProtoBuf.Meta/LockContentedEventHandler.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/LockContentedEventHandler.cs) | 6 | 内嵌接入 | 接入未见单项 | — |
| 188 | [ProtoBuf.Meta/MetaType.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/MetaType.cs) | 2350 | 内嵌接入 | 接入未见单项 | R512 F53 E43 D16 P20 V20 H |
| 189 | [ProtoBuf.Meta/MutableList.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/MutableList.cs) | 26 | 内嵌接入 | 接入未见单项 | D3 |
| 190 | [ProtoBuf.Meta/ProtoSyntax.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/ProtoSyntax.cs) | 16 | 内嵌接入 | 接入未见单项 | E6 |
| 191 | [ProtoBuf.Meta/RuntimeTypeModel.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/RuntimeTypeModel.cs) | 1174 | 内嵌接入 | 接入未见单项 | R864 F48 E25 D16 P41 V260 H |
| 192 | [ProtoBuf.Meta/SubType.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/SubType.cs) | 116 | 内嵌接入 | 接入未见单项 | F40 D13 P17 V17 |
| 193 | [ProtoBuf.Meta/TypeAddedEventArgs.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/TypeAddedEventArgs.cs) | 35 | 内嵌接入 | 接入未见单项 | D30 P30 |
| 194 | [ProtoBuf.Meta/TypeFormatEventArgs.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/TypeFormatEventArgs.cs) | 75 | 内嵌接入 | 接入未见单项 | F11 D11 P61 |
| 195 | [ProtoBuf.Meta/TypeFormatEventHandler.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/TypeFormatEventHandler.cs) | 6 | 内嵌接入 | 接入未见单项 | — |
| 196 | [ProtoBuf.Meta/TypeModel.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/TypeModel.cs) | 1730 | 内嵌接入 | 接入未见单项 | R912 F36 E102 D15 P19 V24 H |
| 197 | [ProtoBuf.Meta/ValueMember.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Meta/ValueMember.cs) | 940 | 内嵌接入 | 接入未见单项 | R420 F58 D15 P19 V19 H |
| 198 | [ProtoBuf.Serializers/ArrayDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ArrayDecorator.cs) | 173 | 内嵌接入 | 接入未见单项 | R36 F9 D7 P33 V77 |
| 199 | [ProtoBuf.Serializers/BlobSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/BlobSerializer.cs) | 32 | 内嵌接入 | 接入未见单项 | F10 D6 P18 V23 |
| 200 | [ProtoBuf.Serializers/BooleanSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/BooleanSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V25 |
| 201 | [ProtoBuf.Serializers/ByteSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ByteSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V25 |
| 202 | [ProtoBuf.Serializers/CharSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/CharSerializer.cs) | 26 | 内嵌接入 | 接入未见单项 | D6 P12 V22 |
| 203 | [ProtoBuf.Serializers/DateTimeSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/DateTimeSerializer.cs) | 50 | 内嵌接入 | 接入未见单项 | F10 D6 P20 V26 |
| 204 | [ProtoBuf.Serializers/DecimalSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/DecimalSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 205 | [ProtoBuf.Serializers/DefaultValueDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/DefaultValueDecorator.cs) | 42 | 内嵌接入 | 接入未见单项 | F8 D6 P16 V38 |
| 206 | [ProtoBuf.Serializers/DoubleSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/DoubleSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 207 | [ProtoBuf.Serializers/EnumSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/EnumSerializer.cs) | 132 | 内嵌接入 | 接入未见单项 | F23 D5 P15 V55 |
| 208 | [ProtoBuf.Serializers/FieldDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/FieldDecorator.cs) | 41 | 内嵌接入 | 接入未见单项 | R25 F8 D6 P16 V32 |
| 209 | [ProtoBuf.Serializers/GuidSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/GuidSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V25 |
| 210 | [ProtoBuf.Serializers/IProtoSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/IProtoSerializer.cs) | 39 | 内嵌接入 | 接入未见单项 | D5 |
| 211 | [ProtoBuf.Serializers/IProtoTypeSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/IProtoTypeSerializer.cs) | 14 | 内嵌接入 | 接入未见单项 | D5 P7 V7 |
| 212 | [ProtoBuf.Serializers/ISerializerProxy.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ISerializerProxy.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 213 | [ProtoBuf.Serializers/ImmutableCollectionDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ImmutableCollectionDecorator.cs) | 223 | 内嵌接入 | 接入未见单项 | R31 F11 D9 P25 V25 |
| 214 | [ProtoBuf.Serializers/Int16Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/Int16Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 215 | [ProtoBuf.Serializers/Int32Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/Int32Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 216 | [ProtoBuf.Serializers/Int64Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/Int64Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 217 | [ProtoBuf.Serializers/ListDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ListDecorator.cs) | 299 | 内嵌接入 | 接入未见单项 | R167 F11 D9 P57 V57 |
| 218 | [ProtoBuf.Serializers/MapDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/MapDecorator.cs) | 128 | 内嵌接入 | 接入未见单项 | R56 F10 D8 P32 V54 |
| 219 | [ProtoBuf.Serializers/MemberSpecifiedDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/MemberSpecifiedDecorator.cs) | 46 | 内嵌接入 | 接入未见单项 | R31 F8 D6 P18 V37 |
| 220 | [ProtoBuf.Serializers/NetObjectSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/NetObjectSerializer.cs) | 35 | 内嵌接入 | 接入未见单项 | F8 D6 P18 V26 |
| 221 | [ProtoBuf.Serializers/NullDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/NullDecorator.cs) | 62 | 内嵌接入 | 接入未见单项 | R26 D6 P16 V34 |
| 222 | [ProtoBuf.Serializers/ParseableSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ParseableSerializer.cs) | 58 | 内嵌接入 | 接入未见单项 | R23 F9 D7 P17 V17 |
| 223 | [ProtoBuf.Serializers/PropertyDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/PropertyDecorator.cs) | 100 | 内嵌接入 | 接入未见单项 | R59 F9 D7 P21 V47 |
| 224 | [ProtoBuf.Serializers/ProtoDecoratorBase.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/ProtoDecoratorBase.cs) | 23 | 内嵌接入 | 接入未见单项 | D5 P15 V22 |
| 225 | [ProtoBuf.Serializers/SByteSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/SByteSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 226 | [ProtoBuf.Serializers/SingleSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/SingleSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 227 | [ProtoBuf.Serializers/StringSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/StringSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V25 |
| 228 | [ProtoBuf.Serializers/SubItemSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/SubItemSerializer.cs) | 66 | 内嵌接入 | 接入未见单项 | F8 D6 P22 V22 |
| 229 | [ProtoBuf.Serializers/SurrogateSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/SurrogateSerializer.cs) | 119 | 内嵌接入 | 接入未见单项 | R53 F9 D7 P23 V23 |
| 230 | [ProtoBuf.Serializers/SystemTypeSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/SystemTypeSerializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V25 |
| 231 | [ProtoBuf.Serializers/TagDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/TagDecorator.cs) | 79 | 内嵌接入 | 接入未见单项 | F8 D6 P22 V22 |
| 232 | [ProtoBuf.Serializers/TimeSpanSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/TimeSpanSerializer.cs) | 43 | 内嵌接入 | 接入未见单项 | F10 D6 P18 V23 |
| 233 | [ProtoBuf.Serializers/TupleSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/TupleSerializer.cs) | 154 | 内嵌接入 | 接入未见单项 | R26 F9 D7 P21 V50 |
| 234 | [ProtoBuf.Serializers/TypeSerializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/TypeSerializer.cs) | 345 | 内嵌接入 | 接入未见单项 | R271 F9 D7 P49 V49 |
| 235 | [ProtoBuf.Serializers/UInt16Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/UInt16Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 236 | [ProtoBuf.Serializers/UInt32Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/UInt32Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 237 | [ProtoBuf.Serializers/UInt64Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/UInt64Serializer.cs) | 29 | 内嵌接入 | 接入未见单项 | D6 P16 V20 |
| 238 | [ProtoBuf.Serializers/UriDecorator.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf.Serializers/UriDecorator.cs) | 35 | 内嵌接入 | 接入未见单项 | D6 P16 V26 |
| 239 | [ProtoBuf/BclHelpers.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/BclHelpers.cs) | 700 | 内嵌接入 | 接入未见单项 | E14 D40 P94 V181 H |
| 240 | [ProtoBuf/BufferExtension.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/BufferExtension.cs) | 69 | 内嵌接入 | 接入未见单项 | F11 D11 P27 V13 |
| 241 | [ProtoBuf/BufferPool.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/BufferPool.cs) | 141 | 内嵌接入 | 接入未见单项 | F9 D5 P17 V50 |
| 242 | [ProtoBuf/DataFormat.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DataFormat.cs) | 41 | 内嵌接入 | 接入未见单项 | E6 |
| 243 | [ProtoBuf/DiscriminatedUnion128.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion128.cs) | 163 | 内嵌接入 | 接入未见单项 | D14 P73 V80 |
| 244 | [ProtoBuf/DiscriminatedUnion128Object.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion128Object.cs) | 174 | 内嵌接入 | 接入未见单项 | D14 P77 V84 |
| 245 | [ProtoBuf/DiscriminatedUnion32.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion32.cs) | 80 | 内嵌接入 | 接入未见单项 | D13 P32 V39 |
| 246 | [ProtoBuf/DiscriminatedUnion32Object.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion32Object.cs) | 91 | 内嵌接入 | 接入未见单项 | D13 P36 V43 |
| 247 | [ProtoBuf/DiscriminatedUnion64.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion64.cs) | 148 | 内嵌接入 | 接入未见单项 | D14 P65 V72 |
| 248 | [ProtoBuf/DiscriminatedUnion64Object.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnion64Object.cs) | 159 | 内嵌接入 | 接入未见单项 | D14 P69 V76 |
| 249 | [ProtoBuf/DiscriminatedUnionObject.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/DiscriminatedUnionObject.cs) | 36 | 内嵌接入 | 接入未见单项 | D10 P16 V16 |
| 250 | [ProtoBuf/Extensible.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/Extensible.cs) | 293 | 内嵌接入 | 接入未见单项 | F22 D22 P24 V24 |
| 251 | [ProtoBuf/ExtensibleUtil.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ExtensibleUtil.cs) | 108 | 内嵌接入 | 接入未见单项 | D77 P22 V22 |
| 252 | [ProtoBuf/Helpers.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/Helpers.cs) | 276 | 内嵌接入 | 接入未见单项 | R86 D19 P25 V25 |
| 253 | [ProtoBuf/IExtensible.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IExtensible.cs) | 27 | 内嵌接入 | 接入未见单项 | — |
| 254 | [ProtoBuf/IExtension.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IExtension.cs) | 46 | 内嵌接入 | 接入未见单项 | — |
| 255 | [ProtoBuf/IExtensionResettable.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IExtensionResettable.cs) | 12 | 内嵌接入 | 接入未见单项 | — |
| 256 | [ProtoBuf/IMeasuredProtoOutput.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IMeasuredProtoOutput.cs) | 18 | 内嵌接入 | 接入未见单项 | P12 V12 |
| 257 | [ProtoBuf/IProtoInput.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IProtoInput.cs) | 12 | 内嵌接入 | 接入未见单项 | P11 V11 |
| 258 | [ProtoBuf/IProtoOutput.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/IProtoOutput.cs) | 12 | 内嵌接入 | 接入未见单项 | P11 |
| 259 | [ProtoBuf/ImplicitFields.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ImplicitFields.cs) | 28 | 内嵌接入 | 接入未见单项 | E10 |
| 260 | [ProtoBuf/MeasureState.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/MeasureState.cs) | 33 | 内嵌接入 | 接入未见单项 | — |
| 261 | [ProtoBuf/MemberSerializationOptions.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/MemberSerializationOptions.cs) | 40 | 内嵌接入 | 接入未见单项 | E8 |
| 262 | [ProtoBuf/NetObjectCache.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/NetObjectCache.cs) | 186 | 内嵌接入 | 接入未见单项 | F31 D8 P18 V18 |
| 263 | [ProtoBuf/PrefixStyle.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/PrefixStyle.cs) | 24 | 内嵌接入 | 接入未见单项 | E6 |
| 264 | [ProtoBuf/ProtoAfterDeserializationAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoAfterDeserializationAttribute.cs) | 11 | 内嵌接入 | 接入未见单项 | D7 |
| 265 | [ProtoBuf/ProtoAfterSerializationAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoAfterSerializationAttribute.cs) | 11 | 内嵌接入 | 接入未见单项 | D7 |
| 266 | [ProtoBuf/ProtoBeforeDeserializationAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoBeforeDeserializationAttribute.cs) | 11 | 内嵌接入 | 接入未见单项 | D7 |
| 267 | [ProtoBuf/ProtoBeforeSerializationAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoBeforeSerializationAttribute.cs) | 11 | 内嵌接入 | 接入未见单项 | D7 |
| 268 | [ProtoBuf/ProtoContractAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoContractAttribute.cs) | 220 | 内嵌接入 | 接入未见单项 | F29 D11 P204 V204 |
| 269 | [ProtoBuf/ProtoConverterAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoConverterAttribute.cs) | 14 | 内嵌接入 | 接入未见单项 | — |
| 270 | [ProtoBuf/ProtoEnumAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoEnumAttribute.cs) | 46 | 内嵌接入 | 接入未见单项 | F12 D12 |
| 271 | [ProtoBuf/ProtoException.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoException.cs) | 26 | 内嵌接入 | 接入未见单项 | D11 P16 |
| 272 | [ProtoBuf/ProtoIgnoreAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoIgnoreAttribute.cs) | 12 | 内嵌接入 | 接入未见单项 | — |
| 273 | [ProtoBuf/ProtoIncludeAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoIncludeAttribute.cs) | 66 | 内嵌接入 | 接入未见单项 | — |
| 274 | [ProtoBuf/ProtoMapAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoMapAttribute.cs) | 29 | 内嵌接入 | 接入未见单项 | — |
| 275 | [ProtoBuf/ProtoMemberAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoMemberAttribute.cs) | 263 | 内嵌接入 | 接入未见单项 | F15 D15 P221 V233 |
| 276 | [ProtoBuf/ProtoPartialIgnoreAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoPartialIgnoreAttribute.cs) | 32 | 内嵌接入 | 接入未见单项 | — |
| 277 | [ProtoBuf/ProtoPartialMemberAttribute.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoPartialMemberAttribute.cs) | 36 | 内嵌接入 | 接入未见单项 | — |
| 278 | [ProtoBuf/ProtoReader.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoReader.cs) | 1537 | 内嵌接入 | 接入未见单项 | F15 D15 P128 V185 H |
| 279 | [ProtoBuf/ProtoTypeCode.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoTypeCode.cs) | 32 | 内嵌接入 | 接入未见单项 | E8 D10 |
| 280 | [ProtoBuf/ProtoWriter.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/ProtoWriter.cs) | 1077 | 内嵌接入 | 接入未见单项 | F15 D15 P102 V145 H |
| 281 | [ProtoBuf/SerializationContext.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/SerializationContext.cs) | 56 | 内嵌接入 | 接入未见单项 | F10 D10 |
| 282 | [ProtoBuf/Serializer.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/Serializer.cs) | 408 | 内嵌接入 | 接入未见单项 | D65 P28 V28 |
| 283 | [ProtoBuf/SubItemToken.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/SubItemToken.cs) | 20 | 内嵌接入 | 接入未见单项 | D9 P11 |
| 284 | [ProtoBuf/TimeSpanScale.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/TimeSpanScale.cs) | 12 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 285 | [ProtoBuf/WireType.cs](../../../Server/Framework/FuFramework.ProtoBuf.Net/ProtoBuf/WireType.cs) | 43 | 内嵌接入 | 接入未见单项 | E6 |

</details>

<details>
<summary>Server/Framework/FuFramework.StartUp　｜　9 个文件，1,676 文本行</summary>

直接项目引用　Monitor、NetWork.Abstractions、NetWork.HTTP、NetWork.Message、Utility、SuperSocket.Server、SuperSocket.Udp。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 286 | [FuFramework.StartUp.Abstractions/IAppStartUp.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.Abstractions/IAppStartUp.cs) | 45 | 源码 | 未见单项 | T14 V38 |
| 287 | [FuFramework.StartUp.Abstractions/IFetalExceptionExitHandler.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.Abstractions/IFetalExceptionExitHandler.cs) | 17 | 源码 | 未见单项 | — |
| 288 | [FuFramework.StartUp.Options/LauncherOptions.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.Options/LauncherOptions.cs) | 494 | 源码 | [V03](#v03) | — |
| 289 | [FuFramework.StartUp.csproj](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp.csproj) | 26 | 工程引用 | 未见单项 | — |
| 290 | [FuFramework.StartUp/AppEnter.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppEnter.cs) | 62 | 源码 | [O01](#o01) | T17 D15 P48 V25 |
| 291 | [FuFramework.StartUp/AppExitHandler.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppExitHandler.cs) | 118 | 源码 | [A06](#a06) | R40 D19 P63 |
| 292 | [FuFramework.StartUp/AppStartUpBase.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/AppStartUpBase.cs) | 694 | 源码 | [A04](#a04)、[A06](#a06)、[N01](#n01)、[N02](#n02)、[N16](#n16)、[O01](#o01)、[O03](#o03)、[O04](#o04)、[O05](#o05)、[O09](#o09)、[O13](#o13) | T78 R209 F63 D63 P668 V100 H |
| 293 | [FuFramework.StartUp/GameApp.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/GameApp.cs) | 188 | 源码 | [O09](#o09)、[V03](#v03) | T25 L80 R73 D23 P127 V33 |
| 294 | [FuFramework.StartUp/StartUpTagAttribute.cs](../../../Server/Framework/FuFramework.StartUp/FuFramework.StartUp/StartUpTagAttribute.cs) | 32 | 源码 | 未见单项 | — |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.ClientEngine　｜　29 个文件，2,926 文本行</summary>

直接项目引用　SuperSocket.Server.Abstractions。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 295 | [FuFramework.SuperSocket.ClientEngine.Proxy/HttpConnectProxy.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/HttpConnectProxy.cs) | 178 | 内嵌接入 | 接入未见单项 | D8 P27 |
| 296 | [FuFramework.SuperSocket.ClientEngine.Proxy/ProxyConnectorBase.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/ProxyConnectorBase.cs) | 125 | 内嵌接入 | 接入未见单项 | D8 P30 V61 |
| 297 | [FuFramework.SuperSocket.ClientEngine.Proxy/ReceiveState.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/ReceiveState.cs) | 13 | 内嵌接入 | 接入未见单项 | D3 P9 |
| 298 | [FuFramework.SuperSocket.ClientEngine.Proxy/Socks4Connector.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/Socks4Connector.cs) | 134 | 内嵌接入 | 接入未见单项 | D7 P13 V36 |
| 299 | [FuFramework.SuperSocket.ClientEngine.Proxy/Socks4aConnector.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/Socks4aConnector.cs) | 66 | 内嵌接入 | 接入未见单项 | D6 P10 V32 |
| 300 | [FuFramework.SuperSocket.ClientEngine.Proxy/Socks5Connector.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.Proxy/Socks5Connector.cs) | 343 | 内嵌接入 | 接入未见单项 | E10 D8 P36 V151 |
| 301 | [FuFramework.SuperSocket.ClientEngine.csproj](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine.csproj) | 6 | 工程引用 | 未见单项 | — |
| 302 | [FuFramework.SuperSocket.ClientEngine/ASCIIEncoding.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ASCIIEncoding.cs) | 292 | 内嵌接入 | 接入未见单项 | F10 D6 P204 V194 |
| 303 | [FuFramework.SuperSocket.ClientEngine/AsyncTcpSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/AsyncTcpSession.cs) | 220 | 内嵌接入 | 接入未见单项 | D6 P12 |
| 304 | [FuFramework.SuperSocket.ClientEngine/AuthenticatedStreamTcpSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/AuthenticatedStreamTcpSession.cs) | 168 | 内嵌接入 | 接入未见单项 | D9 P28 V107 |
| 305 | [FuFramework.SuperSocket.ClientEngine/ClientSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ClientSession.cs) | 204 | 内嵌接入 | 接入未见单项 | D11 P96 V96 |
| 306 | [FuFramework.SuperSocket.ClientEngine/ConcurrentBatchQueue.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ConcurrentBatchQueue.cs) | 164 | 内嵌接入 | 接入未见单项 | D7 P33 V59 |
| 307 | [FuFramework.SuperSocket.ClientEngine/ConnectAsyncExtension.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ConnectAsyncExtension.cs) | 65 | 内嵌接入 | 接入未见单项 | D7 P16 V24 |
| 308 | [FuFramework.SuperSocket.ClientEngine/ConnectedCallback.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ConnectedCallback.cs) | 6 | 内嵌接入 | 接入未见单项 | — |
| 309 | [FuFramework.SuperSocket.ClientEngine/DataEventArgs.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/DataEventArgs.cs) | 12 | 内嵌接入 | 接入未见单项 | D5 |
| 310 | [FuFramework.SuperSocket.ClientEngine/ErrorEventArgs.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ErrorEventArgs.cs) | 13 | 内嵌接入 | 接入未见单项 | D5 P9 |
| 311 | [FuFramework.SuperSocket.ClientEngine/Extensions.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/Extensions.cs) | 233 | 内嵌接入 | 接入未见单项 | D7 P11 V11 |
| 312 | [FuFramework.SuperSocket.ClientEngine/IBatchQueue.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/IBatchQueue.cs) | 16 | 内嵌接入 | 接入未见单项 | D5 P11 V11 |
| 313 | [FuFramework.SuperSocket.ClientEngine/IBufferSetter.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/IBufferSetter.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 P7 |
| 314 | [FuFramework.SuperSocket.ClientEngine/IClientSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/IClientSession.cs) | 40 | 内嵌接入 | 接入未见单项 | D9 P27 V35 |
| 315 | [FuFramework.SuperSocket.ClientEngine/IPosList.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/IPosList.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 |
| 316 | [FuFramework.SuperSocket.ClientEngine/IProxyConnector.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/IProxyConnector.cs) | 11 | 内嵌接入 | 接入未见单项 | D6 P10 |
| 317 | [FuFramework.SuperSocket.ClientEngine/NegotiateStreamTcpSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/NegotiateStreamTcpSession.cs) | 39 | 内嵌接入 | 接入未见单项 | T24 D9 P11 |
| 318 | [FuFramework.SuperSocket.ClientEngine/PosList.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/PosList.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 |
| 319 | [FuFramework.SuperSocket.ClientEngine/ProxyEventArgs.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/ProxyEventArgs.cs) | 38 | 内嵌接入 | 接入未见单项 | D6 P16 |
| 320 | [FuFramework.SuperSocket.ClientEngine/SearchMarkState.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/SearchMarkState.cs) | 15 | 内嵌接入 | 接入未见单项 | D5 P11 |
| 321 | [FuFramework.SuperSocket.ClientEngine/SecurityOption.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/SecurityOption.cs) | 51 | 内嵌接入 | 接入未见单项 | D7 P26 V47 |
| 322 | [FuFramework.SuperSocket.ClientEngine/SslStreamTcpSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/SslStreamTcpSession.cs) | 77 | 内嵌接入 | 接入未见单项 | D8 P10 V34 |
| 323 | [FuFramework.SuperSocket.ClientEngine/TcpClientSession.cs](../../../Server/Framework/FuFramework.SuperSocket.ClientEngine/FuFramework.SuperSocket.ClientEngine/TcpClientSession.cs) | 371 | 内嵌接入 | 接入未见单项 | D9 P61 V61 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Command　｜　25 个文件，1,198 文本行</summary>

直接项目引用　SuperSocket.Primitives、SuperSocket.Server.Abstractions。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 324 | [FuFramework.SuperSocket.Command.csproj](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command.csproj) | 12 | 工程引用 | 未见单项 | — |
| 325 | [FuFramework.SuperSocket.Command/ActualCommand.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ActualCommand.cs) | 28 | 内嵌接入 | 接入未见单项 | — |
| 326 | [FuFramework.SuperSocket.Command/ActualCommandAssembly.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ActualCommandAssembly.cs) | 29 | 内嵌接入 | 接入未见单项 | — |
| 327 | [FuFramework.SuperSocket.Command/AssemblyBaseCommandSource.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/AssemblyBaseCommandSource.cs) | 21 | 内嵌接入 | 接入未见单项 | R19 |
| 328 | [FuFramework.SuperSocket.Command/AsyncCommandFilterAttribute.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/AsyncCommandFilterAttribute.cs) | 21 | 内嵌接入 | 接入未见单项 | D6 V20 |
| 329 | [FuFramework.SuperSocket.Command/AsyncCommandWrap.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/AsyncCommandWrap.cs) | 29 | 内嵌接入 | 接入未见单项 | D9 P15 V25 |
| 330 | [FuFramework.SuperSocket.Command/CommandAssemblyConfig.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandAssemblyConfig.cs) | 29 | 内嵌接入 | 接入未见单项 | R25 |
| 331 | [FuFramework.SuperSocket.Command/CommandAttribute.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandAttribute.cs) | 26 | 内嵌接入 | 接入未见单项 | D5 P16 |
| 332 | [FuFramework.SuperSocket.Command/CommandExecutingContext.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandExecutingContext.cs) | 33 | 内嵌接入 | 接入未见单项 | D7 |
| 333 | [FuFramework.SuperSocket.Command/CommandFilterAttribute.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandFilterAttribute.cs) | 19 | 内嵌接入 | 接入未见单项 | D5 V12 |
| 334 | [FuFramework.SuperSocket.Command/CommandFilterBaseAttribute.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandFilterBaseAttribute.cs) | 15 | 内嵌接入 | 接入未见单项 | D5 |
| 335 | [FuFramework.SuperSocket.Command/CommandMetadata.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandMetadata.cs) | 19 | 内嵌接入 | 接入未见单项 | D3 P9 |
| 336 | [FuFramework.SuperSocket.Command/CommandMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandMiddleware.cs) | 481 | 内嵌接入 | 接入未见单项 | T472 L200 R102 F130 D24 P63 V63 |
| 337 | [FuFramework.SuperSocket.Command/CommandMiddlewareExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandMiddlewareExtensions.cs) | 133 | 内嵌接入 | 接入未见单项 | L24 R24 |
| 338 | [FuFramework.SuperSocket.Command/CommandOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandOptions.cs) | 78 | 内嵌接入 | 接入未见单项 | L62 F15 D15 P74 |
| 339 | [FuFramework.SuperSocket.Command/CommandOptionsExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandOptionsExtensions.cs) | 74 | 内嵌接入 | 接入未见单项 | — |
| 340 | [FuFramework.SuperSocket.Command/CommandWrap.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/CommandWrap.cs) | 27 | 内嵌接入 | 接入未见单项 | D7 P13 |
| 341 | [FuFramework.SuperSocket.Command/IAsyncCommand.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/IAsyncCommand.cs) | 13 | 内嵌接入 | 接入未见单项 | D7 P12 V12 |
| 342 | [FuFramework.SuperSocket.Command/ICommand.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ICommand.cs) | 14 | 内嵌接入 | 接入未见单项 | D5 P13 |
| 343 | [FuFramework.SuperSocket.Command/ICommandFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ICommandFilter.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 344 | [FuFramework.SuperSocket.Command/ICommandSource.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ICommandSource.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 345 | [FuFramework.SuperSocket.Command/ICommandWrap.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/ICommandWrap.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 346 | [FuFramework.SuperSocket.Command/IPackageMapper.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/IPackageMapper.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 P5 V5 |
| 347 | [FuFramework.SuperSocket.Command/JsonAsyncCommand.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/JsonAsyncCommand.cs) | 36 | 内嵌接入 | 接入未见单项 | D9 P24 V24 |
| 348 | [FuFramework.SuperSocket.Command/JsonCommand.cs](../../../Server/Framework/FuFramework.SuperSocket.Command/FuFramework.SuperSocket.Command/JsonCommand.cs) | 34 | 内嵌接入 | 接入未见单项 | D7 P22 V30 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Connection　｜　28 个文件，2,260 文本行</summary>

直接项目引用　SuperSocket.ProtoBase。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 349 | [FuFramework.SuperSocket.Connection.Sockets/SocketSender.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.Sockets/SocketSender.cs) | 164 | 内嵌接入 | 接入未见单项 | T51 F18 D18 P54 V156 |
| 350 | [FuFramework.SuperSocket.Connection.csproj](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection.csproj) | 9 | 工程引用 | 未见单项 | — |
| 351 | [FuFramework.SuperSocket.Connection/CloseEventArgs.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/CloseEventArgs.cs) | 13 | 内嵌接入 | 接入未见单项 | D5 P9 |
| 352 | [FuFramework.SuperSocket.Connection/CloseReason.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/CloseReason.cs) | 44 | 内嵌接入 | 接入未见单项 | E6 |
| 353 | [FuFramework.SuperSocket.Connection/ConnectionBase.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/ConnectionBase.cs) | 52 | 内嵌接入 | 接入未见单项 | D12 P30 V30 |
| 354 | [FuFramework.SuperSocket.Connection/ConnectionExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/ConnectionExtensions.cs) | 16 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 355 | [FuFramework.SuperSocket.Connection/ConnectionOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/ConnectionOptions.cs) | 36 | 内嵌接入 | 接入未见单项 | D7 |
| 356 | [FuFramework.SuperSocket.Connection/DefaultObjectPipe.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/DefaultObjectPipe.cs) | 205 | 内嵌接入 | 接入未见单项 | F35 D8 P22 V59 |
| 357 | [FuFramework.SuperSocket.Connection/DefaultObjectPipeWithSupplyControl.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/DefaultObjectPipeWithSupplyControl.cs) | 74 | 内嵌接入 | 接入未见单项 | F9 D7 P46 V21 |
| 358 | [FuFramework.SuperSocket.Connection/Extensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/Extensions.cs) | 22 | 内嵌接入 | 接入未见单项 | D7 P9 V9 |
| 359 | [FuFramework.SuperSocket.Connection/IConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IConnection.cs) | 41 | 内嵌接入 | 接入未见单项 | D12 P30 V30 |
| 360 | [FuFramework.SuperSocket.Connection/IConnectionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IConnectionFactory.cs) | 9 | 内嵌接入 | 接入未见单项 | T8 D6 P8 V8 |
| 361 | [FuFramework.SuperSocket.Connection/IConnectionWithRemoteCertificate.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IConnectionWithRemoteCertificate.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 |
| 362 | [FuFramework.SuperSocket.Connection/IConnectionWithSessionIdentifier.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IConnectionWithSessionIdentifier.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 363 | [FuFramework.SuperSocket.Connection/IObjectPipe.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IObjectPipe.cs) | 19 | 内嵌接入 | 接入未见单项 | D5 V18 |
| 364 | [FuFramework.SuperSocket.Connection/IPipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IPipeConnection.cs) | 13 | 内嵌接入 | 接入未见单项 | D6 |
| 365 | [FuFramework.SuperSocket.Connection/IStreamConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IStreamConnection.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 |
| 366 | [FuFramework.SuperSocket.Connection/ISupplyController.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/ISupplyController.cs) | 10 | 内嵌接入 | 接入未见单项 | D5 V7 |
| 367 | [FuFramework.SuperSocket.Connection/IVirtualConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/IVirtualConnection.cs) | 11 | 内嵌接入 | 接入未见单项 | D8 P10 V10 |
| 368 | [FuFramework.SuperSocket.Connection/PipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/PipeConnection.cs) | 236 | 内嵌接入 | 接入未见单项 | T65 F16 D16 P54 V54 |
| 369 | [FuFramework.SuperSocket.Connection/PipeConnectionBase.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/PipeConnectionBase.cs) | 530 | 内嵌接入 | [N01](#n01) | T46 F42 D19 P27 V109 H |
| 370 | [FuFramework.SuperSocket.Connection/ReadWriteDelegateStream.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/ReadWriteDelegateStream.cs) | 227 | 内嵌接入 | 接入未见单项 | T162 F13 D13 P102 V102 |
| 371 | [FuFramework.SuperSocket.Connection/RelayPipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/RelayPipeConnection.cs) | 54 | 内嵌接入 | 接入未见单项 | D9 P11 V11 |
| 372 | [FuFramework.SuperSocket.Connection/SocketExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/SocketExtensions.cs) | 16 | 内嵌接入 | 接入未见单项 | D5 P7 V7 |
| 373 | [FuFramework.SuperSocket.Connection/StreamPipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/StreamPipeConnection.cs) | 72 | 内嵌接入 | 接入未见单项 | F13 D11 P17 V41 |
| 374 | [FuFramework.SuperSocket.Connection/TcpPipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/TcpPipeConnection.cs) | 123 | 内嵌接入 | 接入未见单项 | F16 D16 P55 V55 |
| 375 | [FuFramework.SuperSocket.Connection/UdpPipeConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/UdpPipeConnection.cs) | 199 | 内嵌接入 | 接入未见单项 | T109 F17 D17 |
| 376 | [FuFramework.SuperSocket.Connection/VirtualConnection.cs](../../../Server/Framework/FuFramework.SuperSocket.Connection/FuFramework.SuperSocket.Connection/VirtualConnection.cs) | 43 | 内嵌接入 | 接入未见单项 | T28 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Primitives　｜　9 个文件，394 文本行</summary>

直接项目引用　SuperSocket.ProtoBase。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 377 | [FuFramework.SuperSocket.Primitives.csproj](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives.csproj) | 8 | 工程引用 | 未见单项 | — |
| 378 | [FuFramework.SuperSocket.Primitives/AsyncParallel.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/AsyncParallel.cs) | 63 | 内嵌接入 | 接入未见单项 | T21 |
| 379 | [FuFramework.SuperSocket.Primitives/CancellationTokenSourcePool.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/CancellationTokenSourcePool.cs) | 89 | 内嵌接入 | 接入未见单项 | F17 D17 P79 V79 |
| 380 | [FuFramework.SuperSocket.Primitives/CertificateOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/CertificateOptions.cs) | 69 | 内嵌接入 | 接入未见单项 | L64 |
| 381 | [FuFramework.SuperSocket.Primitives/DefaultStringEncoder.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/DefaultStringEncoder.cs) | 41 | 内嵌接入 | 接入未见单项 | F12 D12 |
| 382 | [FuFramework.SuperSocket.Primitives/DefaultStringPackageDecoder.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/DefaultStringPackageDecoder.cs) | 58 | 内嵌接入 | 接入未见单项 | — |
| 383 | [FuFramework.SuperSocket.Primitives/Extensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/Extensions.cs) | 25 | 内嵌接入 | 接入未见单项 | T14 |
| 384 | [FuFramework.SuperSocket.Primitives/ILoggerAccessor.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/ILoggerAccessor.cs) | 14 | 内嵌接入 | 接入未见单项 | — |
| 385 | [FuFramework.SuperSocket.Primitives/PackageHandlingException.cs](../../../Server/Framework/FuFramework.SuperSocket.Primitives/FuFramework.SuperSocket.Primitives/PackageHandlingException.cs) | 27 | 内嵌接入 | 接入未见单项 | — |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.ProtoBase　｜　35 个文件，1,788 文本行</summary>

直接项目引用　无。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 386 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/IProxyProtocolPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/IProxyProtocolPipelineFilter.cs) | 12 | 内嵌接入 | 接入未见单项 | — |
| 387 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyCommand.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyCommand.cs) | 20 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 388 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyInfo.cs) | 78 | 内嵌接入 | 接入未见单项 | D51 |
| 389 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPackagePartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPackagePartReader.cs) | 43 | 内嵌接入 | 接入未见单项 | D26 |
| 390 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPipelineFilter.cs) | 79 | 内嵌接入 | 接入未见单项 | F14 |
| 391 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPipelineFilterFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolPipelineFilterFactory.cs) | 32 | 内嵌接入 | 接入未见单项 | F12 |
| 392 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolSwitchPartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolSwitchPartReader.cs) | 94 | 内嵌接入 | 接入未见单项 | D12 |
| 393 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolV1PartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolV1PartReader.cs) | 128 | 内嵌接入 | 接入未见单项 | D28 P30 |
| 394 | [FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolV2PartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.ProxyProtocol/ProxyProtocolV2PartReader.cs) | 129 | 内嵌接入 | 接入未见单项 | — |
| 395 | [FuFramework.SuperSocket.ProtoBase.csproj](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase.csproj) | 4 | 工程引用 | 未见单项 | — |
| 396 | [FuFramework.SuperSocket.ProtoBase/BeginEndMarkPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/BeginEndMarkPipelineFilter.cs) | 71 | 内嵌接入 | 接入未见单项 | F15 |
| 397 | [FuFramework.SuperSocket.ProtoBase/CommandLinePipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/CommandLinePipelineFilter.cs) | 17 | 内嵌接入 | 接入未见单项 | — |
| 398 | [FuFramework.SuperSocket.ProtoBase/DefaultPipelineFilterFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/DefaultPipelineFilterFactory.cs) | 30 | 内嵌接入 | 接入未见单项 | — |
| 399 | [FuFramework.SuperSocket.ProtoBase/DelegatePipelineFilterFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/DelegatePipelineFilterFactory.cs) | 33 | 内嵌接入 | 接入未见单项 | F11 D11 |
| 400 | [FuFramework.SuperSocket.ProtoBase/Extensions.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/Extensions.cs) | 192 | 内嵌接入 | 接入未见单项 | — |
| 401 | [FuFramework.SuperSocket.ProtoBase/FixedHeaderPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/FixedHeaderPipelineFilter.cs) | 101 | 内嵌接入 | 接入未见单项 | F14 |
| 402 | [FuFramework.SuperSocket.ProtoBase/FixedSizePipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/FixedSizePipelineFilter.cs) | 43 | 内嵌接入 | 接入未见单项 | F11 D11 |
| 403 | [FuFramework.SuperSocket.ProtoBase/IKeyedPackageInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IKeyedPackageInfo.cs) | 13 | 内嵌接入 | 接入未见单项 | — |
| 404 | [FuFramework.SuperSocket.ProtoBase/IPackageDecoder.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IPackageDecoder.cs) | 18 | 内嵌接入 | 接入未见单项 | — |
| 405 | [FuFramework.SuperSocket.ProtoBase/IPackageEncoder.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IPackageEncoder.cs) | 18 | 内嵌接入 | 接入未见单项 | — |
| 406 | [FuFramework.SuperSocket.ProtoBase/IPackagePartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IPackagePartReader.cs) | 21 | 内嵌接入 | 接入未见单项 | — |
| 407 | [FuFramework.SuperSocket.ProtoBase/IPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IPipelineFilter.cs) | 42 | 内嵌接入 | 接入未见单项 | — |
| 408 | [FuFramework.SuperSocket.ProtoBase/IPipelineFilterFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IPipelineFilterFactory.cs) | 27 | 内嵌接入 | 接入未见单项 | — |
| 409 | [FuFramework.SuperSocket.ProtoBase/IStringPackage.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/IStringPackage.cs) | 12 | 内嵌接入 | 接入未见单项 | — |
| 410 | [FuFramework.SuperSocket.ProtoBase/LinePipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/LinePipelineFilter.cs) | 47 | 内嵌接入 | 接入未见单项 | — |
| 411 | [FuFramework.SuperSocket.ProtoBase/PackagePartsPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/PackagePartsPipelineFilter.cs) | 96 | 内嵌接入 | 接入未见单项 | F11 D11 |
| 412 | [FuFramework.SuperSocket.ProtoBase/PipelineFilterBase.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/PipelineFilterBase.cs) | 53 | 内嵌接入 | 接入未见单项 | — |
| 413 | [FuFramework.SuperSocket.ProtoBase/PipelineFilterFactoryBase.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/PipelineFilterFactoryBase.cs) | 53 | 内嵌接入 | 接入未见单项 | — |
| 414 | [FuFramework.SuperSocket.ProtoBase/ProtocolException.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/ProtocolException.cs) | 28 | 内嵌接入 | 接入未见单项 | — |
| 415 | [FuFramework.SuperSocket.ProtoBase/SequenceSegment.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/SequenceSegment.cs) | 106 | 内嵌接入 | 接入未见单项 | F14 |
| 416 | [FuFramework.SuperSocket.ProtoBase/StringPackageInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/StringPackageInfo.cs) | 22 | 内嵌接入 | 接入未见单项 | — |
| 417 | [FuFramework.SuperSocket.ProtoBase/TerminatorPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/TerminatorPipelineFilter.cs) | 48 | 内嵌接入 | 接入未见单项 | F15 |
| 418 | [FuFramework.SuperSocket.ProtoBase/TerminatorTextPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/TerminatorTextPipelineFilter.cs) | 33 | 内嵌接入 | 接入未见单项 | — |
| 419 | [FuFramework.SuperSocket.ProtoBase/TextPackageInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/TextPackageInfo.cs) | 21 | 内嵌接入 | 接入未见单项 | — |
| 420 | [FuFramework.SuperSocket.ProtoBase/TransparentPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.ProtoBase/FuFramework.SuperSocket.ProtoBase/TransparentPipelineFilter.cs) | 24 | 内嵌接入 | 接入未见单项 | — |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Server.Abstractions　｜　39 个文件，901 文本行</summary>

直接项目引用　SuperSocket.Connection、SuperSocket.Primitives、SuperSocket.ProtoBase。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 421 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionFactoryBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionFactoryBuilder.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 P7 V7 |
| 422 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionListener.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionListener.cs) | 20 | 内嵌接入 | 接入未见单项 | T19 D7 V17 |
| 423 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionListenerFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionListenerFactory.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 424 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionRegister.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionRegister.cs) | 8 | 内嵌接入 | 接入未见单项 | T7 D5 P7 V7 |
| 425 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionStreamInitializer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionStreamInitializer.cs) | 13 | 内嵌接入 | 接入未见单项 | T12 D8 P10 V12 |
| 426 | [FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionStreamInitializersFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/IConnectionStreamInitializersFactory.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 P7 V7 |
| 427 | [FuFramework.SuperSocket.Server.Abstractions.Connections/NewConnectionAcceptHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/NewConnectionAcceptHandler.cs) | 6 | 内嵌接入 | 接入未见单项 | — |
| 428 | [FuFramework.SuperSocket.Server.Abstractions.Connections/SocketOptionsSetter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/SocketOptionsSetter.cs) | 14 | 内嵌接入 | 接入未见单项 | D6 P10 |
| 429 | [FuFramework.SuperSocket.Server.Abstractions.Connections/TcpConnectionFactoryBase.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Connections/TcpConnectionFactoryBase.cs) | 100 | 内嵌接入 | 接入未见单项 | T32 D11 P23 V32 |
| 430 | [FuFramework.SuperSocket.Server.Abstractions.Host/HostBuilderExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Host/HostBuilderExtensions.cs) | 40 | 内嵌接入 | 接入未见单项 | D10 P12 V12 |
| 431 | [FuFramework.SuperSocket.Server.Abstractions.Host/IMinimalApiHostBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Host/IMinimalApiHostBuilder.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 432 | [FuFramework.SuperSocket.Server.Abstractions.Host/ISuperSocketHostBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Host/ISuperSocketHostBuilder.cs) | 42 | 内嵌接入 | 接入未见单项 | D11 P13 V13 |
| 433 | [FuFramework.SuperSocket.Server.Abstractions.Middleware/IMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Middleware/IMiddleware.cs) | 17 | 内嵌接入 | 接入未见单项 | D6 P10 V14 |
| 434 | [FuFramework.SuperSocket.Server.Abstractions.Middleware/MiddlewareBase.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Middleware/MiddlewareBase.cs) | 27 | 内嵌接入 | 接入未见单项 | D6 P10 V18 |
| 435 | [FuFramework.SuperSocket.Server.Abstractions.Session/AsyncToSyncSessionContainerWrapper.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/AsyncToSyncSessionContainerWrapper.cs) | 34 | 内嵌接入 | 接入未见单项 | F8 D6 P10 V15 |
| 436 | [FuFramework.SuperSocket.Server.Abstractions.Session/IAppSession.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/IAppSession.cs) | 41 | 内嵌接入 | 接入未见单项 | D10 P34 V34 |
| 437 | [FuFramework.SuperSocket.Server.Abstractions.Session/IAsyncSessionContainer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/IAsyncSessionContainer.cs) | 16 | 内嵌接入 | 接入未见单项 | D7 P9 V9 |
| 438 | [FuFramework.SuperSocket.Server.Abstractions.Session/IGameAppSession.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/IGameAppSession.cs) | 34 | 内嵌接入 | 接入未见单项 | D7 |
| 439 | [FuFramework.SuperSocket.Server.Abstractions.Session/IHandshakeRequiredSession.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/IHandshakeRequiredSession.cs) | 6 | 内嵌接入 | 接入未见单项 | D3 |
| 440 | [FuFramework.SuperSocket.Server.Abstractions.Session/ISessionContainer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/ISessionContainer.cs) | 15 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 441 | [FuFramework.SuperSocket.Server.Abstractions.Session/ISessionEventHost.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/ISessionEventHost.cs) | 11 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 442 | [FuFramework.SuperSocket.Server.Abstractions.Session/ISessionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/ISessionFactory.cs) | 10 | 内嵌接入 | 接入未见单项 | D5 V9 |
| 443 | [FuFramework.SuperSocket.Server.Abstractions.Session/InProcSessionContainerMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/InProcSessionContainerMiddleware.cs) | 70 | 内嵌接入 | 接入未见单项 | F11 D9 P13 V19 |
| 444 | [FuFramework.SuperSocket.Server.Abstractions.Session/InProcSessionContainerMiddlewareExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/InProcSessionContainerMiddlewareExtensions.cs) | 19 | 内嵌接入 | 接入未见单项 | D8 P10 V10 |
| 445 | [FuFramework.SuperSocket.Server.Abstractions.Session/SessionContainerExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/SessionContainerExtensions.cs) | 51 | 内嵌接入 | 接入未见单项 | L23 D8 P10 V10 |
| 446 | [FuFramework.SuperSocket.Server.Abstractions.Session/SessionState.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.Session/SessionState.cs) | 9 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 447 | [FuFramework.SuperSocket.Server.Abstractions.csproj](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions.csproj) | 9 | 工程引用 | 未见单项 | — |
| 448 | [FuFramework.SuperSocket.Server.Abstractions/AsyncEventHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/AsyncEventHandler.cs) | 8 | 内嵌接入 | 接入未见单项 | — |
| 449 | [FuFramework.SuperSocket.Server.Abstractions/DelegatePackageHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/DelegatePackageHandler.cs) | 26 | 内嵌接入 | 接入未见单项 | F10 D8 P12 V22 |
| 450 | [FuFramework.SuperSocket.Server.Abstractions/IPackageHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/IPackageHandler.cs) | 10 | 内嵌接入 | 接入未见单项 | D7 P9 V9 |
| 451 | [FuFramework.SuperSocket.Server.Abstractions/IPackageHandlingScheduler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/IPackageHandlingScheduler.cs) | 14 | 内嵌接入 | 接入未见单项 | D9 P11 V13 |
| 452 | [FuFramework.SuperSocket.Server.Abstractions/IServer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/IServer.cs) | 22 | 内嵌接入 | 接入未见单项 | T14 D7 |
| 453 | [FuFramework.SuperSocket.Server.Abstractions/IServerInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/IServerInfo.cs) | 18 | 内嵌接入 | 接入未见单项 | D5 |
| 454 | [FuFramework.SuperSocket.Server.Abstractions/ISuperSocketHostedService.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ISuperSocketHostedService.cs) | 11 | 内嵌接入 | 接入未见单项 | D9 |
| 455 | [FuFramework.SuperSocket.Server.Abstractions/ListenOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ListenOptions.cs) | 39 | 内嵌接入 | [O05](#o05) | D6 V27 |
| 456 | [FuFramework.SuperSocket.Server.Abstractions/ServerAuthenticationOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ServerAuthenticationOptions.cs) | 36 | 内嵌接入 | 接入未见单项 | — |
| 457 | [FuFramework.SuperSocket.Server.Abstractions/ServerOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ServerOptions.cs) | 25 | 内嵌接入 | 接入未见单项 | D7 |
| 458 | [FuFramework.SuperSocket.Server.Abstractions/ServerState.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/ServerState.cs) | 11 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 459 | [FuFramework.SuperSocket.Server.Abstractions/SyncToAsyncSessionContainerWrapper.cs](../../../Server/Framework/FuFramework.SuperSocket.Server.Abstractions/FuFramework.SuperSocket.Server.Abstractions/SyncToAsyncSessionContainerWrapper.cs) | 38 | 内嵌接入 | 接入未见单项 | F10 D8 P14 V19 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Server　｜　32 个文件，3,053 文本行</summary>

直接项目引用　SuperSocket.Server.Abstractions。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 460 | [FuFramework.SuperSocket.Server.Connection/ConnectionFactoryBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/ConnectionFactoryBuilder.cs) | 45 | 内嵌接入 | 接入未见单项 | — |
| 461 | [FuFramework.SuperSocket.Server.Connection/DefaultConnectionStreamInitializersFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/DefaultConnectionStreamInitializersFactory.cs) | 65 | 内嵌接入 | 接入未见单项 | L53 F14 D14 |
| 462 | [FuFramework.SuperSocket.Server.Connection/GZipStreamInitializer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/GZipStreamInitializer.cs) | 42 | 内嵌接入 | 接入未见单项 | T29 |
| 463 | [FuFramework.SuperSocket.Server.Connection/NetworkStreamInitializer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/NetworkStreamInitializer.cs) | 34 | 内嵌接入 | 接入未见单项 | T30 |
| 464 | [FuFramework.SuperSocket.Server.Connection/SslStreamInitializer.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/SslStreamInitializer.cs) | 45 | 内嵌接入 | 接入未见单项 | T39 F16 D16 |
| 465 | [FuFramework.SuperSocket.Server.Connection/TcpConnectionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/TcpConnectionFactory.cs) | 63 | 内嵌接入 | 接入未见单项 | T47 L52 F21 D21 |
| 466 | [FuFramework.SuperSocket.Server.Connection/TcpConnectionListener.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/TcpConnectionListener.cs) | 170 | 内嵌接入 | 接入未见单项 | T91 F19 D19 P91 V91 |
| 467 | [FuFramework.SuperSocket.Server.Connection/TcpConnectionListenerFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Connection/TcpConnectionListenerFactory.cs) | 51 | 内嵌接入 | 接入未见单项 | — |
| 468 | [FuFramework.SuperSocket.Server.Host/HostBuilderAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/HostBuilderAdapter.cs) | 158 | 内嵌接入 | 接入未见单项 | D60 P60 V60 |
| 469 | [FuFramework.SuperSocket.Server.Host/HostBuilderExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/HostBuilderExtensions.cs) | 147 | 内嵌接入 | 接入未见单项 | L89 D20 P22 V22 |
| 470 | [FuFramework.SuperSocket.Server.Host/IServerHostBuilderAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/IServerHostBuilderAdapter.cs) | 24 | 内嵌接入 | 接入未见单项 | — |
| 471 | [FuFramework.SuperSocket.Server.Host/MultipleServerHostBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/MultipleServerHostBuilder.cs) | 182 | 内嵌接入 | 接入未见单项 | F15 D15 P100 V100 |
| 472 | [FuFramework.SuperSocket.Server.Host/ServerHostBuilderAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/ServerHostBuilderAdapter.cs) | 266 | 内嵌接入 | 接入未见单项 | F16 D16 P185 |
| 473 | [FuFramework.SuperSocket.Server.Host/SuperSocketHostBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/SuperSocketHostBuilder.cs) | 282 | 内嵌接入 | 接入未见单项 | L120 F21 D19 P27 V68 |
| 474 | [FuFramework.SuperSocket.Server.Host/SuperSocketWebApplicationBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.Host/SuperSocketWebApplicationBuilder.cs) | 84 | 内嵌接入 | 接入未见单项 | R52 F17 D17 |
| 475 | [FuFramework.SuperSocket.Server.csproj](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server.csproj) | 15 | 工程引用 | 未见单项 | — |
| 476 | [FuFramework.SuperSocket.Server/AppSession.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/AppSession.cs) | 309 | 内嵌接入 | 接入未见单项 | F20 D20 P195 V195 |
| 477 | [FuFramework.SuperSocket.Server/ClearIdleSessionMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/ClearIdleSessionMiddleware.cs) | 92 | 内嵌接入 | 接入未见单项 | F18 D18 P53 |
| 478 | [FuFramework.SuperSocket.Server/ConcurrentPackageHandlingScheduler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/ConcurrentPackageHandlingScheduler.cs) | 26 | 内嵌接入 | 接入未见单项 | — |
| 479 | [FuFramework.SuperSocket.Server/ConfigureContainerAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/ConfigureContainerAdapter.cs) | 33 | 内嵌接入 | 接入未见单项 | F12 D12 |
| 480 | [FuFramework.SuperSocket.Server/DefaultSessionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/DefaultSessionFactory.cs) | 24 | 内嵌接入 | 接入未见单项 | — |
| 481 | [FuFramework.SuperSocket.Server/DefaultStringEncoderForDI.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/DefaultStringEncoderForDI.cs) | 21 | 内嵌接入 | 接入未见单项 | — |
| 482 | [FuFramework.SuperSocket.Server/GenericSessionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/GenericSessionFactory.cs) | 40 | 内嵌接入 | 接入未见单项 | — |
| 483 | [FuFramework.SuperSocket.Server/IConfigureContainerAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/IConfigureContainerAdapter.cs) | 16 | 内嵌接入 | 接入未见单项 | — |
| 484 | [FuFramework.SuperSocket.Server/IPackageHandlingContextAccessor.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/IPackageHandlingContextAccessor.cs) | 15 | 内嵌接入 | 接入未见单项 | — |
| 485 | [FuFramework.SuperSocket.Server/PackageHandlingContext.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/PackageHandlingContext.cs) | 30 | 内嵌接入 | 接入未见单项 | — |
| 486 | [FuFramework.SuperSocket.Server/PackageHandlingContextAccessor.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/PackageHandlingContextAccessor.cs) | 50 | 内嵌接入 | 接入未见单项 | D23 |
| 487 | [FuFramework.SuperSocket.Server/PackageHandlingSchedulerBase.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/PackageHandlingSchedulerBase.cs) | 73 | 内嵌接入 | 接入未见单项 | — |
| 488 | [FuFramework.SuperSocket.Server/SerialPackageHandlingScheduler.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SerialPackageHandlingScheduler.cs) | 24 | 内嵌接入 | 接入未见单项 | — |
| 489 | [FuFramework.SuperSocket.Server/SessionHandlers.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SessionHandlers.cs) | 22 | 内嵌接入 | 接入未见单项 | — |
| 490 | [FuFramework.SuperSocket.Server/SuperSocketExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SuperSocketExtensions.cs) | 78 | 内嵌接入 | 接入未见单项 | D17 |
| 491 | [FuFramework.SuperSocket.Server/SuperSocketService.cs](../../../Server/Framework/FuFramework.SuperSocket.Server/FuFramework.SuperSocket.Server/SuperSocketService.cs) | 527 | 内嵌接入 | [A06](#a06)、[N08](#n08) | T146 L111 F27 D27 P132 V122 H |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.Udp　｜　9 个文件，340 文本行</summary>

直接项目引用　SuperSocket.Connection、SuperSocket.Primitives、SuperSocket.Server.Abstractions。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 492 | [FuFramework.SuperSocket.Udp.csproj](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp.csproj) | 8 | 工程引用 | 未见单项 | — |
| 493 | [FuFramework.SuperSocket.Udp/IPAddressUdpSessionIdentifierProvider.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/IPAddressUdpSessionIdentifierProvider.cs) | 12 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 494 | [FuFramework.SuperSocket.Udp/IUdpSessionIdentifierProvider.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/IUdpSessionIdentifierProvider.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 495 | [FuFramework.SuperSocket.Udp/UdpConnectionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpConnectionFactory.cs) | 14 | 内嵌接入 | 接入未见单项 | T9 D7 P9 V9 |
| 496 | [FuFramework.SuperSocket.Udp/UdpConnectionFactoryBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpConnectionFactoryBuilder.cs) | 13 | 内嵌接入 | 接入未见单项 | D7 P9 V9 |
| 497 | [FuFramework.SuperSocket.Udp/UdpConnectionInfo.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpConnectionInfo.cs) | 16 | 内嵌接入 | 接入未见单项 | D7 |
| 498 | [FuFramework.SuperSocket.Udp/UdpConnectionListener.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpConnectionListener.cs) | 196 | 内嵌接入 | 接入未见单项 | T92 F18 D16 P44 V54 |
| 499 | [FuFramework.SuperSocket.Udp/UdpConnectionListenerFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpConnectionListenerFactory.cs) | 31 | 内嵌接入 | 接入未见单项 | F11 D9 P17 V24 |
| 500 | [FuFramework.SuperSocket.Udp/UdpServerHostBuilderExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.Udp/FuFramework.SuperSocket.Udp/UdpServerHostBuilderExtensions.cs) | 41 | 内嵌接入 | 接入未见单项 | L23 D13 P15 V15 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.WebSocket.Server　｜　17 个文件，1,165 文本行</summary>

直接项目引用　SuperSocket.Command、SuperSocket.Primitives、SuperSocket.Server、SuperSocket.WebSocket。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 501 | [FuFramework.SuperSocket.WebSocket.Server.Extensions.Compression/WebSocketPerMessageCompressionExtensionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server.Extensions.Compression/WebSocketPerMessageCompressionExtensionFactory.cs) | 40 | 内嵌接入 | 接入未见单项 | D14 P24 V24 |
| 502 | [FuFramework.SuperSocket.WebSocket.Server.Extensions/IWebSocketExtensionFactory.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server.Extensions/IWebSocketExtensionFactory.cs) | 20 | 内嵌接入 | 接入未见单项 | D6 |
| 503 | [FuFramework.SuperSocket.WebSocket.Server.csproj](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server.csproj) | 10 | 工程引用 | 未见单项 | — |
| 504 | [FuFramework.SuperSocket.WebSocket.Server/CommandSubProtocolHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/CommandSubProtocolHandler.cs) | 27 | 内嵌接入 | 接入未见单项 | R19 F13 D11 P15 V23 |
| 505 | [FuFramework.SuperSocket.WebSocket.Server/DelegateSubProtocolHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/DelegateSubProtocolHandler.cs) | 28 | 内嵌接入 | 接入未见单项 | F10 D8 P12 V24 |
| 506 | [FuFramework.SuperSocket.WebSocket.Server/HandshakeOptions.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/HandshakeOptions.cs) | 30 | 内嵌接入 | 接入未见单项 | D6 |
| 507 | [FuFramework.SuperSocket.WebSocket.Server/ISubProtocolHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/ISubProtocolHandler.cs) | 8 | 内嵌接入 | 接入未见单项 | D5 |
| 508 | [FuFramework.SuperSocket.WebSocket.Server/IWebSocketCommandMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/IWebSocketCommandMiddleware.cs) | 7 | 内嵌接入 | 接入未见单项 | D5 |
| 509 | [FuFramework.SuperSocket.WebSocket.Server/IWebSocketServerMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/IWebSocketServerMiddleware.cs) | 12 | 内嵌接入 | 接入未见单项 | D5 P11 V11 |
| 510 | [FuFramework.SuperSocket.WebSocket.Server/SubProtocolHandlerBase.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/SubProtocolHandlerBase.cs) | 18 | 内嵌接入 | 接入未见单项 | D8 P12 V17 |
| 511 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketCommandMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketCommandMiddleware.cs) | 36 | 内嵌接入 | 接入未见单项 | — |
| 512 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketHostBuilder.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketHostBuilder.cs) | 61 | 内嵌接入 | 接入未见单项 | D11 P18 V35 |
| 513 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketHostBuilderAdapter.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketHostBuilderAdapter.cs) | 37 | 内嵌接入 | 接入未见单项 | D13 P15 |
| 514 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketPackageHandler.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketPackageHandler.cs) | 370 | 内嵌接入 | 接入未见单项 | L63 F32 D28 P73 V73 |
| 515 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketServerExtensions.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketServerExtensions.cs) | 107 | 内嵌接入 | 接入未见单项 | R46 D17 P19 V19 |
| 516 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketServerMiddleware.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketServerMiddleware.cs) | 152 | 内嵌接入 | 接入未见单项 | T95 F17 D17 P85 |
| 517 | [FuFramework.SuperSocket.WebSocket.Server/WebSocketSession.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket.Server/FuFramework.SuperSocket.WebSocket.Server/WebSocketSession.cs) | 202 | 内嵌接入 | 接入未见单项 | D39 |

</details>

<details>
<summary>Server/Framework/FuFramework.SuperSocket.WebSocket　｜　23 个文件，1,656 文本行</summary>

直接项目引用　SuperSocket.ProtoBase。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 518 | [FuFramework.SuperSocket.WebSocket.Extensions.Compression/ReadOnlySequenceStream.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.Extensions.Compression/ReadOnlySequenceStream.cs) | 76 | 内嵌接入 | 接入未见单项 | F9 D7 P37 V48 |
| 519 | [FuFramework.SuperSocket.WebSocket.Extensions.Compression/WebSocketPerMessageCompressionExtension.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.Extensions.Compression/WebSocketPerMessageCompressionExtension.cs) | 141 | 内嵌接入 | 接入未见单项 | D15 P27 |
| 520 | [FuFramework.SuperSocket.WebSocket.Extensions.Compression/WritableSequenceStream.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.Extensions.Compression/WritableSequenceStream.cs) | 88 | 内嵌接入 | 接入未见单项 | F10 D8 P54 V54 |
| 521 | [FuFramework.SuperSocket.WebSocket.Extensions/IWebSocketExtension.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.Extensions/IWebSocketExtension.cs) | 14 | 内嵌接入 | 接入未见单项 | D9 P11 |
| 522 | [FuFramework.SuperSocket.WebSocket.FramePartReader/ExtendedLengthReader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.FramePartReader/ExtendedLengthReader.cs) | 38 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 523 | [FuFramework.SuperSocket.WebSocket.FramePartReader/FixPartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.FramePartReader/FixPartReader.cs) | 46 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 524 | [FuFramework.SuperSocket.WebSocket.FramePartReader/MaskKeyReader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.FramePartReader/MaskKeyReader.cs) | 28 | 内嵌接入 | 接入未见单项 | D6 P8 V8 |
| 525 | [FuFramework.SuperSocket.WebSocket.FramePartReader/PackagePartReader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.FramePartReader/PackagePartReader.cs) | 44 | 内嵌接入 | 接入未见单项 | D6 P26 V26 |
| 526 | [FuFramework.SuperSocket.WebSocket.FramePartReader/PayloadDataReader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.FramePartReader/PayloadDataReader.cs) | 103 | 内嵌接入 | 接入未见单项 | D9 P11 V11 |
| 527 | [FuFramework.SuperSocket.WebSocket.csproj](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket.csproj) | 7 | 工程引用 | 未见单项 | — |
| 528 | [FuFramework.SuperSocket.WebSocket/CloseReason.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/CloseReason.cs) | 15 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 529 | [FuFramework.SuperSocket.WebSocket/CloseStatus.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/CloseStatus.cs) | 10 | 内嵌接入 | 接入未见单项 | D3 |
| 530 | [FuFramework.SuperSocket.WebSocket/ExtensionMethods.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/ExtensionMethods.cs) | 108 | 内嵌接入 | 接入未见单项 | D8 P56 V56 |
| 531 | [FuFramework.SuperSocket.WebSocket/HttpHeader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/HttpHeader.cs) | 44 | 内嵌接入 | 接入未见单项 | D5 P23 V23 |
| 532 | [FuFramework.SuperSocket.WebSocket/IWebSocketFrameHeader.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/IWebSocketFrameHeader.cs) | 12 | 内嵌接入 | 接入未见单项 | D3 |
| 533 | [FuFramework.SuperSocket.WebSocket/OpCode.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/OpCode.cs) | 12 | 内嵌接入 | 接入未见单项 | E3 D3 |
| 534 | [FuFramework.SuperSocket.WebSocket/WebSocketConstant.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketConstant.cs) | 60 | 内嵌接入 | 接入未见单项 | D3 |
| 535 | [FuFramework.SuperSocket.WebSocket/WebSocketDataPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketDataPipelineFilter.cs) | 93 | 内嵌接入 | 接入未见单项 | F9 D7 P20 V26 |
| 536 | [FuFramework.SuperSocket.WebSocket/WebSocketEncoder.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketEncoder.cs) | 319 | 内嵌接入 | 接入未见单项 | L47 F21 D11 P43 V53 |
| 537 | [FuFramework.SuperSocket.WebSocket/WebSocketMaskedEncoder.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketMaskedEncoder.cs) | 119 | 内嵌接入 | 接入未见单项 | D6 P21 V26 |
| 538 | [FuFramework.SuperSocket.WebSocket/WebSocketPackage.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketPackage.cs) | 131 | 内嵌接入 | 接入未见单项 | D7 P110 |
| 539 | [FuFramework.SuperSocket.WebSocket/WebSocketPipelineFilter.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketPipelineFilter.cs) | 139 | 内嵌接入 | 接入未见单项 | F18 D10 P32 V37 |
| 540 | [FuFramework.SuperSocket.WebSocket/WebSocketPipelineFilterContext.cs](../../../Server/Framework/FuFramework.SuperSocket.WebSocket/FuFramework.SuperSocket.WebSocket/WebSocketPipelineFilterContext.cs) | 9 | 内嵌接入 | 接入未见单项 | D6 |

</details>

<details>
<summary>Server/Framework/FuFramework.Utility　｜　53 个文件，81,049 文本行</summary>

直接项目引用　Foundation.Hash、Foundation.Logger。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 541 | [FuFramework.Utility.Extensions/AlreadyArgumentException.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/AlreadyArgumentException.cs) | 18 | 源码 | 未见单项 | — |
| 542 | [FuFramework.Utility.Extensions/BidirectionalDictionary.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/BidirectionalDictionary.cs) | 71 | 源码 | [N13](#n13)、[U03](#u03) | F12 D12 P19 |
| 543 | [FuFramework.Utility.Extensions/ByteExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ByteExtension.cs) | 718 | 源码 | [N03](#n03)、[U13](#u13) | H |
| 544 | [FuFramework.Utility.Extensions/CollectionExtensions.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/CollectionExtensions.cs) | 150 | 源码 | 未见单项 | V111 |
| 545 | [FuFramework.Utility.Extensions/ConcurrentLimitedQueue.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ConcurrentLimitedQueue.cs) | 59 | 源码 | [U04](#u04) | L34 |
| 546 | [FuFramework.Utility.Extensions/ConstSize.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ConstSize.cs) | 62 | 源码 | 未见单项 | — |
| 547 | [FuFramework.Utility.Extensions/DateTimeExtensions.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/DateTimeExtensions.cs) | 30 | 源码 | 未见单项 | — |
| 548 | [FuFramework.Utility.Extensions/DisposableConcurrentDictionary.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/DisposableConcurrentDictionary.cs) | 83 | 源码 | [U14](#u14) | L78 F14 D14 |
| 549 | [FuFramework.Utility.Extensions/DisposableDictionary.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/DisposableDictionary.cs) | 82 | 源码 | [U14](#u14) | L77 F14 D14 |
| 550 | [FuFramework.Utility.Extensions/ExpressionExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ExpressionExtension.cs) | 117 | 源码 | [U09](#u09) | — |
| 551 | [FuFramework.Utility.Extensions/ExpressionVisitorCustom.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ExpressionVisitorCustom.cs) | 33 | 源码 | [U09](#u09) | — |
| 552 | [FuFramework.Utility.Extensions/IDictionaryExtensions.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IDictionaryExtensions.cs) | 1266 | 源码 | [U08](#u08) | T266 L638 D592 P592 V60 H |
| 553 | [FuFramework.Utility.Extensions/IEnumerableExtensions.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/IEnumerableExtensions.cs) | 1147 | 源码 | [U07](#u07)、[U08](#u08) | T452 L27 D62 P62 V62 H |
| 554 | [FuFramework.Utility.Extensions/LookupX.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/LookupX.cs) | 84 | 源码 | 未见单项 | F14 D14 |
| 555 | [FuFramework.Utility.Extensions/NullObject.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullObject.cs) | 75 | 源码 | [U15](#u15) | D11 |
| 556 | [FuFramework.Utility.Extensions/NullableConcurrentDictionary.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullableConcurrentDictionary.cs) | 295 | 源码 | 未见单项 | L48 |
| 557 | [FuFramework.Utility.Extensions/NullableDictionary.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/NullableDictionary.cs) | 307 | 源码 | 未见单项 | L45 D15 |
| 558 | [FuFramework.Utility.Extensions/ObjectExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ObjectExtension.cs) | 171 | 源码 | 未见单项 | — |
| 559 | [FuFramework.Utility.Extensions/ReadOnlyMemoryExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ReadOnlyMemoryExtension.cs) | 23 | 源码 | 未见单项 | — |
| 560 | [FuFramework.Utility.Extensions/ReadOnlySpanExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/ReadOnlySpanExtension.cs) | 153 | 源码 | [U13](#u13) | — |
| 561 | [FuFramework.Utility.Extensions/SequenceReaderExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/SequenceReaderExtension.cs) | 135 | 源码 | [N01](#n01) | — |
| 562 | [FuFramework.Utility.Extensions/SpanExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/SpanExtension.cs) | 360 | 源码 | [U13](#u13) | — |
| 563 | [FuFramework.Utility.Extensions/StringBuilderCache.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/StringBuilderCache.cs) | 59 | 源码 | 未见单项 | D11 |
| 564 | [FuFramework.Utility.Extensions/StringExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/StringExtension.cs) | 391 | 源码 | [O11](#o11) | L133 |
| 565 | [FuFramework.Utility.Extensions/TimerExtension.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/TimerExtension.cs) | 18 | 源码 | 未见单项 | — |
| 566 | [FuFramework.Utility.Extensions/TypeExtensions.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Extensions/TypeExtensions.cs) | 28 | 源码 | 未见单项 | R24 |
| 567 | [FuFramework.Utility.Math/FP.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FP.cs) | 63154 | 源码 | [U16](#u16)、[U17](#u17)、3 张表各 205887 项 | D62331 P62033 V62033 H |
| 568 | [FuFramework.Utility.Math/FPMath.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMath.cs) | 557 | 源码 | [U16](#u16)、[U18](#u18) | V401 H |
| 569 | [FuFramework.Utility.Math/FPMatrix.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMatrix.cs) | 716 | 源码 | 未见单项 | D53 H |
| 570 | [FuFramework.Utility.Math/FPMatrix4x4.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPMatrix4x4.cs) | 1017 | 源码 | [U19](#u19) | D88 H |
| 571 | [FuFramework.Utility.Math/FPQuaternion.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPQuaternion.cs) | 682 | 源码 | [U17](#u17) | D12 H |
| 572 | [FuFramework.Utility.Math/FPRandom.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPRandom.cs) | 361 | 源码 | [U21](#u21) | F27 D10 P185 V180 |
| 573 | [FuFramework.Utility.Math/FPVector2.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector2.cs) | 907 | 源码 | [U18](#u18) | H |
| 574 | [FuFramework.Utility.Math/FPVector3.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector3.cs) | 862 | 源码 | [U18](#u18) | D11 H |
| 575 | [FuFramework.Utility.Math/FPVector4.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Math/FPVector4.cs) | 742 | 源码 | [U18](#u18)、[U19](#u19) | D11 H |
| 576 | [FuFramework.Utility.Setting/AppSetting.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/AppSetting.cs) | 326 | 源码 | [N07](#n07)、[O09](#o09)、[V03](#v03)、[V04](#v04) | T28 F20 D20 |
| 577 | [FuFramework.Utility.Setting/GlobalConst.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalConst.cs) | 146 | 源码 | [A02](#a02) | — |
| 578 | [FuFramework.Utility.Setting/GlobalSettings.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/GlobalSettings.cs) | 198 | 源码 | [A08](#a08)、[O14](#o14)、[V04](#v04) | L101 |
| 579 | [FuFramework.Utility.Setting/IdModule.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/IdModule.cs) | 30 | 源码 | 未见单项 | E6 |
| 580 | [FuFramework.Utility.Setting/ServerType.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.Setting/ServerType.cs) | 91 | 源码 | [O14](#o14) | E8 |
| 581 | [FuFramework.Utility.csproj](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility.csproj) | 12 | 工程引用 | 未见单项 | — |
| 582 | [FuFramework.Utility/AssemblyHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/AssemblyHelper.cs) | 173 | 源码 | 未见单项 | L134 R43 D14 |
| 583 | [FuFramework.Utility/BigInteger.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/BigInteger.cs) | 2492 | 源码 | [U15](#u15) | F50 D10 P964 V1452 H |
| 584 | [FuFramework.Utility/CompressionHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/CompressionHelper.cs) | 64 | 源码 | [N02](#n02) | — |
| 585 | [FuFramework.Utility/EnvironmentHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/EnvironmentHelper.cs) | 81 | 源码 | 未见单项 | — |
| 586 | [FuFramework.Utility/IdGenerator.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IdGenerator.cs) | 63 | 源码 | [V02](#v02) | — |
| 587 | [FuFramework.Utility/IllegalWordDetection.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/IllegalWordDetection.cs) | 434 | 源码 | [U10](#u10) | T61 D37 P116 V277 |
| 588 | [FuFramework.Utility/LNumber.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/LNumber.cs) | 465 | 源码 | [U20](#u20) | D14 P154 V154 |
| 589 | [FuFramework.Utility/NetHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/NetHelper.cs) | 129 | 源码 | 未见单项 | — |
| 590 | [FuFramework.Utility/PlatformRuntimeHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/PlatformRuntimeHelper.cs) | 29 | 源码 | 未见单项 | — |
| 591 | [FuFramework.Utility/RandomHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/RandomHelper.cs) | 415 | 源码 | 未见单项 | L282 D14 |
| 592 | [FuFramework.Utility/Singleton.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/Singleton.cs) | 33 | 源码 | 未见单项 | D9 |
| 593 | [FuFramework.Utility/TimeHelper.cs](../../../Server/Framework/FuFramework.Utility/FuFramework.Utility/TimeHelper.cs) | 935 | 源码 | [U06](#u06) | H |

</details>

<details>
<summary>Server/FuFramework.Apps　｜　20 个文件，882 文本行</summary>

直接项目引用　Proto、Core、Monitor。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 594 | [Account/Login/Component/LoginComponent.cs](../../../Server/FuFramework.Apps/Account/Login/Component/LoginComponent.cs) | 51 | 注释 | 全文注释 | S16 Z |
| 595 | [Account/Login/Entity/LoginState.cs](../../../Server/FuFramework.Apps/Account/Login/Entity/LoginState.cs) | 44 | 源码 | [O08](#o08) | D5 S7 Z |
| 596 | [ActorType.cs](../../../Server/FuFramework.Apps/ActorType.cs) | 36 | 源码 | 未见单项 | E14 S16 Z |
| 597 | [AppsHandler.cs](../../../Server/FuFramework.Apps/AppsHandler.cs) | 11 | 源码 | 未见单项 | D9 Z |
| 598 | [BsonClassMapHelper.cs](../../../Server/FuFramework.Apps/BsonClassMapHelper.cs) | 113 | 源码 | 未见单项 | R31 F7 D5 P9 S7 Z |
| 599 | [CacheStateTypeManager.cs](../../../Server/FuFramework.Apps/CacheStateTypeManager.cs) | 46 | 源码 | 未见单项 | R24 D12 S14 Z |
| 600 | [Common/Event/EventAttribute.cs](../../../Server/FuFramework.Apps/Common/Event/EventAttribute.cs) | 17 | 源码 | 未见单项 | S10 Z |
| 601 | [Common/Event/EventId.cs](../../../Server/FuFramework.Apps/Common/Event/EventId.cs) | 53 | 源码 | 未见单项 | D3 S5 Z |
| 602 | [Common/Session/Session.cs](../../../Server/FuFramework.Apps/Common/Session/Session.cs) | 78 | 源码 | [N04](#n04) | T71 D8 V71 S10 Z |
| 603 | [Common/Session/SessionManager.cs](../../../Server/FuFramework.Apps/Common/Session/SessionManager.cs) | 193 | 源码 | [D03](#d03)、[D05](#d05)、[N04](#n04)、[N05](#n05)、[N06](#n06)、[N07](#n07)、[N09](#n09)、[N10](#n10)、[Q02](#q02) | T124 L33 D14 S14 Z |
| 604 | [FuFramework.Apps.csproj](../../../Server/FuFramework.Apps/FuFramework.Apps.csproj) | 24 | 工程引用 | 未见单项 | — |
| 605 | [GlobalUsings.cs](../../../Server/FuFramework.Apps/GlobalUsings.cs) | 38 | 源码 | 未见单项 | Z |
| 606 | [Player/Bag/Component/BagComponent.cs](../../../Server/FuFramework.Apps/Player/Bag/Component/BagComponent.cs) | 14 | 源码 | 未见单项 | D11 Z |
| 607 | [Player/Bag/Entity/BagState.cs](../../../Server/FuFramework.Apps/Player/Bag/Entity/BagState.cs) | 28 | 源码 | [D01](#d01) | D9 S11 Z |
| 608 | [Player/Pet/Component/PetComponent.cs](../../../Server/FuFramework.Apps/Player/Pet/Component/PetComponent.cs) | 17 | 源码 | 未见单项 | D14 Z |
| 609 | [Player/Pet/Entity/PetState.cs](../../../Server/FuFramework.Apps/Player/Pet/Entity/PetState.cs) | 11 | 源码 | 未见单项 | D9 Z |
| 610 | [Player/Player/Component/PlayerComponent.cs](../../../Server/FuFramework.Apps/Player/Player/Component/PlayerComponent.cs) | 20 | 源码 | [D06](#d06) | T15 D12 P15 V15 S15 Z |
| 611 | [Player/Player/Entity/PlayerState.cs](../../../Server/FuFramework.Apps/Player/Player/Entity/PlayerState.cs) | 50 | 源码 | 未见单项 | D9 S11 Z |
| 612 | [Server/Component/ServerComponent.cs](../../../Server/FuFramework.Apps/Server/Component/ServerComponent.cs) | 18 | 源码 | [N10](#n10) | D11 S14 Z |
| 613 | [Server/Entity/ServerState.cs](../../../Server/FuFramework.Apps/Server/Entity/ServerState.cs) | 20 | 源码 | 未见单项 | D9 S11 Z |

</details>

<details>
<summary>Server/FuFramework.CodeGenerator　｜　9 个文件，744 文本行</summary>

直接项目引用　Core。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 614 | [Agent/AgentFilter.cs](../../../Server/FuFramework.CodeGenerator/Agent/AgentFilter.cs) | 66 | 源码 | 未见单项 | L28 F10 D8 P14 V48 S10 Z |
| 615 | [Agent/AgentGenerator.cs](../../../Server/FuFramework.CodeGenerator/Agent/AgentGenerator.cs) | 209 | 源码 | [A12](#a12) | T189 L46 D14 P17 S17 Z |
| 616 | [Agent/AgentInfo.cs](../../../Server/FuFramework.CodeGenerator/Agent/AgentInfo.cs) | 166 | 源码 | [A12](#a12) | D6 S8 Z |
| 617 | [Agent/AgentTemplate.cs](../../../Server/FuFramework.CodeGenerator/Agent/AgentTemplate.cs) | 81 | 源码 | [A12](#a12) | D5 P9 V9 S7 Z |
| 618 | [FuFramework.CodeGenerator.csproj](../../../Server/FuFramework.CodeGenerator/FuFramework.CodeGenerator.csproj) | 27 | 工程引用 | 未见单项 | — |
| 619 | [Utils/ClassDeclarationSyntaxExt.cs](../../../Server/FuFramework.CodeGenerator/Utils/ClassDeclarationSyntaxExt.cs) | 96 | 源码 | 生成器工具 | D10 P15 V15 S12 Z |
| 620 | [Utils/Logger.cs](../../../Server/FuFramework.CodeGenerator/Utils/Logger.cs) | 17 | 源码 | 未见单项 | D5 P7 S7 Z |
| 621 | [Utils/ResLoader.cs](../../../Server/FuFramework.CodeGenerator/Utils/ResLoader.cs) | 55 | 源码 | 未见单项 | L33 R13 D9 P11 V11 S11 Z |
| 622 | [Utils/Tools.cs](../../../Server/FuFramework.CodeGenerator/Utils/Tools.cs) | 27 | 源码 | 未见单项 | D5 P7 V7 S7 Z |

</details>

<details>
<summary>Server/FuFramework.Config　｜　24 个文件，1,240 文本行</summary>

直接项目引用　Core.Config、Utility。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 623 | [Config/EItemSubType.cs](../../../Server/FuFramework.Config/Config/EItemSubType.cs) | 35 | 生成 | 未见单项 | D18 S12 Z |
| 624 | [Config/EItemType.cs](../../../Server/FuFramework.Config/Config/EItemType.cs) | 32 | 生成 | 未见单项 | D18 S12 Z |
| 625 | [Config/EItemUseType.cs](../../../Server/FuFramework.Config/Config/EItemUseType.cs) | 26 | 生成 | 未见单项 | D18 S12 Z |
| 626 | [Config/EQuality.cs](../../../Server/FuFramework.Config/Config/EQuality.cs) | 32 | 生成 | 未见单项 | D18 S12 Z |
| 627 | [Config/PropItem.cs](../../../Server/FuFramework.Config/Config/PropItem.cs) | 60 | 生成 | 未见单项 | D13 P15 V31 S13 Z |
| 628 | [Config/Property.cs](../../../Server/FuFramework.Config/Config/Property.cs) | 112 | 生成 | 未见单项 | D18 P18 V48 S13 Z |
| 629 | [Config/TableManager.cs](../../../Server/FuFramework.Config/Config/TableManager.cs) | 103 | 生成 | [O07](#o07) | T45 D14 P30 V45 S14 Z |
| 630 | [Config/Tables/Achievement.cs](../../../Server/FuFramework.Config/Config/Tables/Achievement.cs) | 96 | 生成 | 未见单项 | D13 P15 V39 S13 Z |
| 631 | [Config/Tables/GlobalDefine.cs](../../../Server/FuFramework.Config/Config/Tables/GlobalDefine.cs) | 60 | 生成 | 未见单项 | D13 P15 V31 S13 Z |
| 632 | [Config/Tables/Item.cs](../../../Server/FuFramework.Config/Config/Tables/Item.cs) | 124 | 生成 | 未见单项 | D13 P15 V47 S13 Z |
| 633 | [Config/Tables/TbAchievement.cs](../../../Server/FuFramework.Config/Config/Tables/TbAchievement.cs) | 56 | 生成 | CS0108 | T18 F18 D18 P20 V25 S13 Z |
| 634 | [Config/Tables/TbGlobalDefine.cs](../../../Server/FuFramework.Config/Config/Tables/TbGlobalDefine.cs) | 49 | 生成 | CS0108 | T18 F18 D18 P20 V25 S13 Z |
| 635 | [Config/Tables/TbItem.cs](../../../Server/FuFramework.Config/Config/Tables/TbItem.cs) | 56 | 生成 | CS0108 | T18 F18 D18 P20 V25 S13 Z |
| 636 | [Config/vec2.cs](../../../Server/FuFramework.Config/Config/vec2.cs) | 52 | 生成 | 未见单项 | D13 P15 V31 S13 Z |
| 637 | [Config/vec3.cs](../../../Server/FuFramework.Config/Config/vec3.cs) | 56 | 生成 | 未见单项 | D13 P15 V33 S13 Z |
| 638 | [Config/vec4.cs](../../../Server/FuFramework.Config/Config/vec4.cs) | 60 | 生成 | 未见单项 | D13 P15 V35 S13 Z |
| 639 | [ConfigComponent.cs](../../../Server/FuFramework.Config/ConfigComponent.cs) | 93 | 源码 | [O07](#o07) | T20 F8 D6 P30 V20 S8 Z |
| 640 | [ConfigManager.cs](../../../Server/FuFramework.Config/ConfigManager.cs) | 88 | 源码 | 未见单项 | D11 V61 S11 Z |
| 641 | [Data/tbachievement.bytes](../../../Server/FuFramework.Config/Data/tbachievement.bytes) | 55 B | 资源 | 2 行，读至末尾 | — |
| 642 | [Data/tbglobaldefine.bytes](../../../Server/FuFramework.Config/Data/tbglobaldefine.bytes) | 4 B | 资源 | 1 行，读至末尾 | — |
| 643 | [Data/tbitem.bytes](../../../Server/FuFramework.Config/Data/tbitem.bytes) | 544 B | 资源 | 12 行，读至末尾 | — |
| 644 | [Extension/CustomAudioType.cs](../../../Server/FuFramework.Config/Extension/CustomAudioType.cs) | 6 | 源码 | 未见单项 | E2 D2 S4 Z |
| 645 | [Extension/ExternalTypeUtil.cs](../../../Server/FuFramework.Config/Extension/ExternalTypeUtil.cs) | 20 | 源码 | 未见单项 | D4 P6 V6 S6 Z |
| 646 | [FuFramework.Config.csproj](../../../Server/FuFramework.Config/FuFramework.Config.csproj) | 24 | 工程引用 | 未见单项 | — |

</details>

<details>
<summary>Server/FuFramework.Hotfix　｜　31 个文件，1,769 文本行</summary>

直接项目引用　Apps、Launcher、CodeGenerator、Core、SuperSocket.ClientEngine。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 647 | [Common/Events/EventDispatcherExtensions.cs](../../../Server/FuFramework.Hotfix/Common/Events/EventDispatcherExtensions.cs) | 73 | 源码 | [N05](#n05) | D8 P36 S10 Z |
| 648 | [FuFramework.Hotfix.csproj](../../../Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj) | 62 | 工程引用 | [O06](#o06) | — |
| 649 | [GlobalUsings.cs](../../../Server/FuFramework.Hotfix/GlobalUsings.cs) | 32 | 源码 | [Q03](#q03) | — |
| 650 | [HotfixHandler.cs](../../../Server/FuFramework.Hotfix/HotfixHandler.cs) | 8 | 源码 | 未见单项 | Z |
| 651 | [Logic/Account/Login/LoginComponentAgent.cs](../../../Server/FuFramework.Hotfix/Logic/Account/Login/LoginComponentAgent.cs) | 98 | 注释 | 全文注释 | S10 Z |
| 652 | [Logic/Account/Login/ReqPlayerCreateHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Account/Login/ReqPlayerCreateHandler.cs) | 13 | 注释 | 全文注释 | S9 Z |
| 653 | [Logic/Account/Login/ReqPlayerListHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Account/Login/ReqPlayerListHandler.cs) | 13 | 注释 | 全文注释 | S9 Z |
| 654 | [Logic/Account/Login/ReqUserLoginHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Account/Login/ReqUserLoginHandler.cs) | 13 | 注释 | 全文注释 | S9 Z |
| 655 | [Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Bag/ReqPlayerSendItemHttpHandler.cs) | 108 | 源码 | [D03](#d03)、[D04](#d04)、[D05](#d05)、[A05](#a05)、[N10](#n10) | T25 D25 P25 V25 S25 Z |
| 656 | [Logic/Http/Player/GetOnlinePlayerHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerHttpHandler.cs) | 40 | 源码 | [N05](#n05)、[N09](#n09) | T26 D37 S20 Z |
| 657 | [Logic/Http/Player/GetOnlinePlayerListHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/GetOnlinePlayerListHttpHandler.cs) | 54 | 源码 | [N09](#n09)、[N12](#n12) | T27 D36 S21 Z |
| 658 | [Logic/Http/Player/KickOffLineByUserIdPlayerHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/KickOffLineByUserIdPlayerHttpHandler.cs) | 43 | 源码 | [N06](#n06) | T26 D34 S20 Z |
| 659 | [Logic/Http/Player/ReqPlayerCreateHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerCreateHttpHandler.cs) | 56 | 源码 | [A01](#a01)、[O13](#o13) | T21 D21 P21 V21 S21 Z |
| 660 | [Logic/Http/Player/ReqPlayerListHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerListHttpHandler.cs) | 61 | 源码 | [O13](#o13) | T21 D21 P21 V21 S21 Z |
| 661 | [Logic/Http/Player/ReqUserLoginHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqUserLoginHttpHandler.cs) | 62 | 源码 | [D07](#d07)、[A01](#a01)、[N12](#n12)、[O08](#o08)、[O13](#o13)、[V01](#v01) | T21 D21 P21 V21 S21 Z |
| 662 | [Logic/Http/ReloadHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/ReloadHttpHandler.cs) | 35 | 源码 | [O02](#o02) | T23 S17 Z |
| 663 | [Logic/Http/TestHttpHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Http/TestHttpHandler.cs) | 37 | 源码 | 业务处理器，非测试 | T24 D34 S18 Z |
| 664 | [Logic/Player/Bag/BagComponentAgent.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs) | 189 | 源码 | [D01](#d01)、[D02](#d02)、[D05](#d05)、[D08](#d08)、[D09](#d09)、[D10](#d10)、[A05](#a05)、[N02](#n02)、[V04](#v04) | T24 L186 D15 V24 S17 Z |
| 665 | [Logic/Player/Bag/ReqAddItemHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqAddItemHandler.cs) | 34 | 源码 | [D08](#d08)、[D10](#d10)、[Q03](#q03)、重复导入 | T17 D17 V17 S17 Z |
| 666 | [Logic/Player/Bag/ReqBagInfoHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqBagInfoHandler.cs) | 30 | 源码 | [D09](#d09)、[Q03](#q03) | T14 D11 V14 S14 Z |
| 667 | [Logic/Player/Bag/ReqRemoveItemHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqRemoveItemHandler.cs) | 33 | 源码 | [D01](#d01)、[D08](#d08)、[Q03](#q03)、重复导入 | T17 D17 V17 S17 Z |
| 668 | [Logic/Player/Bag/ReqUseItemHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqUseItemHandler.cs) | 32 | 源码 | [D02](#d02) | T15 D15 V15 S15 Z |
| 669 | [Logic/Player/Login/PlayerComponentAgent.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Login/PlayerComponentAgent.cs) | 62 | 源码 | [D05](#d05)、[D06](#d06)、[A04](#a04)、[A11](#a11)、[N04](#n04)、[N05](#n05)、[N09](#n09) | T16 D14 V16 S16 Z |
| 670 | [Logic/Player/Login/ReqPlayerLoginHandler.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Login/ReqPlayerLoginHandler.cs) | 28 | 源码 | [D06](#d06) | T13 D5 V24 S8 Z |
| 671 | [Logic/Player/Login/SessionRemoveEventListener.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Login/SessionRemoveEventListener.cs) | 20 | 源码 | [N05](#n05) | T16 D13 P16 V16 S16 Z |
| 672 | [Logic/Player/Pet/PetComponentAgent.cs](../../../Server/FuFramework.Hotfix/Logic/Player/Pet/PetComponentAgent.cs) | 29 | 源码 | 含示例注释 | D6 S8 Z |
| 673 | [Logic/Server/ServerComponentAgent.cs](../../../Server/FuFramework.Hotfix/Logic/Server/ServerComponentAgent.cs) | 174 | 源码 | [D12](#d12)、[A02](#a02)、[A12](#a12)、[N05](#n05)、[N10](#n10)、生成代理对照 | T13 D11 P24 V13 S13 Z |
| 674 | [StartUp/AppStartUpHotfixGameByEntry.cs](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByEntry.cs) | 28 | 源码 | [A02](#a02)、[O01](#o01)、[O07](#o07) | T7 D5 P7 V7 S7 Z |
| 675 | [StartUp/AppStartUpHotfixGameByGateWay.cs](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByGateWay.cs) | 160 | 注释 | 全文注释 | S15 Z |
| 676 | [StartUp/AppStartUpHotfixGameByHeart.cs](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByHeart.cs) | 26 | 源码 | [D03](#d03)、[N06](#n06)、[N08](#n08)、[N09](#n09) | F5 D3 S5 Z |
| 677 | [StartUp/AppStartUpHotfixGameByMain.cs](../../../Server/FuFramework.Hotfix/StartUp/AppStartUpHotfixGameByMain.cs) | 116 | 源码 | [D03](#d03)、[A06](#a06)、[N02](#n02)、[N06](#n06)、[N07](#n07)、[N08](#n08)、[N14](#n14)、[N15](#n15)、[O01](#o01)、[O07](#o07) | T17 D17 P24 V17 S17 Z |

</details>

<details>
<summary>Server/FuFramework.Launcher　｜　5 个文件，185 文本行</summary>

直接项目引用　Apps、Config、Proto、GameAnalytics、StartUp。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 678 | [FuFramework.Launcher.csproj](../../../Server/FuFramework.Launcher/FuFramework.Launcher.csproj) | 41 | 工程引用 | [O06](#o06) | — |
| 679 | [GlobalUsings.cs](../../../Server/FuFramework.Launcher/GlobalUsings.cs) | 30 | 源码 | 未见单项 | Z |
| 680 | [Program.cs](../../../Server/FuFramework.Launcher/Program.cs) | 26 | 源码 | [O08](#o08)、凭据值已省略 | T9 R11 D7 P9 V9 S9 Z |
| 681 | [StartUp/AppStartUpGame.cs](../../../Server/FuFramework.Launcher/StartUp/AppStartUpGame.cs) | 86 | 源码 | [O01](#o01)、[O03](#o03)、[O06](#o06)、[Q02](#q02) | T11 D11 V11 S11 Z |
| 682 | [quick_start-game.bat](../../../Server/FuFramework.Launcher/quick_start-game.bat) | 2 | 工程 | [O05](#o05)、[O08](#o08)、[Q03](#q03)、首行非 ASCII | — |

</details>

<details>
<summary>Server/FuFramework.Proto　｜　9 个文件，1,073 文本行</summary>

直接项目引用　NetWork。

| 编号 | 文件 | 行或字节 | 范围 | 结论与关联 | 标记 |
|---:|---|---:|---|---|---|
| 683 | [BuiltIn/DiscoveryCenter.cs](../../../Server/FuFramework.Proto/BuiltIn/DiscoveryCenter.cs) | 216 | 源码 | 内置协议 | S14 Z |
| 684 | [FuFramework.Proto.csproj](../../../Server/FuFramework.Proto/FuFramework.Proto.csproj) | 16 | 工程引用 | 未见单项 | — |
| 685 | [MessageIds/MessageIds.gen.cs](../../../Server/FuFramework.Proto/MessageIds/MessageIds.gen.cs) | 56 | 生成 | [N13](#n13)、双端 23 条一致 | E6 D6 |
| 686 | [MessageProtoHandler.cs](../../../Server/FuFramework.Proto/MessageProtoHandler.cs) | 8 | 源码 | 未见单项 | Z |
| 687 | [Proto/Bag.cs](../../../Server/FuFramework.Proto/Proto/Bag.cs) | 247 | 生成 | [D08](#d08)、[D09](#d09) | S9 |
| 688 | [Proto/Basic.cs](../../../Server/FuFramework.Proto/Proto/Basic.cs) | 51 | 生成 | [N15](#n15) | S9 |
| 689 | [Proto/Common.cs](../../../Server/FuFramework.Proto/Proto/Common.cs) | 125 | 生成 | 未见单项 | E12 S9 |
| 690 | [Proto/Inner_Basic.cs](../../../Server/FuFramework.Proto/Proto/Inner_Basic.cs) | 9 | 生成 | 生成空命名空间 | — |
| 691 | [Proto/User.cs](../../../Server/FuFramework.Proto/Proto/User.cs) | 345 | 生成 | 未见单项 | S9 |

</details>
