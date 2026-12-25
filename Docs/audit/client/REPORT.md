# FuFramework2.0 客户端代码审计

## 整改进度 · 2026-12-25

验收证据仅保存在本机的 `Unity/.unity/audit/client/`，由 Git 忽略。下方截图和请求日志链接仅在保留这些文件的工作区有效。

**跨模块复审追加的 7 项已处理。** F-01 至 F-05 及外部进程输出限制已验收。历史记录中的 `ActionPriority.cs` 链接已指向改名后的 `EActionPriority.cs`，原始审计清单保留旧路径和行号。

**P0、P1、P2 全部已验收，包含 P2-03-A、P2-03-B 两项追加修复。P3 全部已验收，包含 P3-05-A 至 P3-05-D。V-01、V-02、V-03 和 V-05 已复现、修复并验收。V-06 已通过本地隔离回归并验收。V-04 在 Android MuMu 上未复现，本轮保留原判断。** 以下审计正文保留原始发现与当时行号。原始审计已确认待改 0 项，待验证 0 项。V-02 追加的窗口恢复、创建重试和选角复用均已验收，已纳入的追加项剩余 0 项。P2-07 的背包请求已随 P1-01 处理，下载部分 P2-07-C 与 P2-14 合并验收。

- Unity 编辑器 Play 模式，仅使用本机模拟服务。对照[请求记录](../../../Unity/.unity/audit/client/P0-01/requests.log)，前 4 行为旧版，末 15 行为最终版填入真实输入框后的复测。账号 10001 的首查、创建、复查从 10001 → 10000 → 10000 变为三次 10001。4294967297 和合法账号 10000 均保持原值。已有角色直接进入列表。
- 登录响应为 0 时不查角色。创建参数为 null、字符串、装箱 int 或 0L 时均原窗提示且未发送创建或复查请求。首轮发现重开会残留错误提示，补充清理后复测通过。隔离副本将创建 ID 改回 10000，静态断言失败，恢复后通过。
- 项目编译脚本退出 0，确认域重载。中文 Game 视图 1012×569，见[登录默认态](../../../Unity/.unity/audit/client/P0-01/login.png)、[登录返回 0](../../../Unity/.unity/audit/client/P0-01/login-error.png)、[创建默认态](../../../Unity/.unity/audit/client/P0-01/create.png)、[创建参数 0L](../../../Unity/.unity/audit/client/P0-01/create-error.png)。
- **范围外发现**　登录逻辑读取 txtUsername 和 txtPassword 标签，实际输入控件为 inputUserName 和 inputPassword。首轮驱动修改了标签，最终复测改填实际输入框。模拟服务按测试用例返回指定 ID，不验证凭据，因此仅证明登录响应之后的账号传递。建议单独修正登录字段并验证凭据与账号映射。本批没有修改该行为、服务端授权或历史数据。

### 第二批首项 · P1-01 及两项追加修复

在 P1-01 背包跨会话残留之外，追加以下两项，单独跟踪，不改动原始审计统计。

- 登录判空与提交已统一读取真实输入框。Unity Play 本机模拟服务按两组输入分别匹配 10001 和 4294967297，首查、创建与复查均一致。三类空输入未发包。见[旧版记录](../../../Unity/.unity/audit/client/P1-01/login/red/requests.json)、[修复后记录](../../../Unity/.unity/audit/client/P1-01/login/green/requests.json)、[登录默认态](../../../Unity/.unity/audit/client/P1-01/login/green/login.png)和[空密码](../../../Unity/.unity/audit/client/P1-01/login/green/empty1.png)。
- 背包请求和使用操作均受界面及会话令牌约束，失败不开窗，登出清空缓存。使用 RPC 不再重复扣量或覆盖更新的推送。10 件使用 3 件后保持 7 件，推送 4 后再收到旧回包 7 仍为 4。相同会话按到达顺序处理，没有增加全量重查。
- 使用实际业务逻辑和离线替身验证，未连接真实游戏服。[RPC 断言](../../../Unity/.unity/audit/client/P1-01/rpc/green.log)从 22 项失败变为 26 项全通过，[登出与空态](../../../Unity/.unity/audit/client/P1-01/extra/green.log)从 7 项失败变为 9 项全通过。隔离副本恢复扣量和移除登出清理分别使 4 项和 2 项断言失败。换号结果来自模拟会话。
- Unity 编译通过并确认域重载。Play 中以模拟推送驱动实际背包，8 项状态检查和 3 项切页检查通过。中文 Game 视图 1012×569，见[持有 10 件](../../../Unity/.unity/audit/client/P1-01/bag/green/full.png)、[用尽](../../../Unity/.unity/audit/client/P1-01/bag/green/empty.png)、[清空重开](../../../Unity/.unity/audit/client/P1-01/bag/green/reopen.png)和[切回道具](../../../Unity/.unity/audit/client/P1-01/bag/tabs/back.png)。
- 另发现道具 10001 名称和描述为空。道具表第 6 行 C、E 导出列为空，中文写在 D、F 说明列。[运行时取值](../../../Unity/.unity/audit/client/P1-01/bag/tabs/text.txt)显示配置、翻译键与 UI 均为空，本批未改表。

### P1-02 · 频道关闭时终结 RPC 等待

- Unity 编译通过并确认域重载。同一探针从[旧版 7/11](../../../Unity/.unity/audit/client/P1-02/channel-old2.json)变为[修复后 11/11](../../../Unity/.unity/audit/client/P1-02/channel-new.json)。离线连续请求两次，等待数从 2 降为 0。空 socket 关闭后旧请求取消，取消回调中新发的请求保持等待。
- 本机 TCP 收到 14 字节后手动触发断线关闭。迟到包验证到 TryReply，未运行后续通知派发。[隔离竞争测试](../../../Unity/.unity/audit/client/P1-02/mutation/green.log)两组各 200 次，无残留。恢复空 socket 提前返回后，[变异副本](../../../Unity/.unity/audit/client/P1-02/mutation/mutant.log)再次挂起。

### P1-02 追加 · WebSocket 同实例重连已验收

- 关闭旧频道时，取消回调可同步发起重连。改为先取走旧令牌源，关闭时只取消旧连接。令牌取消状态由[旧版](../../../Unity/.unity/audit/client/P1-02/ws/ws-old.json)的 `old=False new=True` 变为[修复后](../../../Unity/.unity/audit/client/P1-02/ws/ws-new.json)的 `old=True new=False`。
- [Unity 编译](../../../Unity/.unity/audit/client/P1-02/ws/compile.log)通过，[RPC 回归](../../../Unity/.unity/audit/client/P1-02/channel-ws.json)通过 11/11。[本机监听端](../../../Unity/.unity/audit/client/P1-02/ws/entry-new.json)连续 4 次收到握手请求。未完成完整握手，未覆盖底层回调并发。此项不计入原始 32 组。

### P1-03 · 下载证书校验

- Windows Unity 编辑器下，普通下载、指定起点和指定区间三个入口在[旧版](../../../Unity/.unity/audit/client/P1-03/tls/old/helper/1797654559920643200/result.txt)均接受本机不受信任证书，各收到 17 字节。[修复后](../../../Unity/.unity/audit/client/P1-03/tls/new/helper/1797654604990442100/result.txt)均报告 SSL CA certificate error，收到 0 字节，可信 HTTPS 请求均成功。其他平台未测。
- [模块测试](../../../Unity/.unity/audit/client/P1-03/tls/new/module/1797654607015439800/module.txt)返回失败，正式文件及临时文件内容均保留。[编译](../../../Unity/.unity/audit/client/P1-03/compile.log)通过，[三个变异](../../../Unity/.unity/audit/client/P1-03/mutation/green.log)均被识别。已删除公开类型 DownloadCertificateHandler，仓库外直接引用方需迁移。未改 YooAsset 和续传逻辑。

### P1-04 · 断点续传与换版保护

- [下载回归](../../../Unity/.unity/audit/client/P1-04/regression.log)共 26 项。旧版把 3 字节前缀和完整 10 字节拼成 13 字节并报告成功。修复后，同版本续传和服务端忽略 Range 均得到 `ABCDEFGHIJ`，同长度换版得到 `1234567890`。已在断网后重建下载模块，未实际重启 Unity 进程。
- [磁盘记录检查](../../../Unity/.unity/audit/client/P1-04/record/1797668333741431700/actual.log)通过 17 项。[两步编译](../../../Unity/.unity/audit/client/P1-04/compile2.log)和 [HTTPS 回归](../../../Unity/.unity/audit/client/P1-04/https/tls/new/helper/1797668512979509000/result.txt)通过。当前拒绝非 identity 编码。记录校验无法识别同长度的本地内容篡改。416 自动重排仍由 P2-14 跟踪。

### P1-05 · 实体挂接成环保护

- [旧版](../../../Unity/.unity/audit/client/P1-05/isolated/old.log)可形成二、三节点环。修复后六个入口均在解绑前拒绝成环。[隔离检查](../../../Unity/.unity/audit/client/P1-05/isolated/new.log)通过 30 项，分别移除两次祖先检查和两处过期通知保护，四个变异均被识别。
- [Unity 编译](../../../Unity/.unity/audit/client/P1-05/compile.log)通过。[预览场景](../../../Unity/.unity/audit/client/P1-05/editor/Probe1797670549975558300.json)中，实体 3 在回调中改挂到 4 后，父引用和显示层级均指向 4。4 个实体全部隐藏、回收并可复用。未覆盖同父实体内部更换挂点的重入。

### P1-06、P1-07 · 外图回填与共享下载

- Unity Play 中让红图 A 晚于蓝图 B 完成。[旧版](../../../Unity/.unity/audit/client/P1-06-07/play/old/1797673238505727300/reverse.png)显示红色，重新读取 B 也得到红色。[修复后](../../../Unity/.unity/audit/client/P1-06-07/play/new/1797673410146301000/reverse.png)画面和缓存均为蓝色。[共享请求截图](../../../Unity/.unity/audit/client/P1-06-07/play/new/1797673410146301000/clear-share.png)中首个控件保持空白，另两个控件只发一次请求，都显示蓝色。
- [编译](../../../Unity/.unity/audit/client/P1-06-07/compile.log)通过。[Play 检查](../../../Unity/.unity/audit/client/P1-06-07/play/new/1797673410146301000/result.txt)通过 22 项，使用真实控件和本机 HTTP 服务。[隔离测试](../../../Unity/.unity/audit/client/P1-06-07/isolated/new.log)通过 15 项，资源句柄使用替身。移除回填保护和恢复普通任务重复等待的两个变异均被识别。P3-02 单独跟踪。

### P1-08、P1-09 · 语言切换失败与请求乱序

- 保留原表引用，候选表校验成功后仅最后一次选择可提交。当前中文，选英文再选日文，日文失败且英文迟到时仍显示中文，不写入偏好，也不发送刷新通知。
- [编译](../../../Unity/.unity/audit/client/P1-08-09/cleanup.log)通过。[改前](../../../Unity/.unity/audit/client/P1-08-09/isolated/before.log)复现 12 项失败，[改后](../../../Unity/.unity/audit/client/P1-08-09/isolated/after.log)22 项全通过。移除空表和并发保护分别触发 2 项和 7 项失败。[资源桩](../../../Unity/.unity/audit/client/P1-08-09/isolated/launcherReal.log)验证 4 种加载和释放路径。
- [Play 记录](../../../Unity/.unity/audit/client/P1-08-09/play/1797676168525688400/states.txt)中，等待和空表失败画面与默认态一致。[内存提交英文译文](../../../Unity/.unity/audit/client/P1-08-09/play/1797676168525688400/commit-event.png)后输入内容保留。偏好与乱序在隔离环境验证。
- 另记待处理项　[登录按钮](../../../FairyGUIProject/assets/Login/Comp/BtnLogin.xml#L7)写死中文，英文表缺对应键。本轮未改，不计入原审计组数。

### P1-10 · FairyGUI 发布清理

- 窗口和组件仅自动清理失效生成文件与配套 .meta，手写文件保留并列出路径。AI 执行发布或接手结果后负责迁移、废弃清理与验证。
- 独立编辑器副本调用真实清理函数。[旧版](../../../Unity/.unity/audit/client/P1-10/20261219-193401/test/old/first.errors.json)使用配套文件替身，出现 16 项差异。新版使用实际 .meta 文件名，[首次](../../../Unity/.unity/audit/client/P1-10/20261219-193401/test/direct1/first.errors.json)与[重复清理](../../../Unity/.unity/audit/client/P1-10/20261219-193401/test/direct1/repeat.errors.json)均为零差异。
- [迁移演练](../../../Unity/.unity/audit/client/P1-10/20261219-193401/practice/verify.log)使用模拟控件，能识别漏绑事件和未迁移旧类。[Unity 检查](../../../Unity/.unity/audit/client/P1-10/20261219-193401/compile.log)零错误，项目 C# 未变，未触发域重载。未发布真实工程。

### P1-11 · 协议生成脚本传递退出码

- 客户端、服务端及注册表 Bash 入口使用 `exec`。替身返回 37 时，[改前](../../../Unity/.unity/audit/client/P1-11/initial.2akD/result.log)依次返回 0、1、0，改后三者均返回 37。
- Git Bash 隔离验证通过 [29 项回归](../../../Unity/.unity/audit/client/P1-11/after.log)、[3 项同名工程路径检查](../../../Unity/.unity/audit/client/P1-11/cdpath-after.IVD9/result.log)和 [6 项变异检查](../../../Unity/.unity/audit/client/P1-11/mutation.log)。[Unity 检查](../../../Unity/.unity/audit/client/P1-11/compile-final.log)零错误，未触发域重载。未运行真实生成器或 macOS/Linux 编辑器，43 个协议与生成文件摘要保持一致。

### P1-12、V-05 · 场景卸载与重入

- Unity Play 使用 Main 的不同实例验证。[改前](../../../Unity/.unity/audit/client/P1-12-V-05/play/1797690221245396000/states.txt)第 213 帧主动卸载成功事件名称为空，第 220 帧旧句柄失效但仍有登记，重进返回空。[改后](../../../Unity/.unity/audit/client/P1-12-V-05/play/1797690387238823500/states.txt)事件名称为 Main，旧记录已移除，第 224 帧重进成功。
- [编译](../../../Unity/.unity/audit/client/P1-12-V-05/compile.log)零错误并确认域重载。[隔离回归](../../../Unity/.unity/audit/client/P1-12-V-05/isolated/after.log)通过 13 项，覆盖跨路径切换、叠加加载、卸载失败恢复及模块重启。移除监听、按路径误删、丢失名称快照三种变异均被识别。

### F-05 · 外图缓存驱逐（已验收）

两个控件共用同一张图片时，缓存驱逐只归还自身引用。[Unity Play 验收记录](../../../Unity/.unity/audit/client/closeout/f05/verification.md)显示第 65 张图加入后，两处仍显示红图。左侧换图、右侧回池再取出后保持左蓝右红。首图引用数从 3 降到 2、1，最终归零并释放。34 项隔离验证和 22 项历史回归通过。本地资源句柄使用替身，未验证真实资源包卸载。

### F-04 与外部进程输出限制（已验收）

预览和应用批处理在 Python 返回后立即保存退出码。替身返回 37、缺少 Python 时，改前均误报 0，改后分别返回 37、9009。多语言控制台分路保留末尾 65,536 个 UTF-16 代码单元，完整报告不变。外部上传丢弃输出，Git 提交号截断时回退为 `unknown`。

[Windows 验收记录](../../../Unity/.unity/audit/client/closeout/f04/verification.md)含 24 项批处理对照、5 项替身弹窗、19 项执行器及 15 项调用方检查。双路无换行输出从约 256 KiB 增至 64 MiB 时，.NET 8 隔离副本累计托管分配从 831,152 增至 831,208 字节。未测 Unity 峰值内存，未执行真实清理或上传。非 Windows 未实测，后代进程持有管道时读取线程可能延迟退出。

### F-02、F-03 · 实体挂接与批量解绑（已验收）

父回调内将挂点从左手改为右手后，最终保留右手。入口仅有一条关系时，批量解绑从执行四次变为一次，回调新建的一条关系保留。[改前对照](../../../Unity/.unity/audit/client/closeout/entity/f02-f03/1798206285331676200/before.log)与[改后 18 项隔离回归](../../../Unity/.unity/audit/client/closeout/entity/f02-f03/1798206285331676200/after.log)均符合预期，移除版本校验和恢复原循环的两个变异均被识别。

Unity 编译零错误。[独立预览场景](../../../Unity/.unity/audit/client/closeout/entity/f02-f03/preview-1798206308061538000/probe.json)验证真实 Transform 和隐藏顺序。[实际执行 OnDispose](../../../Unity/.unity/audit/client/closeout/entity/f02-f03/dispose-1798206456501505000/probe.json)时，4 个实体各隐藏和回收一次，回收队列清空。未加载资源包，未验证资源卸载。

### F-01 · 顶号通知与断线顺序（已验收）

TCP 和 WebSocket 在主线程优先派发顶号通知。当前玩家已登录或正在有效登录时立即退回登录页并提示一次。登录回包和通知同帧待处理时，模拟玩家 70001 从错误进入游戏变为登录取消、玩家 ID 为 0、重连 0 次。原 P2-01 的暂存原因方案已替换，下方保留当时的验收记录。

补验发现，顶号通知后立即断线会先取消登录请求，导致通知被忽略。修复后先派发已排队的终止通知，再取消旧请求。TCP 和 WebSocket 的登出次数均从 0 变为 1，已取消的登录仍忽略通知。

Unity 编译零错误。[本地验收记录](../../../Unity/.unity/audit/client/closeout/f01/verification.md)包含 52 项回环、3 项拨号取消和 1 项注册表重置验证，全部通过。普通掉线验证到重连启动，未连接线上服务器或进行双设备互踢。

### P2-01 · 顶号提示

- Unity Play 注入模拟顶号及断线通知，未连接真实服务器。[改前](../../../Unity/.unity/audit/client/P2-01/play/1797692112906884500/states.txt)登录页打开后提示消失。改后先清理旧会话，再展示[服务端文案](../../../Unity/.unity/audit/client/P2-01/play/1797692536240368800/kick.png)或[默认提示](../../../Unity/.unity/audit/client/P2-01/play/1797692536240368800/fallback.png)。[延迟加载实测](../../../Unity/.unity/audit/client/P2-01/play/1797692550209465200/states.txt)确认前后登录窗口序号均为 3。
- 主动登出会清除尚未消费的顶号原因，防止下次普通断线被误判。[编译](../../../Unity/.unity/audit/client/P2-01/compile.log)通过并确认域重载。[隔离回归](../../../Unity/.unity/audit/client/P2-01/isolated/after.log)通过 17 项，5 组变异均被识别。

### P2-02 · RPC 超时计时

- RPC 从主线程登记时按 Unity 实时时钟计时，同帧先处理回包。后台请求切回主线程前后核对连接，断线调试读数沿用最近一次采样。
- Unity Play 使用本地回环连接。[改前](../../../Unity/.unity/audit/client/P2-02/play/old-1797695088163141100.txt)暂停 6 秒仍在等待。[改后](../../../Unity/.unity/audit/client/P2-02/play/new-1797695677346960700.txt)暂停时约 5.003 秒超时，另一请求从第 2 秒停更至第 8 秒，恢复首轮超时，剩余等待为 0。未验证真机深度休眠。
- [编译](../../../Unity/.unity/audit/client/P2-02/compile-final.log)零错误并确认域重载。[线程](../../../Unity/.unity/audit/client/P2-02/tests/thread-after/result.log)与[计时](../../../Unity/.unity/audit/client/P2-02/tests/clock-after/result.log)共 25 项通过。[变异验证](../../../Unity/.unity/audit/client/P2-02/mutation.log)检出逐帧截断与颠倒回包顺序两种错误。

### P2-03 · 间隔定时器暂停与回调重入

- P2-03 使用 20ms 间隔，单帧推进 90ms 并在首次回调暂停。[改前](../../../Unity/.unity/audit/client/P2-03/play/old-1797698775313788400.json)共触发 4 次，[改后](../../../Unity/.unity/audit/client/P2-03/editor.log)触发 1 次并保留 70ms。恢复后推进 1ms，累计执行 4 次，余约 11ms。
- P2-03-A 帧快照与回调后按原 ID 和实例核对归属。[旧回调抛错](../../../Unity/.unity/audit/client/P2-03-A/after-probe.txt)和[倒计时完成](../../../Unity/.unity/audit/client/P2-03-A/after-countdown.txt)均不再误回收新实例。[批量停止](../../../Unity/.unity/audit/client/P2-03-A/after-batch.txt)只结束 ID 1、2，复用对象的 ID 3 下一帧正常触发。
- P2-03-B 注册器批量操作各自租用快照。[改前](../../../Unity/.unity/audit/client/P2-03-B/editor.txt)释放过程中重入恢复操作会遗留两个定时器。[改后 16 组](../../../Unity/.unity/audit/client/P2-03-B/final-green.txt)及[清理 6 组](../../../Unity/.unity/audit/client/P2-03-B/cleanup.txt)均通过。清理期间同注册器三类启动均返回 -1，普通批量停止仍允许新建。
- 使用 Unity 编辑器独立模块和真实引用池验证，未依赖游戏业务入口。[最终编译](../../../Unity/.unity/audit/client/P2-03-B/compile-final.log)零错误并确认域重载。[隔离回退](../../../Unity/.unity/audit/client/P2-03-B/isolated/verify/mutation/result.log)检出 8 组漏停。两项追加修复随 P2-03 一并验收。

### P2-04 · 手动暂停与应用暂停

Unity Play [改前](../../../Unity/.unity/audit/client/P2-04/play/before-1797742541756431000.txt)切回前台会解除手动暂停，后台新声音也会播放。[改后](../../../Unity/.unity/audit/client/P2-04/play/final-1797742988102735300.txt)切回前台时采样位置保持在 108288，手动恢复后推进到 120576。后台请求延后起播，暂停和待播期间代理仍被占用。

### V-01 · 角色登录异常回包与过期事务

2026-12-24 已验收。初登和重连在写入缓存前检查 ErrorCode 和 PlayerInfo，保留玩家状态 Code 的语义。失败保留旧缓存并清除本轮挂起的推送。选角窗口提示后可重试。主窗口打开后仅当前事务且返回窗口非空时通知引导。

[登录回包与补充用例](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/run-after.txt)、[初登时序](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/race-after.txt)、[重连时序](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/reconnect-after.txt)共 28 项隔离测试由 20 项失败降至 0，反事实对照另计。[Unity 编译](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/compile-final.log)零错误。编辑器 Play 中文界面 1012×569，本地模拟错误和空玩家均[显示失败提示](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/error.png)，[确认后可重试](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/retry.png)，[关闭后迟到回包未弹窗](../../../Unity/.unity/audit/client/V-01/20261224-214652-409/state-cancel.json)。未连接真实业务服务，未证实线上出现该异常回包。

### V-04 · 自然结束时的资源释放

MuMu Android 12 开发包使用项目 OGG 资源，在 SFX 组内静音、非循环播放。[首轮](../../../Unity/.unity/audit/client/V-04/Read-probe.txt)与[第二轮](../../../Unity/.unity/audit/client/V-04/Read2final-probe.txt)共 11 次自然结束，每次回调一次并清空音频引用。9 次直接观察到句柄在同帧失效，2 次经公共入口无法读取私有句柄。44 秒背景音乐在第 22957 帧回调时播放位置仍等于长度。另有两次手停对照。未覆盖实体设备、iOS 或底层内存回收。

### P2-05 · 主档解析失败时恢复备份

Unity 编辑器使用隔离目录和真实语言存档。[改前](../../../Unity/.unity/audit/client/P2-05/before-1797761268863116200/cases/checks.txt)主档通过文件校验但解析抛出 EndOfStreamException，备份可读出 Original，服务仍返回 Corrupt。[改后](../../../Unity/.unity/audit/client/P2-05/after-1797762005267387600/cases/checks.txt)可恢复备份，主备均无法解析或主档无法隔离时保留原件并拒绝该键写入。[异步测试](../../../Unity/.unity/audit/client/P2-05/after-1797762005267387600/race/race.txt)中序号 7 和 11 的旧写入均被拒绝，待保存标记保留，新写入成功。完整回归 5 轮通过，未在移动设备上验证。

### P2-06 · 语言名称与切换请求校验

[改前](../../../Unity/.unity/audit/client/P2-06/before-1797767012374766200/checks.log)偏好和存档均接受字符串 999，非法切换会取消英文请求并加载 999。[改后](../../../Unity/.unity/audit/client/P2-06/after-1797767185645712300/checks.log)两个入口按注册表校验名称，非法请求立即失败，英文仍可正常提交一次。单线程隔离回归连续三轮各通过 77 项，含 P1 的 22 项。[Unity 编译](../../../Unity/.unity/audit/client/P2-06/compile-after.log)通过，[编辑器探针](../../../Unity/.unity/audit/client/P2-06/verify-result.json)验证 24 个输入。未覆盖实际线程切换和移动设备。

### P2-07-A · 频道 RPC 和编辑器重发

本机回环测试中，调用方取消后，[旧接口](../../../Unity/.unity/audit/client/P2-07-A/before-run.txt)仍有一条等待，[新接口](../../../Unity/.unity/audit/client/P2-07-A/after-run.txt)等待清零，发送队列仍有一条消息。省略令牌的调用按预期编译失败。三轮各通过 11 项频道回归、2 项取消测试和 23 项编辑器断言。探针调用真实反射入口，模拟弹窗关闭。[Android 条件编译检查](../../../Unity/.unity/audit/client/P2-07-A/player-after/verify.txt)确认框架程序集未包含三个调试成员，未构建完整 APK。

### P2-07-B · 资源句柄等待必传令牌

[仅前移令牌](../../../Unity/.unity/audit/client/P2-07-B/before-1797774617341951900/shifted.log)时，36 种调用绑定到通用枚举器扩展。增加禁用重载后，[实际程序集](../../../Unity/.unity/audit/client/P2-07-B/after-1797774707573960100/assembly.log)共 102 项符合预期，上述 36 种均报告 CS0619。[编辑器与 Android 条件编译](../../../Unity/.unity/audit/client/P2-07-B/calls.txt)下四处调用均绑定项目适配器。使用可控句柄和循环替身的 [86 项行为测试](../../../Unity/.unity/audit/client/P2-07-B/wait-after-1797774708961292500/checks.log)与改前日志一致。未构建完整安装包。

### P2-07-C 与 P2-14 · 下载取消及同任务重试

Unity 编辑器连接本地 HTTP 服务。[改前](../../../Unity/.unity/audit/client/P2-07-C/baseline.log)从第 3 字节续传收到 416，原等待提前返回 false。[改后 30 个场景](../../../Unity/.unity/audit/client/P2-07-C/regression.log)全部通过。任务 37 回退到全量请求后返回 true，仅发一次成功事件。任务 38 连续收到两次 416 后只失败一次，保留原目标文件。

[两项缺参检查和 11 个取消场景](../../../Unity/.unity/audit/client/P2-07-C/cancel.log)通过。工作线程取消排队任务未发请求，重试中取消后 3 个代理全部归还。[最终编译](../../../Unity/.unity/audit/client/P2-07-C/compile3.log)零错误并确认域重载。[HTTPS 辅助器](../../../Unity/.unity/audit/client/P2-07-C/tls.log)拒绝三次自签请求，可信请求返回 200、206、206。[模块级自签验证](../../../Unity/.unity/audit/client/P2-07-C/tlsmodule.log)保留原文件和临时文件。仓库外调用两个下载入口时需在 URI 后补传令牌并重新编译。

### P2-08 · 路径段拼接

在 Unity 编辑器用同一组输入对照，[改前](../../../Unity/.unity/audit/client/P2-08/before.json)通过 13/29 项，[改后](../../../Unity/.unity/audit/client/P2-08/after.json)通过 29/29 项。`/data/app` 和 `foo` 的拼接结果从 `/data/appfoo` 修正为 `/data/app/foo`。两处纹理导入目录及四项包含判断保持一致。空段跳过，显式传入 `"/"` 可保留尾斜杠。共享缓冲区的并发行为未改。

[Unity 编译](../../../Unity/.unity/audit/client/P2-08/compile.log)零错误并确认域重载。两次临时探针的 CS0162 警告在[仅返回常量的对照脚本](../../../Unity/.unity/audit/client/P2-08/control-result.json)中也能复现，前后均返回完整的 29 条结果。

### P2-09 · 资源路径与目录复制边界

[改前](../../../Unity/.unity/audit/client/P2-09/before.json)通过 7 项、失败 16 项，旧版缺少私有判断方法，跳过 7 项。[改后](../../../Unity/.unity/audit/client/P2-09/after.json)全部 30 项通过。资源路径不再命中 `StreamingAssets_backup/x`，正常相对路径去掉前导斜杠。实际复制 `Data` 到 `Data_backup` 成功，顶层和嵌套文件内容一致。`Data/` 复制到自身在写入前即被拒绝。Android URI 的 4 项检查为编辑器模拟，未上机。

[编译](../../../Unity/.unity/audit/client/P2-09/compile.log)零错误并确认域重载，[P2-08 回归](../../../Unity/.unity/audit/client/P2-09/combine.json)通过 29/29 项。保留目录复制忽略大小写的行为，未扩展到符号链接和目录联接。

### P2-10 · 编辑器外部进程阻塞

[隔离复现](../../../Unity/.unity/audit/client/P2-10/baseline.log)两种旧读法均阻塞在标准输出读取阶段。上传相关命令每条限时 30 分钟，本地化预览或清理每次 5 分钟，Git 提交号查询 3 秒，失败回退为 `unknown`。

Windows 编辑器[编译通过](../../../Unity/.unity/audit/client/P2-10/compile-integration.log)，[执行器](../../../Unity/.unity/audit/client/P2-10/runner-final.log)通过 12 项，[调用方隔离验证](../../../Unity/.unity/audit/client/P2-10/integration.log)通过 11 项。测试使用 950 毫秒短时限。父进程先退出、后代持有管道时，执行器约 960 毫秒返回并提示清理未确认，模拟后代随后自行退出。未执行实际上传、发布或配置清理。命令传参与日志归 P2-11，批处理退出码传递风险尚未实测。

### P2-11 · 上传命令传参与日志

非 Windows 平台把完整命令作为 `sh -c` 的单个参数传入。构建日志和状态不再回显命令及进程输出。Windows 编辑器[编译通过](../../../Unity/.unity/audit/client/P2-11/compile-tooltip.log)。[隔离验证](../../../Unity/.unity/audit/client/P2-11/upload-final.log)使用 Git for Windows 的 sh，带空格的文件名 `a b.txt` 保持完整，日志和状态均未命中测试标记。未在原生 macOS、Linux 上运行，未实际上传或发布。

构建摘要和基础配置默认隐藏外部命令。基础配置按环境保留切换上传方式时的临时草稿，保存时只保留当前方式的目标。[设置窗口回归](../../../Unity/.unity/audit/client/P2-11/settings-tooltip.log)覆盖 42 个字段。验收反馈修复后，[10 处绘制检查](../../../Unity/.unity/audit/client/P2-11/tooltip-20261221234606/test.log)确认上传命令和 CDN 清理的标签、状态文字及展开后的输入行均使用原字段提示。

### P2-12 · 图集整理保存结果

一键清理重复图片、一键合并同文件重复 ID、一键清理未引用资源均已验收。三处共用逐包保存逻辑，单包抛错时打印包名和原因，继续处理其余包。汇总分别统计保存成功和失败的包数。

[旧版对照](../../../Unity/.unity/audit/client/P2-12/baseline-result.txt)中，5 个模拟包有 2 个抛错，三个入口仍报告保存了 5 个包。修复后均报告成功 3 个、失败 2 个。[公共方法 6 项](../../../Unity/.unity/audit/client/P2-12/helper.log)和[入口回归 15 项](../../../Unity/.unity/audit/client/P2-12/final-result.txt)通过。测试在独立 Lua 环境中执行插件副本，51 个资源文件和 8 份包清单未变化，未验证 FairyGUI 编辑器内真实落盘。

### P2-13 · Jenkins 请求参数

改用 Groovy JSON 序列化生成请求。灰度发布时必须显式填写比例，正比例要求有效盐值。比例填 0 且白名单为空时暂停所有设备的灰度。其他发布状态忽略灰度输入。

[旧版复现](../../../Unity/.unity/audit/client/P2-13/baseline-check.log)确认含双引号的标签会破坏 JSON，灰度请求也缺少三个字段。[隔离回归](../../../Unity/.unity/audit/client/P2-13/final.log)通过 30 组，11 组有效请求的字段类型和值正确，19 组无效输入在写请求前被拦截。仅在本地 Groovy 环境执行请求生成阶段，未触发真实构建或发布，未验证目标 Jenkins 沙箱和 CPS 兼容性。

### P3-01 · 双向字典空值写入保护

`TryAdd` 在写入前拒绝新键对应的空值，异常参数名为 `value`。已有键传入空值仍返回 `false`。非空值路径没有新增字典查询。

Unity 编辑器内用独立实例执行 `TryAdd(42, null)`。[修复前](../../../Unity/.unity/audit/client/P3-01/baseline-check.log)捕获异常后数量为 0，仍能查到键 42，重加失败。[编译和域重载通过](../../../Unity/.unity/audit/client/P3-01/compile.log)后，[复测](../../../Unity/.unity/audit/client/P3-01/final-check.log)确认键 42 无残留，使用同一键添加 `typeof(string)` 成功。重复值回滚、空键、可空类型、双向删除及清空重建均通过。未改动业务注册表。

### P3-02 · LRU 回调重入和异常隔离

[旧版探针](../../../Unity/.unity/audit/client/P3-02/baseline.log)中，容量为 1 的缓存在淘汰回调内再次写入不同键后，数量变成 2。同键重入时，删除后再清空仍多通知一次。修复后先更新字典和链表，再逐项通知。[Unity 复测](../../../Unity/.unity/audit/client/P3-02/baseline-unity-result.json)确认两种重入均只保留最后写入的值，清空时首项抛错仍通知全部 3 项。

[独立回归](../../../Unity/.unity/audit/client/P3-02/final.log)通过 21 项，记录 4 次预期异常。首次编译检查等待域重载超时，[编译复查](../../../Unity/.unity/audit/client/P3-02/compile.log)无错误。[资源交接模拟](../../../Unity/.unity/audit/client/P3-02/ownership-unity-result.json)中，旧项回调抛错后，新资源仍由缓存持有，清空时只释放一次。未验证真实纹理释放是否会抛错，失败的回调不自动重试。

### P3-03 · 事件快照延长引用

外层分发退出时在 `finally` 中清空复用列表，再复位分发标志。Unity 独立模块中，A、B 完全退订后、下一次广播前，订阅数均为 0，快照中的委托由[修复前的 2 个](../../../Unity/.unity/audit/client/P3-03/baseline.log)降至[修复后的 0 个](../../../Unity/.unity/audit/client/P3-03/final.log)，原列表容量保持 4。立即广播和队列分发的嵌套顺序均为 A、C、B，下一轮只有 A。首个回调抛错后，第二个仍执行。

首次编译检查等待域重载超时。[编辑器日志](../../../Unity/.unity/audit/client/P3-03/editor-check.log)确认程序集重载并记录探针主动触发的异常，[编译复查](../../../Unity/.unity/audit/client/P3-03/compile.log)通过。验证范围为快照对委托的引用，不据此推断窗口对象的实际回收时间。

### P3-04 · 启动反射与项目禁令冲突

已验收。[编码规范第 4 条](../../../.claude/rules/coding/coding-standards.md#L15) 限定了 HybridCLR 启动反射的适用范围。[LaunchProcess.cs:322](../../../Unity/Assets/Scripts/AOT/Launch/LaunchProcess.cs#L322) 调用固定入口并等待返回的 UniTask 符合规则。同一文件内通过反射注册业务模块仍违规。评审清单要求根据接收者类型区分普通委托和反射调用。

与[本地快照](../../../Unity/.unity/audit/client/P3-04/20261223-010248-334/)对比，三份源文档和两份生成文件各修改一行。同步检查、差异检查及三阶段评审通过。未修改运行时代码，未执行 Unity 编译或真机测试。

### P3-05-A · 超长文件拆分

分部拆分及追加清理均已验收。WinFlyItem 从 520 行拆为 396 和 137 行，RedDotDebugWindow 从 513 行拆为 237 和 290 行，WebModuleWindow.Reflection 从 531 行拆分并删除未使用的 UnityEngine 引用后为 396 行，PropertyAccess 分部 150 行。原脚本 GUID 不变。

[飞道具探针](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/fly.log)连续触发后池内图标从 50 降至 20，到达后恢复到 50，飞行中关闭也全部归还。[红点树](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/red.png)重入 Play 后仍可展开和折叠 15 个节点。[Web 面板](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/web.png)在追加清理后再次验证了[本地请求转入历史](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/cleanup-history.json)及[关闭录制](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/cleanup-closed.json)。首次检查等待域重载超时，编辑器日志确认重载后[编译复查通过](../../../Unity/.unity/audit/client/P3-05-A/20261223-013821/cleanup-recheck.log)。

### P3-05-B · 私有异步方法命名

2026-12-24 已验收。InvokeCore、ConfigLoader 和四个按钮回调均补齐 Async 后缀。对照工作区快照逐字节核实，仅改六处声明及六处引用。两个同名同步登录回调保留原名。

[编译检查](../../../Unity/.unity/audit/client/P3-05-B/20261224-003141-742/compile.log)通过。启动进入登录界面后，[配置探针](../../../Unity/.unity/audit/client/P3-05-B/20261224-003141-742/config.json)读到 6 条服务器配置及 24 条简体中文文本。[离屏按钮探针](../../../Unity/.unity/audit/client/P3-05-B/20261224-003141-742/buttons.json)验证登录和创建角色的空输入提示、背包防重入及无物品分支，未验证真实网络请求。

### P3-05-C · 动作优先级枚举命名

2026-12-24 已验收。六份源码中的公开枚举 ActionPriority 已迁移为 EActionPriority，原脚本与 .meta 同步改名，GUID 和五个枚举值不变。仓库外依赖旧类型的调用方需迁移并重新编译。

[编译检查](../../../Unity/.unity/audit/client/P3-05-C/20261224-005651-630/compile.log)确认零错误及域重载。[迁移前](../../../Unity/.unity/audit/client/P3-05-C/20261224-005651-630/before.txt)和[迁移后](../../../Unity/.unity/audit/client/P3-05-C/20261224-005651-630/after.txt)的独立调度探针输出逐字节一致。释放 WaitUI 后，Guide 立即持有槽位，下次分发收到 400，随后 ActivityPopup 获授权 100。重复申请、撤销等待及释放后重新申请均通过。未触发真实玩家引导。

### P3-05-D · 句柄适配器命名例外

2026-12-24 已验收。[编码规范](../../../.claude/rules/coding/coding-standards.md#L39) 仅对 HandleBaseExtensions.ToUniTask 的三个指定重载豁免 Async 后缀。保留取消令牌必传要求和两个编译期禁用重载。评审技能同步及三阶段评审通过。复核 P2-07-B 的[调用绑定](../../../Unity/.unity/audit/client/P2-07-B/calls.txt)及[36 个 CS0619 案例](../../../Unity/.unity/audit/client/P2-07-B/after-1797774707573960100/assembly.log)，本轮未改运行时代码或重新编译。

### V-02 · 登录中途切服（已验收）

原先在账号登录或拉取角色列表时切服，登录请求、列表请求、最终选服分别出现 A/B/B 和 A/A/B。[WinLogin.cs](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLogin.cs#L100) 在输入校验通过后同时禁用登录按钮与选服列表，失败后恢复。两次请求使用同一窗口令牌，旧请求不能解锁重开的窗口。

Unity 编译通过。使用本地 HTTP 回环分别在[登录等待期](../../../Unity/.unity/audit/client/V-02/20261224-224238-006/first.log)、[列表等待期](../../../Unity/.unity/audit/client/V-02/20261224-224238-006/second.log)尝试切服，结果与[不切服](../../../Unity/.unity/audit/client/V-02/20261224-224238-006/none.log)一致，均为 A/A/A，且每种场景只发一次登录和一次列表请求。[失败重试](../../../Unity/.unity/audit/client/V-02/20261224-224238-006/retry.log)中，A 服返回无效账号后可切 B 服并进入角色创建页。[隔离测试](../../../Unity/.unity/audit/client/V-02/20261224-224238-006/after.log)覆盖关窗重开、切语言及请求异常等 13 例，全部通过。

### V-03 · 手指引导节点中断后重启（已验收）

当前四棵行为树未发现自然重入路径。人工中断并立即重启同一节点时，五种模式都曾在无人点击时提前成功。三个手指引导节点现共用 [FingerGuidanceRun.cs](../../../Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/FingerGuidanceRun.cs)，每轮独立持有状态和取消源，旧结果不能改写新一轮状态。

[编译通过](../../../Unity/.unity/audit/client/V-03/20261224-231958-385/compile.log)。[场景节点](../../../Unity/.unity/audit/client/V-03/isolated/after-1798125880125975300/result.log)与[另外两个节点](../../../Unity/.unity/audit/client/V-03/extra/isolated/after-1798125880603766400/result.log)共 55 项隔离测试全部通过，包含原有 40 项及新增 15 项。Unity Play 五种模式均在重启后保持 Running，例如[界面引导第 546 帧](../../../Unity/.unity/audit/client/V-03/20261224-231958-385/20261224-232458-846/UI-restart-1.json)。探针通过 [CloseNow 触发真实窗口关闭回调](../../../Unity/.unity/audit/client/V-03/20261224-231958-385/20261224-232458-846/UI-complete.json)验证本轮完成后返回 Success，未模拟玩家点击。

### V-06 · 流水线项目路径（已验收）

[改前命令解析](../../../Unity/.unity/audit/client/V-06/1798126457530234100/result.json)显示，工作区名称含空格时日志路径被截断，从工程根解析请求会多出一层 `Unity/`。[Jenkinsfile](../../../Jenkinsfile#L113) 现在通过局部环境变量传入带引号的工程、请求和日志绝对路径。请求写入和归档继续使用工作区相对路径。

[路径回归](../../../Unity/.unity/audit/client/V-06/1798127530610967800/result.json)覆盖 Windows 和 Unix、普通和含空格工作区、无凭据和双凭据共 8 组，全部通过。[P2-13 兼容性回归](../../../Unity/.unity/audit/client/V-06/20261224-235043-274/final.log)通过 30 组，11 组有效输入保留原有字段和值，19 组无效输入在写入前被拒绝。验证仅使用本地 Groovy 模拟阶段和命令行参数解析，未在实际 Jenkins 代理上构建或发布。

### V-02 关联发现 · 登录跳转、创建重试与选角复用（已验收）

[登录页和创建页](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/LoginWindowTransition.cs)只在确认本轮目标窗口成功打开后关闭。目标资源缺失、同名窗口加载中或已打开时，保留原窗口和重试入口。已取得列表的创建页[只重试开窗](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/post-missing.log)，不再发送请求。

创建成功后复查失败，原先再次点击会发送第二次创建请求。[整改后](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/retry-refresh.log)仅重新查询列表。[创建响应无法解析](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/extra-unknown.log)时也只复查，持续无结果则提示重新登录确认。只有明确业务拒绝后允许重新提交。未验证真实服务端的跨会话去重。

[选角页复用测试](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/selection-after.log)中，列表从角色 101 换为 202 后，旧选择和详情均已清空，点击新行才选中 202。[Unity 编译](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/compile.log)零错误，[隔离测试](../../../Unity/.unity/audit/client/V-02-extra/20261225-004536-513/isolated.log)49 项和 18 轮 Unity Play 全部通过。使用回环服务和内存角色数据，未向真实服务器发送角色登录请求。

## 原始审计记录

审计于 2026-12-18 至 19 日进行。开始时 HEAD 为 `2cd5ef11`，复核时为 `e2127c96`。两者仅有五个项目规则和技能文件差异，客户端源码未变。范围按 R2，覆盖 A 至 O。未修改业务、工具、场景或配置，未提交。

## 结论和处理顺序

**建议在创建角色和账号隔离问题修复前，不开放真实账号创建。** 当前客户端把非 10000 账号的角色也提交给 10000。其次应阻止自动删除手写窗口，处理下载校验、断线等待和资源竞态。下文共 **32 组已确认行为或规范偏差**，其中 P0 一组、P1 十二组、P2 十四组、P3 五组，另列六组需要环境验证。分级表示可能影响，不代表线上发生概率。确认含可复验的静态条件分支，未把它们都算作运行时故障。

1. 先处理数据归属与不可逆影响。优先核对创建请求及历史归属记录，隔离跨账号缓存，保护手写窗口，校验证书和下载完整性。
2. 再处理可用性。把频道关闭、回调取消、语言重载、图片缓存和场景切换纳入回归。保留 A→B→A、响应倒序、切后台和空表用例。
3. 最后处理构建与维护成本。先让协议生成失败可靠传到编辑器，再逐项处理进程、灰度配置和规范偏差。

## 范围、架构与证据

Unity 内 Git 跟踪及非忽略 C# 共 1,491 个文件、257,803 行。Scripts 与 Editor 共 618 个，其中按目录初筛自主 523 个，另把 AutoGen/Tables/Extension 的三个扩展单列到 Game 复核，共 **526 个自主及扩展候选**。另有 93 个生成候选（含 HybridCLR），第三方 Assets 777 个、嵌入包 95 个。扩展目录归类不证明每个文件均为手写。统计行数含注释和空行。

对上述自主候选逐文件做规则及风险模式扫描，再精读关键分支并交独立验证者复核。红队从下载、存档、音效与场景补查遗漏。附录还包括客户端协议、生成工具、编辑器插件、构建脚本、程序集定义和补丁，合计 **784 个文件、128,060 行**。这表示文件级扫描覆盖，不等同于逐行人工证明或运行覆盖。第三方只看项目改动及接入，FairyGUI 和 StompyRobot 相对 122397b5，CLI 相对 a4a5ea417 并补脚本执行及测试，Luban 相对 17b9bbfea。基线前已带入的本地改动可能漏识别。未审第三方全部上游实现、引擎、二进制库、服务器内部及资源内容。服务端只对照角色契约，见 [创建](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerCreateHttpHandler.cs#L46) 和 [查询](../../../Server/FuFramework.Hotfix/Logic/Http/Player/ReqPlayerListHttpHandler.cs#L59)。

程序集引用为 Game → Framework → AOT → HybridCLRData，Game 也直接依赖 AOT。Unity.Editor 依赖 AOT 等程序集，当前自主程序集未见反向环。保留框架通过回调接入业务表的边界，例如 HotfixLauncher.cs:284 注入语言重载。SceneModule.Load.cs:81 捕获生命周期令牌、SoundModule.SoundAgent.cs:277-279 在 finally 清理资源，也是可复用做法。风险集中在回调跨越两次事务时的状态归属，以及多处直接读写单例。性能方面发现事件快照延长引用、重试重排和重复加载风险，未测帧耗、GC 或 GPU，不能据此量化性能。

按路径最近最多 50 条提交标题匹配 fix、fixes、fixed、修复、修正。Assets 11/50，Scripts 14/50，Editor 10/50，3rdPlugins 2/10。脚本与工具均有持续修复记录，本轮跨域发现与这一背景相符。提交比例不能换算缺陷率，也没有足够历史同口径审计可判定数量异常。

五条铁律中，启动反射和异步所有权有明确例外或偏差。自主运行时代码未确认新增原生 Task、Unity 协程或 LINQ 调用。Task 属性、GrayReleaseSelector.Select、普通 IEnumerable 迭代器不能仅凭关键字判违规。Editor 反射和开发探针按项目规则豁免。私有字段正则的 12 处命中均为方法，如 FuLinkedList.cs:270。项目已确认使用 Allman 风格，原有左大括号独立换行符合约定。工具侧另有 Tools/ProtoExport/MessageInfo.cs:36,175 的 _name、_members 和 ModeType.cs:3 的枚举命名，未计入 Unity 规范组。

## 验证记录

- Unity 2022.3.33f1c1，CLI 和 Bridge 均为 0.19.1，目标目录为本仓库 Unity。项目校验 `python .claude/sync-codex.py --check` 返回 OK。
- `python .claude/run-bash.py .claude/fu-unity-compile.sh` 退出 0，输出 `PASS: no compile errors (no code changes detected; nothing to reload).` 无源码改动，未触发全量重编或域重载。
- `Tools/UnityCli/unity-cli.exe tool call run_tests --json '{"testMode":"EditMode","includeDetails":true}'` 与 get_test_status，运行号 ceefcb3f-6e14-4d87-8e79-d9266742747c。25 通过、0 失败。AnimatorStateHandlerTests 5、ComponentHandlerTests 17、EditorStateResponseTests 3，全部属于 UnityCliBridge。未发现客户端业务测试程序集。
- 用 eval_csharp 的 statements 模式在编辑器内执行下列独立对象探针。成功探针退出 0、state 为 completed，包装器附带 CS0162 警告。异步局部函数探针被接口拒绝，改用单等待完成源复测。未进入 Play、改场景、连接游戏服务、执行发布、运行真机或故意触发崩溃。编辑器内执行的客户端逻辑与完整游戏运行覆盖分开计算。
- 脚本验证在 Git Bash 用导出的 dotnet 函数返回 37，标准输入接空设备，运行 Proto2CsExport_Client.sh 得 mock_failed_37 和 exit=0，未执行真实生成。

|探针|观测结果|
|---|---|
|新频道未连接即发 ReqBagInfo，销毁频道，再取消|Pending → Pending → Canceled，最终 OperationCanceledException|
|20ms 间隔，回调调用 PauseTimer，单次推进 90ms|4 次，日志确认首次暂停成功|
|TbLocalization 依次加载字节 01 01 41 01 42 和 00|行数 1 → 0|
|ELanguage 对 999 做 TryParse 和 IsDefined|True、False|
|对同一未完成的 AutoResetUniTaskCompletionSource 任务两次附加取消|首个得 1，第二个报 Already continuation registered|
|双向字典尝试加入空值并捕获异常|Count=0、旧键可查、重新加入失败|
|容量 1 的 LRU 在淘汰回调中再次 Put|Count=2|
|路径组合和 StreamingAssets 同前缀兄弟目录|/data/appfoo、data//foo、True、_backup/x|

<details><summary>展开查看可复用的编辑器探针语句，每段单独运行</summary>

```csharp
var d=new Hotfix.Framework.Core.FuBidirectionalDictionary<int,string>(); try{d.TryAdd(1,null);}catch(System.ArgumentNullException){} return $"{d.Count},{d.TryGetValueByKey(1,out var v)},{d.TryAdd(1,"ok")}";
```

```csharp
Hotfix.Framework.Core.FuLRUCache<int,int> c=null; c=new Hotfix.Framework.Core.FuLRUCache<int,int>(1,(k,v)=>c.Put(3,3)); c.Put(1,1); c.Put(2,2); return c.Count;
```

```csharp
return AOT.Framework.Core.Utility.UtilityAOT.Path.Combine("/data/app","foo")+" | "+AOT.Framework.Core.Utility.UtilityAOT.Path.IsStreamingAssetsPath(UnityEngine.Application.streamingAssetsPath+"_backup/x");
```

```csharp
var gate=Cysharp.Threading.Tasks.AutoResetUniTaskCompletionSource<int>.Create();
using(var cts = new System.Threading.CancellationTokenSource()){
var t=gate.Task;
var a=Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellation(t,cts.Token);
var b=Cysharp.Threading.Tasks.UniTaskExtensions.AttachExternalCancellation(t,cts.Token);
gate.TrySetResult(1);
var x=a.GetAwaiter().GetResult();
try{return x+"|"+b.GetAwaiter().GetResult();}catch(Exception e){return x+"|"+e.Message;}}
```

```csharp
var t=new Hotfix.Framework.Timer.TimerModule(); int n=0,id=0; id=t.StartIntervalTimer(0.02f,()=>{n++;t.PauseTimer(id);}); var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic; try{t.GetType().GetMethod("OnUpdate",flags).Invoke(t,new object[]{0.09f,0.09f}); return n;} finally{t.GetType().GetMethod("OnDispose",flags).Invoke(t,null);}
```

```csharp
var m=new Hotfix.Framework.Network.NetworkModule(); m.CreateChannel(); using(var cts=new System.Threading.CancellationTokenSource()){var r=m.CallAsync(new Hotfix.Game.Proto.ReqBagInfo(),cts.Token); var before=r.Status; m.DestroyChannel(); var after=r.Status; cts.Cancel(); var canceled=r.Status;try{r.GetAwaiter().GetResult();}catch(Exception e){return $"{before}|{after}|{canceled}|{e.GetType().Name}";}return "returned";}
```

```csharp
var buf=new Luban.ByteBuf(new byte[]{1,1,65,1,66}); var t=new Hotfix.Game.Config.TbLocalization(()=>Cysharp.Threading.Tasks.UniTask.FromResult(buf)); t.LoadAsync().GetAwaiter().GetResult(); var n=t.Count; buf=new Luban.ByteBuf(new byte[]{0}); t.LoadAsync().GetAwaiter().GetResult(); return n+"->"+t.Count;
```

```csharp
return Enum.TryParse<Hotfix.Framework.Config.ELanguage>("999",true,out var x)+"|"+Enum.IsDefined(typeof(Hotfix.Framework.Config.ELanguage),x);
```

</details>

## 已确认的行为与规范偏差

下列成本为初步估计。问题按影响分级，V 类另列待验证。

### P0-01　角色写入错误账号

首次查列表用登录返回的 ID，创建和复查固定走 10000。若登录 ID 为 10001，成功创建的记录仍归 10000。服务端 ReqPlayerCreateHttpHandler.cs:46 将请求 ID 写入 AccountId，ReqPlayerListHttpHandler.cs:59 用其过滤。未写入真实账号。

[WinLogin.cs:122-136](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLogin.cs#L122) · [WinPlayerCreate.cs:99-129](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerCreate.cs#L99)

建议与回归（成本中）　贯穿登录事务传递账号，由服务端校验归属。用两个隔离账号创建并交叉核对列表。

### P1-01　背包跨会话残留

单例对全量回包只做覆盖。A 有道具 7，登出后 B 返回空表，旧键仍在。请求报错也会开背包。未知键数量为零的推送反而创建条目。

[BagManager.cs:21-74](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L21) · [WinMain.cs:77-81](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Main/WinMain.cs#L77) · [GameSessionFlow.cs:97-124](../../../Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs#L97)

建议与回归（成本中）　登出清空，成功快照替换，失败不打开，回归空包、零数量和换号。

### P1-02　RPC 销毁后仍等待

实测未连接时 Send 只排队报错，随后登记等待。空 socket 令更新和关闭提前返回。DestroyChannel 后仍 Pending，无取消入口无法靠关闭解挂。

[NetworkModule.API.cs:32-67](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.API.cs#L32) · [NetworkChannelBase.API.cs:55-72](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.API.cs#L55) · [NetworkChannelBase.Send.cs:44-52](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Send.cs#L44) · [NetworkChannelBase.cs:163-179,198-241](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.cs#L163) · [RpcState.cs:109-124](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/State/RpcState.cs#L109)

建议与回归（成本中）　发包失败立即结束请求，关闭无条件回收等待表，复测未连、断线、取消。

### P1-03　下载证书回调恒真

三个请求入口都挂同一验证器，忽略证书内容。在执行该回调的平台，无法由它拒绝无效证书。未证明启动热更新使用此模块。

[UnityWebRequestDownloadAgentHelper.cs:14-17,74,87,102](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/Helper/UnityWebRequestDownloadAgentHelper.cs#L14)

建议与回归（成本低）　恢复平台校验，在隔离环境分别验证有效和不受信任证书。

### P1-04　断点续传可生成损坏文件

单起点发 bytes=3，未核对部分响应。旧 3 字节后追加完整 10 字节，两边长度都算成 13，仍替换正式文件。

[UnityWebRequestDownloadAgentHelper.cs:54-63,89](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/Helper/UnityWebRequestDownloadAgentHelper.cs#L54) · [DownloadAgent.cs:91,167-188,287-289,340-379](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/Agent/DownloadAgent.cs#L91)

建议与回归（成本中）　发 bytes=3-，校验 206 与区间，200 从零重写。对照原文件摘要。

### P1-05　实体挂接可成环

只防自挂。先挂 1 到 2，再挂 2 到 1，逻辑表成环。隐藏先递归子项再解绑，无法终止。未执行破坏性递归。

[EntityModule.Attach.cs:115-154](../../../Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Attach.cs#L115) · [EntityInfo.cs:67,96-99](../../../Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EntityInfo.cs#L67) · [EntityModule.Hide.cs:94-106](../../../Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Hide.cs#L94)

建议与回归（成本低）　写入前检查祖先链，测试二节点和三节点环被拒且原关系不变。

### P1-06　外图串到另一地址

同一控件请求 A 后改成 B。若 A 晚到，回填时读取当前 url，把 A 写进 B 缓存并设置画面。

[CustomLoader.cs:160-176,202-220](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/CustomLoader.cs#L160) · [GLoader.cs:95-97,497-499](../../../Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GLoader.cs#L95)

建议与回归（成本中）　捕获请求地址及代次，释放过期结果。强制倒序完成两次加载。

### P1-07　共享图片任务重复等待

同 URL 并发时两个调用对同一未完成的 async UniTask 附加取消。安装版 UniTaskExtensions.cs:311,318 分别 await，UniTaskCompletionSource.cs:291 拒绝第二个 continuation。已复现底层机制，未联网加载图片。

[CustomLoader.cs:251-260,281-294](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/CustomLoader.cs#L251)

建议与回归（成本中）　共享支持多等待的完成源，集中写一次缓存。测试双控件并发和取消其中一个。

### P1-08　语言切换丢失旧译文

表先清空再解析。实测一行表加载空表后剩零行，上层只回滚语言枚举。重选原语言还可能直接返回成功。

[TbLocalization.cs:39-52](../../../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Local/TbLocalization.cs#L39) · [TableManager.Localization.cs:77-87](../../../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Extension/TableManager.Localization.cs#L77) · [LocalizationModule.API.cs:82-127](../../../Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.API.cs#L82)

建议与回归（成本中）　在候选表校验通过后提交，回归空表、损坏和重试。

### P1-09　旧语言请求可覆盖新选择

切换 A 后切 B，A 已进入不接收切换令牌的重载。若 A 最后完成，可重写共享表、偏好及广播，取消检查晚于副作用。

[LocalizationModule.API.cs:88-145](../../../Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.API.cs#L88) · [LocalizationModule.cs:236-255](../../../Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.cs#L236) · [HotfixLauncher.cs:284,350-358](../../../Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs#L284)

建议与回归（成本中）　用事务代次保护提交，按 B 先完成、A 后完成验证表、偏好、广播一致。

### P1-10　发布清理会删除手写窗口

孤儿 WinX.Gen.cs 会连带删除 WinX.cs 和 meta。注释明确这是既定行为，Git 无法恢复未提交内容。未执行删除。

[GenWin.lua:167,184-191](../../../FairyGUIProject/plugins/CSharpCodeGen/Src/GenWin.lua#L167) · [CSharpCodeGen/Src/Tool.lua:185-189](../../../FairyGUIProject/plugins/CSharpCodeGen/Src/Tool.lua#L185)

建议与回归（成本低）　自动清理限生成文件，手写文件只列清单。用未跟踪窗口在临时副本验证。

### P1-11　协议生成失败仍报成功

非 Windows 客户端脚本后台启动生成器，未 wait，最后 echo。模拟退出 37 实得 0，编辑器据此报告成功。

[Proto2CsExport_Client.sh:7-12](../../../Protobuf/Proto2CsExport_Client.sh#L7) · [BatchRunner.cs:255-257](../../../Unity/Assets/Editor/FuFramework/Common/Misc/BatchRunner.cs#L255) · [ProtoImporter.cs:140-161](../../../Unity/Assets/Editor/FuFramework/Network/ProtoImporter.cs#L140)

建议与回归（成本低）　前台执行并传递退出码，以失败桩和成功桩验证。

### P1-12　Single 切场景后旧键残留

加载 A 后 Single 加载 B，YooAsset 3.0.5 ResourceManager.cs:597-615 自动释放 A，框架仍按字典判 A 已加载，阻止重入。

[SceneModule.Load.cs:73-85,173](../../../Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.Load.cs#L73) · [SceneModule.cs:167](../../../Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.cs#L167) · [SceneModule.Unload.cs:71-76](../../../Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.Unload.cs#L71)

建议与回归（成本中）　按卸载事件同步框架记录，回归 A→B→A。

### P2-01　顶号提示紧接着被关闭

打开提示后立即登出，首次等待前关闭全部已开和加载中窗口，提示也被覆盖。

[ReconnectManager.cs:127-128,193-197](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ReconnectManager.cs#L127) · [GameSessionFlow.cs:121-124](../../../Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs#L121) · [UIModule.Close.cs:161-194](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Close.cs#L161)

建议与回归（成本低）　登出后显示一次，验证慢加载也能确认。

### P2-02　RPC 超时依赖游戏时间

缩放时间逐帧截取整数毫秒，暂停时计时停滞，60 帧各 16.67ms 只累计 960ms。

[GameDriven.cs:81](../../../Unity/Assets/Scripts/Hotfix/Framework/Core/GameDriven.cs#L81) · [NetworkModule.cs:64-66](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.cs#L64) · [NetworkChannelBase.cs:179](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.cs#L179) · [RpcState.cs:136-141](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/State/RpcState.cs#L136)

建议与回归（成本低）　按单调时钟计算截止时间，验证暂停和高帧率。

### P2-03　定时器暂停当帧仍补触发

实测间隔 20ms，单次更新 90ms，第一次回调暂停仍总共触发 4 次。仅指补触发循环。

[IntervalTimer.cs:67-76](../../../Unity/Assets/Scripts/Hotfix/Framework/Timer/Sub/IntervalTimer.cs#L67) · [TimerModule.cs:248-255](../../../Unity/Assets/Scripts/Hotfix/Framework/Timer/TimerModule.cs#L248)

建议与回归（成本低）　每轮确认暂停和有效性，复测首回调暂停只执行一次。

### P2-04　音效手动暂停被解除

手动暂停后切后台再回来，系统恢复走相同 Resume 并清标记，手动暂停丢失。

[SoundModule.SoundAgent.cs:387-418,485-491](../../../Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.SoundAgent.cs#L387)

建议与回归（成本低）　区分系统与手动暂停，分别回归。

### P2-05　存档解析失败不再尝试备份

主档文件层通过便停止备份选择，随后 DTO 解析异常直接返回 Corrupt。范围限校验通过但内容不兼容或无效的主档。

[SaveFileStore.cs:68-88](../../../Unity/Assets/Scripts/Hotfix/Framework/Save/Storage/SaveFileStore.cs#L68) · [SaveService.cs:113-128](../../../Unity/Assets/Scripts/Hotfix/Framework/Save/Service/SaveService.cs#L113)

建议与回归（成本中）　明确版本迁移与备份策略，测试有效备份加不可解析主档，保留原件。

### P2-06　无效数字语言通过解析

实测 999 能解析但并未定义，随后可进入语言资源路径。

[LocalizationModule.cs:96-104,145-151](../../../Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.cs#L96) · [HotfixLauncher.cs:356-358](../../../Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs#L356)

建议与回归（成本低）　校验注册表并回退，验证非法数字和合法语言。

### P2-07　异步所有权缺口

背包请求和无参频道重载传 None，下载无调用方令牌，资源扩展令牌可省略。实际 AssetModule 调用已传令牌，后者仅为接口风险。

[BagManager.cs:65,84](../../../Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs#L65) · [NetworkChannelBase.API.cs:71-72](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.API.cs#L71) · [HandleBaseExtensions.cs:46](../../../Unity/Assets/Scripts/Hotfix/Framework/Asset/YooAsset.UniTask/HandleBaseExtensions.cs#L46) · [DownloadModule.API.cs:102-126](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.API.cs#L102)

建议与回归（成本中）　透传窗口或会话令牌，验证登出后旧响应不再提交。

### P2-08　路径段连接错误

判断上一段的开头。实测 /data/app 与 foo 得 /data/appfoo，data 与 /foo 得 data//foo。

[Utility.Path.cs:42-59](../../../Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Path.cs#L42)

建议与回归（成本低）　统一处理相邻段边界，回归根目录及 URI。

### P2-09　路径前缀误判

实测 StreamingAssets_backup/x 被识别为资源子路径，返回 _backup/x。复制目录也会阻止同前缀兄弟目录。

[Utility.Path.cs:101-115](../../../Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Path.cs#L101) · [Utility.File.cs:86-94](../../../Unity/Assets/Scripts/AOT/Framework/Utility/Utility.File.cs#L86)

建议与回归（成本低）　规范化后按目录边界判定，验证同级、子级及自身。

### P2-10　外部进程可能卡住编辑器

顺序读两条管道，子进程填满 stderr 时 stdout 可能永远不结束。清单读取在三秒超时前阻塞。

[BuildUploader.Upload.cs:171-181](../../../Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Upload.cs#L171) · [L10nKeysCleaner.cs:110-122](../../../Unity/Assets/Editor/FuFramework/Localization/L10nKeysCleaner.cs#L110) · [BuildManifest.cs:217-228](../../../Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildManifest.cs#L217)

建议与回归（成本中）　并发排空输出，给整个过程设截止时间，以大量 stderr 和无响应桩验证。

### P2-11　上传命令传参与日志

非 Windows 的 sh -c 后未把完整命令作为单参数。带参数命令可能被截断。模板展开值及输出原样记录，只有包含敏感值才有泄露风险。

[BuildUploader.Upload.cs:164-185](../../../Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Upload.cs#L164)

建议与回归（成本中）　显式分隔参数和脱敏，用带空格的假参数验证。

### P2-12　图集保存失败仍报告已保存

忽略 pcall 返回，最终按尝试保存的包数报成功。

[clean_duplicate.lua:322-332](../../../FairyGUIProject/plugins/AtlasOrganizer/src/clean_duplicate.lua#L322)

建议与回归（成本低）　逐包记录失败，用抛错保存桩验证。

### P2-13　Jenkins 请求参数缺口

JSON 直接插值，标签含双引号可破坏解析。选 gray 不传比例和白名单，默认 0 仍被接受。

[Jenkinsfile:47-65](../../../Jenkinsfile#L47) · [BuildRequest.cs:124-147](../../../Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRequest.cs#L124) · [BuildUploader.cs:241-246](../../../Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.cs#L241)

建议与回归（成本低）　使用 JSON 序列化，显式填写灰度参数，验证带引号标签及非零比例。

### P2-14　续传失败重排脱离调用方

错误文字匹配 416 后删除临时文件，另起 ID，原等待立即 false。未限制重排次数，重复同样错误可持续排队。

[DownloadModule.cs:254-276](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.cs#L254) · [DownloadModule.API.cs:102-126](../../../Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.API.cs#L102)

建议与回归（成本中）　保持同一调用链并限制一次从零重试，验证连续失败及取消。

### P3-01　双向字典异常后状态不一致

插入 null 值时逆表抛异常。实测 Count 为 0 但正表查得到且不能重加。当前注册用 typeof(T)，未发现业务传空。

[FuBidirectionalDictionary.cs:72-85](../../../Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuBidirectionalDictionary.cs#L72) · [MessageIdRegistry.cs:42](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/Register/MessageIdRegistry.cs#L42)

建议与回归（成本低）　先验证逆键，断言异常前后两表一致。

### P3-02　LRU 回调重入突破容量

实测容量 1，淘汰时回调再放键 3，外层放键 2 后 Count 为 2。当前图片释放回调未见主动重入。

[FuLRUCache.cs:151-163](../../../Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuLRUCache.cs#L151) · [CustomLoader.cs:105-110](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/CustomLoader.cs#L105)

建议与回归（成本低）　完成结构变更后通知，复测容量不变。

### P3-03　事件快照延长引用

外层分发结束仅复位标志，退订后快照仍保留最后一批处理器至下次分发。范围有界。

[EventModule.Dispatch.cs:205-219,235-238](../../../Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.Dispatch.cs#L205)

建议与回归（成本低）　在 finally 清空快照，验证嵌套分发和退订。

### P3-04　启动反射与项目禁令冲突

热更桥接反射调用 MainAsync。属于规则冲突，未证明运行失败。与 DeviceProbe 明文豁免范围不同。

[LaunchProcess.cs:313-322](../../../Unity/Assets/Scripts/AOT/Launch/LaunchProcess.cs#L313)

建议与回归（成本中）　明确启动边界或改用静态桥接，验证 IL2CPP 入口保留。

### P3-05　项目规范偏差

三个文件分别 520、513、531 行。一个手写枚举缺 E，11 个 UniTask 方法缺 Async。命名结果包含第三方适配惯例 ToUniTask。

[WinFlyItem.cs:501](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Common/WinFlyItem.cs#L501) · [RedDotDebugWindow.cs:501](../../../Unity/Assets/Editor/FuFramework/RedDot/RedDotDebugWindow.cs#L501) · [WebModuleWindow.Reflection.cs:501](../../../Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.Reflection.cs#L501) · [原 ActionPriority.cs:7，现 EActionPriority.cs:7](../../../Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/EActionPriority.cs#L7) · [HandleBaseExtensions.cs:46](../../../Unity/Assets/Scripts/Hotfix/Framework/Asset/YooAsset.UniTask/HandleBaseExtensions.cs#L46) · [CustomLoader.cs:251,281,303,344](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/CustomLoader.cs#L251) · [FuiEventRegister.cs:464](../../../Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/FuiEventRegister.cs#L464) · [CompBagItemInfo.cs:70](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompBagItemInfo.cs#L70) · [WinLogin.cs:95](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLogin.cs#L95) · [WinPlayerCreate.cs:91](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerCreate.cs#L91) · [WinMain.cs:77](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Main/WinMain.cs#L77) · [HotfixLauncher.cs:350](../../../Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs#L350)

建议与回归（成本低）　先核对扩展及生成绑定契约，再分部拆分或统一命名，编译并回归绑定。

## 待验证

### V-01　登录失败路径

未检查业务错误码和 PlayerInfo 就恢复推送并进主界面。尚未确认线上能否收到空对象。

[GameSessionFlow.cs:63-68](../../../Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs#L63) · [WinPlayerList.cs:101-117](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerList.cs#L101) · [WinMain.cs:68](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Main/WinMain.cs#L68) · [RpcState.MessageData.cs:62-64](../../../Unity/Assets/Scripts/Hotfix/Framework/Network/State/RpcState.MessageData.cs#L62)

建议与回归（成本低）　模拟错误码及空玩家，要求不进入主界面。

### V-02　登录中途切服

两次请求重新取地址，仅动态选服可能跨服，待查请求期间实际点击是否受遮罩阻断。

[WinLogin.cs:114-123,191-199](../../../Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLogin.cs#L114) · [ServerSelection.cs:163-173](../../../Unity/Assets/Scripts/Hotfix/Game/Network/ServerSelection.cs#L163)

建议与回归（成本低）　延迟登录回包后切服，核对两个请求的目标。

### V-03　引导节点重入

旧 await 读取重建后的字段，旧异常也能写 done。待查同一节点是否在旧任务结束前复用。

[OpenSceneFingerGuidanceAction.cs:83-86,111-128,157-162](../../../Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/OpenSceneFingerGuidanceAction.cs#L83)

建议与回归（成本中）　构造中断后立即重启，检查旧任务是否改变新状态。

### V-04　自然播完资源释放

回调依赖停止时 time 不小于 length，目标平台末帧读数未知。

[SoundModule.SoundAgent.cs:270-279](../../../Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.SoundAgent.cs#L270)

建议与回归（成本低）　播放一次短音，记录末两帧读数、回调及释放次数。

### V-05　卸载成功事件名称

YooAsset 释放后的 SceneHandle.SceneName 可能为空。待查 sceneUnloaded 和异步完成先后。

[SceneModule.Unload.cs:71-76](../../../Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.Unload.cs#L71)

建议与回归（成本低）　记录事件顺序和名称，必要时卸载前缓存。

### V-06　流水线项目路径

命令未显式指定工程且请求用相对路径，实际工作目录未验证。

[Jenkinsfile:48-49,76-89](../../../Jenkinsfile#L48) · [BuildRequest.cs:144-147](../../../Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRequest.cs#L144)

建议与回归（成本低）　在带空格的隔离工作区验证工程与请求绝对路径。

## 已排除及覆盖限制

- 首帧 immediate 暂停后执行有单独语义，TimerModule.cs:396-401 不作为补触发缺陷。Framework 范围最大文件 495 行，超过 500 行的是 Game 和 Editor。
- 未证实 LRU 现有调用会重入，未证实线上已出现账号数据损失，未发现可依据本轮材料量化的泄漏速率。下载证书结论限自有 Download 模块，不能套到 YooAsset 或所有网络请求。
- 扫描无法覆盖真实设备的 AOT 裁剪、资源包差异、平台证书接口、游戏帧时序及并发响应顺序。首轮建议用隔离账号、模拟失败响应和离线资源包补验，不在生产数据上复现。

## 逐文件记录

按文件名排序。行数取 splitlines。编号表示该文件在对应问题中提供证据，可能是调用方或反证。无编号表示本轮扫描未单列问题，不表示通过所有运行场景。重点表示另有关键分支或调用链阅读。生成和补丁范围以使用方式、模板或相对基线改动为主。末列为机械信号计数，只用于复查，订阅与退订使用加减赋值近似，不能用数量差判泄漏。

|分组|文件|行数|
|---|---:|---:|
|AOT|27|4019|
|Editor|114|27005|
|FGUI|34|8654|
|Framework|326|46917|
|Game|63|7845|
|工具|72|6579|
|构建|1|122|
|生成|93|9222|
|补丁|52|17548|
|资源|2|149|

|路径|行|覆盖|关联|await / 循环 / += / -= / 释放|
|---|---:|---|---|---|
|Config/gen-client-bin.bat|96|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Config/gen-client-bin.sh|88|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Config/sync_localization_yooasset_collectors.py|203|工具·扫描|未单列|0 / 0 / 2 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/main.lua|113|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/analyze_atlas.lua|227|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/clean_duplicate.lua|335|FGUI·重点|P2-12|0 / 0 / 0 / 0 / 1|
|FairyGUIProject/plugins/AtlasOrganizer/src/clean_empty_folders.lua|71|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/scan_duplicate.lua|61|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 1|
|FairyGUIProject/plugins/AtlasOrganizer/src/scan_large.lua|168|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/scan_merge.lua|105|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/scan_unused.lua|122|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/AtlasOrganizer/src/utils.lua|183|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/GenBinder.lua|223|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/GenCommon.lua|574|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/GenComp.lua|156|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/GenReady.lua|187|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/GenWin.lua|196|FGUI·重点|P1-10|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Src/Tool.lua|416|FGUI·重点|P1-10|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Template/CompGenTemplate.txt|173|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 6|
|FairyGUIProject/plugins/CSharpCodeGen/Template/CompTemplate.txt|40|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Template/CustomCompBindTemplate.txt|27|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Template/WinGenLauncherTemplate.txt|26|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Template/WinGenTemplate.txt|27|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/Template/WinTemplate.txt|65|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/CSharpCodeGen/main.lua|76|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/L10nKeyBind/common.lua|151|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/L10nKeyBind/main.lua|441|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/MCPBridge/main.lua|134|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/MCPBridge/src/command_handler.lua|3475|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/RedDotBind/common.lua|121|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/RedDotBind/main.lua|334|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/ResNameFormatter/ResNameFormatter.lua|79|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/ResNameFormatter/Tool.lua|11|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/ResNameFormatter/main.lua|21|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/RuleCheck/RuleCheck.lua|256|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/RuleCheck/Tool.lua|23|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|FairyGUIProject/plugins/RuleCheck/main.lua|37|FGUI·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Jenkinsfile|122|构建·重点|P2-13, V-06|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/Guide.proto|10|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/Inventory.proto|18|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/Language.proto|9|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/Player.proto|13|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/RedDot.proto|9|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/LocalData/Sound.proto|17|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/Network/Bag.proto|95|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/Network/Basic.proto|31|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/Network/Common.proto|30|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/Network/Inner_Basic.proto|3|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto/Network/User.proto|110|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto2CsExport-All.bat|56|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto2CsExport-LocalData.bat|40|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto2CsExport_Client.bat|4|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/Proto2CsExport_Client.sh|12|工具·重点|P1-11|0 / 0 / 0 / 0 / 0|
|Protobuf/gen-proto-registry.bat|21|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Protobuf/gen-proto-registry.py|848|工具·扫描|未单列|0 / 1 / 13 / 2 / 0|
|Protobuf/gen-proto-registry.sh|14|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/BuildSmoke/verify-release.ps1|150|工具·扫描|未单列|0 / 3 / 0 / 0 / 1|
|Tools/ChannelSdk/TestSdk/Generate-TestSdk.ps1|47|工具·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Tools/CleanL10nKeys/clean-l10n-keys-apply.bat|13|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/CleanL10nKeys/clean-l10n-keys-apply.sh|5|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/CleanL10nKeys/clean-l10n-keys-preview.bat|11|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/CleanL10nKeys/clean-l10n-keys-preview.sh|4|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/CleanL10nKeys/src/CleanL10nKeys.py|388|工具·扫描|未单列|0 / 0 / 1 / 0 / 0|
|Tools/FairyGuiCli/ArgParser.cs|109|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/Bridge/CommandQueue.cs|169|工具·扫描|未单列|0 / 1 / 1 / 0 / 0|
|Tools/FairyGuiCli/Bridge/Protocol.cs|45|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/CommandTimeouts.cs|30|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/Commands/CommandDispatcher.cs|78|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/Commands/EditorCommands.cs|402|工具·扫描|未单列|0 / 4 / 1 / 0 / 0|
|Tools/FairyGuiCli/Commands/InstancesCommand.cs|164|工具·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Tools/FairyGuiCli/Commands/PackageCommands.cs|265|工具·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Tools/FairyGuiCli/Commands/PublishCommands.cs|107|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/Commands/StatusCommand.cs|228|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/HelpTexts.cs|386|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/OutputWriter.cs|43|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/Platform/Windows/EditorWindow.cs|239|工具·扫描|未单列|0 / 2 / 1 / 0 / 0|
|Tools/FairyGuiCli/Platform/Windows/PngWriter.cs|144|工具·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Tools/FairyGuiCli/Platform/WindowsProcess.cs|14|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/Program.cs|63|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/FairyGuiCli/ProjectContext.cs|106|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/Xml/ComponentParser.cs|71|工具·扫描|未单列|0 / 3 / 2 / 0 / 0|
|Tools/FairyGuiCli/Xml/ComponentValidator.cs|54|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/Xml/ComponentXmlReader.cs|60|工具·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/FairyGuiCli/build.bat|57|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/build-luban.bat|9|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/build-luban.sh|5|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/CodeTarget/CsharpBeansCodeTarget.cs|36|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/CodeTarget/CsharpBinCodeTarget.cs|49|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/CodeTarget/CsharpEnumsCodeTarget.cs|26|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/CodeTarget/CsharpL10NKeyCodeTarget.cs|207|补丁·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/CodeTarget/CsharpLanguageRegistryCodeTarget.cs|256|补丁·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/PostProcess/LocalizationAotSplitPostProcess.cs|246|补丁·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/PostProcess/LocalizationSplitPostProcess.cs|341|补丁·扫描|未单列|0 / 8 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/TemplateExtensions/CsharpSimpleJsonTemplateExtension.cs|64|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/TemplateExtensions/CsharpTemplateExtension.cs|278|补丁·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-bean/bean.sbn|21|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-bin/bean.sbn|330|补丁·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-bin/table.sbn|295|补丁·扫描|未单列|3 / 8 / 0 / 0 / 6|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-bin/tables.sbn|105|补丁·扫描|未单列|1 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-dotnet-bin/bean.sbn|240|补丁·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-dotnet-bin/table.sbn|223|补丁·扫描|未单列|3 / 8 / 0 / 0 / 6|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-dotnet-bin/tables.sbn|92|补丁·扫描|未单列|1 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.CSharp/Templates/cs-language-registry/registry.sbn|119|补丁·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.Core/CodeTarget/CodeTargetBase.cs|254|补丁·扫描|未单列|0 / 9 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.Core/CodeTarget/CommonFileHeaders.cs|76|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.Core/Pipeline/DefaultPipeline.cs|188|补丁·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban.Schema.Builtin/FuFrameworkTableImporter.cs|385|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Tools/Luban/source/src/Luban/Program.cs|348|补丁·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Tools/ProtoExport/IProtoGenerateHelper.cs|26|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/LauncherOptions.cs|21|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/MessageHelper.cs|355|工具·扫描|未单列|0 / 10 / 0 / 0 / 0|
|Tools/ProtoExport/MessageIdsGenerator.cs|228|工具·扫描|未单列|0 / 11 / 0 / 0 / 0|
|Tools/ProtoExport/MessageInfo.cs|240|工具·扫描|未单列|0 / 0 / 1 / 0 / 0|
|Tools/ProtoExport/ModeAttribute.cs|11|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/ModeType.cs|14|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/Program.cs|38|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/ProtoBufMessageHandler.cs|44|工具·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Tools/ProtoExport/ProtoBuffUnityHelper.cs|113|工具·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/cross_mod_conflict/cross_a.proto|8|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/cross_mod_conflict/cross_b.proto|8|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/dto_annotated/dto_annotated.proto|8|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/dup_module/dup_a.proto|8|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/dup_module/dup_b.proto|8|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/duplicate_opcode/duplicate_opcode.proto|14|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/missing_opcode/missing_opcode.proto|7|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/optional_field/optional_field.proto|9|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/TestFixtures/valid_annotated/valid_annotated.proto|19|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/ProtoExport/Utility.cs|88|工具·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Tools/migrate_inituievent.py|119|工具·扫描|未单列|0 / 0 / 1 / 1 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/Core/Stage.cs|1820|补丁·扫描|未单列|0 / 36 / 1 / 1 / 24|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/CustomExt/ClickPathLogger.cs|36|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/CustomExt/GButton.L10n.cs|21|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/CustomExt/GLabel.L10n.cs|21|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/CustomExt/GObject.L10n.cs|255|补丁·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/CustomExt/GTextField.L10n.cs|21|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GButton.cs|657|补丁·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GComponent.cs|1726|补丁·扫描|未单列|0 / 40 / 9 / 4 / 9|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GLabel.cs|235|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GObject.cs|2190|补丁·扫描|未单列|0 / 4 / 9 / 2 / 4|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/GTextField.cs|438|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/UIObjectFactory.cs|213|补丁·扫描|未单列|0 / 0 / 0 / 0 / 3|
|Unity/Assets/3rdPlugins/FairyGUI/Scripts/UI/UIPackage.cs|1695|补丁·扫描|未单列|0 / 17 / 7 / 0 / 12|
|Unity/Assets/3rdPlugins/StompyRobot/SRDebugger/Scripts/Internal/Util.cs|233|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Bundles/Shader/UIBlurBackground.shader|135|资源·扫描|未单列|0 / 0 / 9 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Aot/BuildAotChecker.cs|154|Editor·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/BuildHashUtility.cs|28|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfig.Definitions.cs|406|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfig.PlatformDefinition.cs|138|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfig.Signing.cs|90|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfig.cs|330|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfigInspector.cs|26|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfigWindow.Channels.cs|447|Editor·扫描|未单列|0 / 9 / 1 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfigWindow.Platforms.cs|492|Editor·扫描|未单列|0 / 12 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Catalog/BuildBaseConfigWindow.cs|435|Editor·扫描|未单列|0 / 5 / 1 / 1 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Channel/BuildChannelIdentity.cs|230|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Channel/BuildChannelSdk.Validate.cs|105|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Channel/BuildChannelSdk.cs|457|Editor·扫描|未单列|0 / 6 / 1 / 1 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Channel/ChannelSdkModels.cs|75|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Config/BuildEnvironmentConfigWriter.cs|146|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Config/BuildModeConfig.cs|355|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Config/BuildModeConfigInspector.cs|26|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Config/BuildModeWindow.cs|393|Editor·扫描|未单列|0 / 4 / 1 / 1 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Encryption/ResourceEncryptors.cs|83|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/FuMenuPriority.Build.cs|19|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Hotfix/BuildHotfixHelper.cs|164|Editor·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildEntry.cs|244|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildManifest.cs|422|Editor·重点|P2-10|0 / 4 / 1 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRequest.cs|157|Editor·重点|P2-13, V-06|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRunner.ChannelSdk.cs|76|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRunner.Scope.cs|255|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRunner.Validate.cs|272|Editor·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildRunner.cs|411|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildState.cs|236|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Orders/BuildStateStore.cs|159|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.MiniGame.cs|149|Editor·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.Pending.cs|317|Editor·扫描|未单列|0 / 1 / 1 / 1 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.Player.cs|312|Editor·扫描|未单列|0 / 2 / 1 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.Requests.cs|225|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.Resource.cs|322|Editor·扫描|未单列|0 / 7 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.Symbols.cs|95|Editor·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/ProductHelper/BuildProductHelper.cs|228|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Gray.cs|111|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.PublishHistory.cs|141|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.RemoteConfig.cs|106|Editor·扫描|未单列|0 / 0 / 2 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Upload.cs|246|Editor·重点|P2-10, P2-11|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Verify.cs|74|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.Versions.cs|167|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Upload/BuildUploader.cs|429|Editor·重点|P2-13|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildEditorGui.cs|99|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.HotfixTools.cs|120|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.Persist.cs|253|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.Rollback.cs|151|Editor·扫描|未单列|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.Settings.cs|469|Editor·扫描|未单列|0 / 7 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.Summary.cs|73|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.Validate.cs|105|Editor·扫描|未单列|0 / 1 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Common/Build/Window/BuildWindow.cs|490|Editor·扫描|未单列|0 / 1 / 2 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Cropping/CroppingWindow.File.cs|338|Editor·扫描|未单列|0 / 4 / 1 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Cropping/CroppingWindow.Generate.cs|235|Editor·扫描|未单列|0 / 5 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Cropping/CroppingWindow.Search.cs|177|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Cropping/CroppingWindow.cs|306|Editor·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Common/Debug/DebugWindowBase.cs|347|Editor·扫描|未单列|0 / 1 / 1 / 1 / 0|
|Unity/Assets/Editor/FuFramework/Common/Debug/HotfixReflection.cs|261|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs|374|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/MiniGame/MiniGameDefineSymbolHelper.cs|100|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Misc/BatchRunner.cs|363|Editor·重点|P1-11|0 / 1 / 2 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Misc/DeleteGameData.cs|51|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Misc/ExeRunner.cs|318|Editor·扫描|未单列|0 / 1 / 2 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Misc/OpenFolder.cs|72|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/ProjectSettingEditor.cs|213|Editor·扫描|未单列|0 / 1 / 2 / 2 / 0|
|Unity/Assets/Editor/FuFramework/Common/Symbol/LogScriptingDefineSymbols.cs|225|Editor·扫描|未单列|0 / 5 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Symbol/NetworkLogScriptingDefineSymbols.cs|70|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Symbol/SRDebuggerDefineSymbols.cs|35|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Symbol/ScriptingDefineSymbols.cs|129|Editor·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Common/Toolbar/EditorToolbarExtension.cs|134|Editor·扫描|未单列|0 / 1 / 1 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Common/Toolbar/UnityEditorToolbar.cs|177|Editor·扫描|未单列|0 / 2 / 2 / 2 / 0|
|Unity/Assets/Editor/FuFramework/Common/UITextureAssetPostprocessor.cs|66|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigImporter.cs|94|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.DrawExport.cs|166|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.DrawField.cs|283|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.DrawRow.cs|219|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.DrawTable.cs|173|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.Reflection.cs|103|Editor·扫描|未单列|0 / 0 / 0 / 0 / 7|
|Unity/Assets/Editor/FuFramework/Config/ConfigModuleWindow.cs|163|Editor·扫描|未单列|0 / 2 / 2 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Event/EventModuleWindow.DrawBroadcast.cs|145|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Event/EventModuleWindow.DrawHandler.cs|265|Editor·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Event/EventModuleWindow.DrawQueue.cs|90|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Event/EventModuleWindow.Reflection.cs|193|Editor·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Editor/FuFramework/Event/EventModuleWindow.cs|337|Editor·扫描|未单列|0 / 3 / 0 / 0 / 2|
|Unity/Assets/Editor/FuFramework/Localization/L10nKeysCleaner.cs|142|Editor·重点|P2-10|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Localization/LocalizationModuleWindow.cs|375|Editor·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/ModuleSetting/GameSettingInspector.cs|172|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Network/NetworkHexViewWindow.cs|128|Editor·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Network/NetworkJsonViewWindow.cs|347|Editor·扫描|未单列|0 / 7 / 1 / 0 / 2|
|Unity/Assets/Editor/FuFramework/Network/NetworkModuleWindow.Draw.cs|434|Editor·扫描|未单列|0 / 4 / 1 / 0 / 2|
|Unity/Assets/Editor/FuFramework/Network/NetworkModuleWindow.Reflection.cs|174|Editor·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Network/NetworkModuleWindow.cs|398|Editor·扫描|未单列|0 / 4 / 0 / 0 / 3|
|Unity/Assets/Editor/FuFramework/Network/NetworkResendWindow.cs|121|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Network/NotifyRegistryGuard.cs|379|Editor·扫描|未单列|0 / 7 / 6 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Network/ProtoImporter.cs|179|Editor·重点|P1-11|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/ObjectPool/ObjectPoolModuleWindow.Draw.cs|251|Editor·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/ObjectPool/ObjectPoolModuleWindow.Reflection.cs|344|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/ObjectPool/ObjectPoolModuleWindow.cs|141|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/RedDot/RedDotDebugWindow.cs|513|Editor·重点|P3-05|0 / 8 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/ReferencePool/ReferencePoolModuleWindow.cs|433|Editor·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Save/SaveModuleWindow.Actions.cs|461|Editor·扫描|未单列|0 / 2 / 0 / 0 / 6|
|Unity/Assets/Editor/FuFramework/Save/SaveModuleWindow.Offline.cs|328|Editor·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Editor/FuFramework/Save/SaveModuleWindow.Reflection.cs|497|Editor·扫描|未单列|0 / 0 / 0 / 0 / 13|
|Unity/Assets/Editor/FuFramework/Save/SaveModuleWindow.Snapshot.cs|499|Editor·扫描|未单列|0 / 11 / 0 / 0 / 7|
|Unity/Assets/Editor/FuFramework/Save/SaveModuleWindow.cs|480|Editor·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Timer/TimerModuleWindow.Reflection.cs|251|Editor·扫描|未单列|0 / 1 / 0 / 0 / 3|
|Unity/Assets/Editor/FuFramework/Timer/TimerModuleWindow.cs|471|Editor·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.Draw.cs|340|Editor·扫描|未单列|0 / 2 / 1 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.DrawHistory.cs|299|Editor·扫描|未单列|0 / 4 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.DrawLive.cs|210|Editor·扫描|未单列|0 / 6 / 0 / 0 / 1|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.DrawManual.cs|161|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.Reflection.cs|531|Editor·重点|P3-05|0 / 3 / 0 / 0 / 2|
|Unity/Assets/Editor/FuFramework/Web/WebModuleWindow.cs|186|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Editor/Unity.Editor.asmdef|25|Editor·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/HybridCLRData/Generated/AOTGenericReferences.cs|1827|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/HybridCLRData/HybridCLRData.asmdef|14|资源·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/AOT.asmdef|23|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/EnvironmentConfig.cs|148|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Extension/TypeEx.cs|65|AOT·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Log/ELogLevel.cs|29|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Log/FuLogger.cs|142|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Log/LogColorEx.cs|141|AOT·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Application.cs|148|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Asset.Path.cs|225|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.File.WithBSA.cs|92|AOT·重点|未单列|1 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.File.cs|275|AOT·重点|P2-09|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Json.cs|74|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Path.cs|119|AOT·重点|P2-08, P2-09|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Scripts/AOT/Framework/Utility/Utility.Version.cs|38|AOT·重点|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/GameSetting.cs|330|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Encryption/ResourceDecryptors.cs|141|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Encryption/ResourceEncryption.cs|246|AOT·扫描|未单列|0 / 3 / 2 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/ILaunchView.cs|63|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/LaunchAssetHelper.cs|389|AOT·重点|未单列|3 / 0 / 1 / 0 / 4|
|Unity/Assets/Scripts/AOT/Launch/LaunchProcess.Retry.cs|280|AOT·重点|未单列|10 / 4 / 2 / 0 / 1|
|Unity/Assets/Scripts/AOT/Launch/LaunchProcess.cs|353|AOT·重点|P3-04|19 / 4 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/LaunchView.cs|182|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen/ELanguage.cs|38|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen/LaunchL10nKey.cs|92|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen/LaunchLanguageRegistry.cs|178|生成·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/Localization/LaunchLocalization.cs|179|AOT·扫描|未单列|0 / 1 / 0 / 0 / 4|
|Unity/Assets/Scripts/AOT/Launch/UI/WinLauncher.Gen.cs|84|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/UpdateConfig/GrayReleaseSelector.cs|102|AOT·重点|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/UpdateConfig/LaunchStableId.cs|36|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launch/UpdateConfig/RemoteUpdateConfig.cs|68|AOT·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/AOT/Launcher.cs|47|AOT·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/ActionPriority.cs|34|Framework·重点|P3-05|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/ActionSchedulerModule.cs|101|Framework·扫描|未单列|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/ActionScheduler/Event/ActionSlotGrantedEventArgs.cs|37|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/AssetLoadRegister.LoadKey.cs|61|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/AssetLoadRegister.cs|329|Framework·重点|未单列|10 / 3 / 0 / 0 / 9|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/AssetModule.API.cs|438|Framework·重点|未单列|8 / 1 / 2 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/AssetModule.InstantiateData.cs|47|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/AssetModule.cs|138|Framework·扫描|未单列|0 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Asset/YooAsset.UniTask/HandleBaseExtensions.cs|353|Framework·重点|P2-07, P3-05|0 / 0 / 5 / 5 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EEntityGroup.cs|32|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EGuideSaveType.cs|26|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EGuideTriggerType.cs|29|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EGuideType.cs|23|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ELanguage.cs|38|生成·重点|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ERedDotCleanStrategy.cs|23|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ERedDotDisplayMode.cs|26|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ERedDotKey.cs|62|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ERedDotLogicType.cs|23|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/ESoundGroup.cs|26|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EUILayer.cs|38|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/EUITweenType.cs|26|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/BaseDataTable.cs|271|Framework·重点|未单列|0 / 10 / 5 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Config/ConfigModule.API.cs|141|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Config/ConfigModule.cs|34|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Config/IDataTable.cs|145|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Async/CancellationBarrier.cs|140|Framework·扫描|未单列|1 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Async/CancellationTokenIssuer.cs|88|Framework·扫描|未单列|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuBidirectionalDictionary.cs|124|Framework·重点|P3-01|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuLRUCache.cs|210|Framework·重点|P3-02|0 / 1 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuLinkedList.cs|353|Framework·重点|未单列|0 / 1 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuLinkedListRange.cs|173|Framework·扫描|未单列|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/FuMultiDictionary.cs|235|Framework·扫描|未单列|0 / 2 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Core/DataStruct/TypeNamePair.cs|91|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/BinaryEx.cs|320|Framework·扫描|未单列|0 / 5 / 2 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/BufferEx.Convert.cs|128|Framework·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/BufferEx.Read.cs|298|Framework·扫描|未单列|0 / 0 / 13 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/BufferEx.Write.cs|268|Framework·扫描|未单列|0 / 0 / 12 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/BufferEx.cs|63|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/CollectionEx.cs|263|Framework·重点|未单列|0 / 7 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/FuGuardEx.cs|50|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/ObjectEx.cs|50|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/Common/StringEx.cs|352|Framework·扫描|未单列|0 / 7 / 2 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/UnityEngine/CameraEx.cs|70|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/UnityEngine/GameObjectEx.cs|255|Framework·扫描|未单列|0 / 4 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/UnityEngine/TransformEx.cs|266|Framework·扫描|未单列|0 / 1 / 9 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/UnityEngine/Vector2Ex.cs|26|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Extension/UnityEngine/Vector3Ex.cs|25|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/GameDriven.cs|254|Framework·重点|P2-02|2 / 1 / 1 / 1 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ModuleBase.cs|71|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ModuleManager.cs|298|Framework·重点|未单列|1 / 9 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Property/BindableProperty.cs|98|Framework·扫描|未单列|0 / 0 / 1 / 1 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ReferencePool/IReference.cs|16|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ReferencePool/ReferenceCollection.cs|216|Framework·扫描|未单列|0 / 3 / 3 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ReferencePool/ReferencePool.API.cs|123|Framework·扫描|未单列|0 / 1 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ReferencePool/ReferencePool.cs|60|Framework·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/ReferencePool/ReferencePoolInfo.cs|58|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Singleton/MonoSingleton.cs|118|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Singleton/Singleton.cs|17|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/ITaskAgent.cs|43|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/StartTaskStatus.cs|30|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/TaskBase.cs|62|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/TaskInfo.cs|91|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/TaskPool.Info.cs|123|Framework·扫描|未单列|0 / 8 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/TaskPool.cs|435|Framework·扫描|未单列|0 / 14 / 0 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Core/TaskPool/TaskStatus.cs|25|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.BitConverter.Float.cs|150|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.BitConverter.String.cs|302|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.BitConverter.cs|462|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Encryption.Aes.cs|152|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Encryption.Dsa.cs|198|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Encryption.Rsa.cs|301|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Encryption.Xor.cs|112|Framework·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Fui.cs|177|Framework·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Hash.Hash3.cs|117|Framework·扫描|未单列|0 / 1 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Hash.Md5.cs|90|Framework·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Hash.Sha1.cs|48|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Hash.Sha256.cs|39|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Hash.XxHash.cs|326|Framework·扫描|未单列|0 / 6 / 17 / 3 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.IdGenerator.cs|52|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Math.cs|355|Framework·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Net.cs|231|Framework·扫描|未单列|0 / 11 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Object.cs|23|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Random.cs|65|Framework·重点|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Time.AntiCheating.Ntp.cs|204|Framework·扫描|未单列|7 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Time.AntiCheating.TickCount.cs|130|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Time.AntiCheating.cs|409|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Time.Calendar.cs|468|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Time.cs|343|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Verifier.Crc32.cs|137|Framework·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Verifier.cs|160|Framework·扫描|未单列|0 / 3 / 0 / 1 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Core/Utility/Utility.Zip.cs|364|Framework·扫描|未单列|0 / 7 / 2 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/DeviceProbeExecutor.cs|260|Framework·扫描|未单列|0 / 4 / 1 / 1 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/DeviceProbeJson.cs|244|Framework·扫描|未单列|0 / 4 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/DeviceProbeServer.cs|353|Framework·扫描|未单列|6 / 2 / 2 / 1 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Agent/DownloadAgent.cs|411|Framework·重点|P1-04|0 / 0 / 4 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Agent/DownloadCounter.cs|163|Framework·扫描|未单列|0 / 4 / 3 / 1 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Agent/DownloadCounterNode.cs|48|Framework·扫描|未单列|0 / 0 / 2 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.API.cs|205|Framework·重点|P2-07, P2-14|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.Const.cs|47|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Download/DownloadModule.cs|290|Framework·重点|P2-14|2 / 3 / 4 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadAgentHelperCompleteEventArgs.cs|48|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadAgentHelperErrorEventArgs.cs|54|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadAgentHelperUpdateBytesEventArgs.cs|72|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadAgentHelperUpdateLengthEventArgs.cs|49|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadFailureEventArgs.cs|69|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadStartEventArgs.cs|69|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadSuccessEventArgs.cs|69|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Event/DownloadUpdateEventArgs.cs|69|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Helper/DownloadHandler.cs|79|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Helper/UnityWebRequestDownloadAgentHelper.cs|145|Framework·重点|P1-03, P1-04|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Task/DownloadData.cs|53|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Task/DownloadTask.cs|65|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Download/Task/DownloadTaskStatus.cs|30|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.API.cs|396|Framework·扫描|未单列|0 / 10 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Attach.cs|264|Framework·重点|P1-05|0 / 1 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Hide.cs|124|Framework·重点|P1-05|0 / 4 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Lifecycle.cs|194|Framework·重点|未单列|0 / 5 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.Show.cs|373|Framework·扫描|未单列|4 / 0 / 1 / 0 / 14|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/EntityModule.cs|90|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Event/HideEntityCompleteEventArgs.cs|63|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Event/ShowEntityFailureEventArgs.cs|83|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Event/ShowEntitySuccessEventArgs.cs|67|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Helper/EntityHelper.cs|70|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/IEntityConfigProvider.cs|14|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/IEntityGroupConfig.cs|36|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/AttachEntityInfo.cs|44|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EEntityStatus.cs|55|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/Entity.cs|269|Framework·重点|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EntityGroup.cs|328|Framework·重点|未单列|0 / 8 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EntityInfo.cs|113|Framework·重点|P1-05|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EntityLogic.cs|174|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/EntityObject.cs|75|Framework·扫描|未单列|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/ShowEntityInfo.cs|76|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Entity/Info/ShowEntityInfoEx.cs|44|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Event/Event/BaseEventArgs.cs|21|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Event/Event/GameEventArgs.cs|15|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.API.cs|144|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.Debug.cs|326|Framework·扫描|未单列|0 / 7 / 1 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.Dispatch.cs|242|Framework·重点|P3-03|0 / 6 / 0 / 0 / 9|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.Event.cs|43|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventModule.cs|134|Framework·重点|未单列|0 / 1 / 0 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Event/EventRegister.cs|240|Framework·扫描|未单列|0 / 6 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/FSM/Fsm.Data.cs|124|Framework·扫描|未单列|0 / 1 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/FSM/Fsm.State.cs|47|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/FSM/Fsm.cs|415|Framework·扫描|未单列|0 / 9 / 1 / 0 / 10|
|Unity/Assets/Scripts/Hotfix/Framework/FSM/FsmModule.cs|365|Framework·重点|未单列|0 / 6 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/FSM/FsmStateBase.cs|99|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuidanceTargetLostEventArgs.cs|29|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuideGroupAbortedEventArgs.cs|37|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuideGroupCompletedEventArgs.cs|37|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuideGroupStartedEventArgs.cs|37|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuideStepChangedEventArgs.cs|45|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/Event/GuideStepCompletedEventArgs.cs|45|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Const.cs|29|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Events.cs|77|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Idle.cs|68|Framework·扫描|未单列|0 / 0 / 2 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.InitialCheck.cs|139|Framework·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Interface.cs|81|Framework·扫描|未单列|0 / 0 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Queue.cs|89|Framework·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Save.cs|156|Framework·扫描|未单列|0 / 5 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Scheduling.cs|299|Framework·扫描|未单列|2 / 2 / 1 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.TriggerCounter.cs|62|Framework·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.TriggerFlush.cs|84|Framework·扫描|未单列|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.TriggerIndex.cs|151|Framework·扫描|未单列|0 / 9 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.Types.cs|36|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideModule.cs|199|Framework·扫描|未单列|0 / 0 / 0 / 0 / 23|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/GuideRunner.cs|125|Framework·扫描|未单列|1 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/IGuideConfigProvider.cs|33|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/IGuideGroupConfig.cs|51|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/IGuidePersistence.cs|27|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/IGuideStepConfig.cs|34|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Guide/IGuideTriggerConfig.cs|26|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/HotFix.Framework.asmdef|24|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Localization/ILocalizationPersistence.cs|32|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Localization/ILocalizationTable.cs|16|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Localization/LanguageChangeEventArgs.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.API.cs|155|Framework·重点|P1-08, P1-09|3 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Localization/LocalizationModule.cs|280|Framework·重点|P1-09, P2-06|3 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Model/BaseModel.cs|97|Framework·扫描|未单列|0 / 0 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Model/ModelModule.cs|90|Framework·扫描|未单列|0 / 1 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Attribute/MessageIdAttribute.cs|35|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Attribute/NotifyMessageHandlerAttribute.cs|73|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/INetworkChannel.cs|89|Framework·重点|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.API.cs|117|Framework·重点|P1-02, P2-07|2 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Connection.cs|241|Framework·扫描|未单列|1 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.HeartBeat.cs|78|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Receive.cs|114|Framework·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.Send.cs|173|Framework·重点|P1-02|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelBase.cs|308|Framework·重点|P1-02, P2-02|0 / 1 / 0 / 0 / 7|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/NetworkChannelHelper.cs|213|Framework·扫描|未单列|0 / 1 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/SystemTcpNetworkChannel.cs|465|Framework·重点|未单列|0 / 0 / 2 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Channel/WebSocketNetworkChannel.cs|335|Framework·扫描|未单列|1 / 1 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Debug/NetworkDebug.cs|448|Framework·扫描|未单列|0 / 3 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Debug/NetworkMessageRecord.cs|140|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Event/NetworkClosedEventArgs.cs|45|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Event/NetworkConnectedEventArgs.cs|38|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Event/NetworkErrorEventArgs.cs|63|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Event/NetworkMissHeartBeatEventArgs.cs|45|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Interface/IHeartBeatMessage.cs|9|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Interface/INotifyMessage.cs|9|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Interface/IRequestMessage.cs|17|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Interface/IResponseMessage.cs|15|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/MessageBase/IHeartBeatReqCreator.cs|28|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/MessageBase/MessageHttpObject.cs|58|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/MessageBase/MessageObject.cs|42|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Misc/ENetworkCloseReason.cs|22|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Misc/NetworkErrorCode.cs|55|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.API.cs|212|Framework·重点|P1-02|3 / 0 / 4 / 4 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.Const.cs|91|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.Debug.cs|65|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.Reconnect.cs|76|Framework·重点|未单列|2 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/NetworkModule.cs|129|Framework·重点|P2-02|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Register/IMessageRegistryProvider.cs|15|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Register/MessageIdRegistry.cs|83|Framework·重点|P3-01|0 / 1 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Register/NotifyMessageHandlerRegistry.cs|209|Framework·扫描|未单列|0 / 3 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Socket/INetworkSocket.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Socket/SystemNetSocket.cs|181|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Network/Socket/WebSocketNetSocket.cs|195|Framework·扫描|未单列|1 / 0 / 4 / 4 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/ConnectState.cs|24|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/HeartBeatState.cs|58|Framework·扫描|未单列|0 / 0 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/ReceiveState.cs|79|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/RpcState.MessageData.cs|89|Framework·重点|V-01|0 / 0 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/RpcState.cs|167|Framework·重点|P1-02, P2-02|1 / 3 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/Network/State/SendState.cs|47|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Base/ObjectBase.cs|180|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Base/ObjectPoolBase.cs|115|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Misc/DisposeObjectFilterCallback.cs|18|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Misc/ObjectInfo.cs|75|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/ObjectPoolModule.API.cs|242|Framework·扫描|未单列|0 / 5 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/ObjectPoolModule.Const.cs|34|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/ObjectPoolModule.cs|198|Framework·重点|未单列|0 / 4 / 1 / 1 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Pool/ObjectPool.Dispose.cs|370|Framework·扫描|未单列|0 / 7 / 0 / 1 / 8|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Pool/ObjectPool.Manage.cs|417|Framework·扫描|未单列|0 / 5 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Pool/ObjectPool.Select.cs|145|Framework·扫描|未单列|0 / 5 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/ObjectPool/Pool/ObjectPool.cs|351|Framework·扫描|未单列|0 / 4 / 1 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Framework/Procedure/ProcedureBase.cs|26|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Procedure/ProcedureModule.cs|167|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/IRedDotConfig.cs|41|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/IRedDotConfigProvider.cs|14|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/IRedDotPersistence.cs|24|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotChangedEventArgs.cs|34|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotKey.cs|72|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotModule.API.cs|282|Framework·扫描|未单列|0 / 6 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotModule.cs|492|Framework·重点|未单列|0 / 15 / 0 / 0 / 14|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotNode.cs|300|Framework·扫描|未单列|0 / 2 / 1 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/RedDot/RedDotState.cs|36|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Core/ELoadStatus.cs|29|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Core/SaveBinding.cs|150|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Core/SaveFileHeader.cs|114|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/SaveModule.API.cs|19|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/SaveModule.Const.cs|39|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/SaveModule.cs|125|Framework·扫描|未单列|1 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Serialization/ISaveSerializer.cs|26|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Serialization/ProtobufSaveSerializer.cs|45|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Service/SaveService.Async.cs|108|Framework·重点|未单列|2 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Service/SaveService.cs|361|Framework·重点|P2-05|1 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Save/Storage/SaveFileStore.cs|464|Framework·重点|P2-05|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/ActiveSceneChangedEventArgs.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/LoadSceneFailureEventArgs.cs|63|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/LoadSceneSuccessEventArgs.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/LoadSceneUpdateEventArgs.cs|54|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/UnloadSceneFailureEventArgs.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/Event/UnloadSceneSuccessEventArgs.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.Load.cs|182|Framework·重点|P1-12|1 / 0 / 2 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.Unload.cs|104|Framework·重点|P1-12, V-05|0 / 0 / 1 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Scene/SceneModule.cs|323|Framework·重点|P1-12|0 / 1 / 1 / 1 / 8|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/Event/PlaySoundFailureEventArgs.cs|73|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/Event/PlaySoundSuccessEventArgs.cs|53|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/ISoundConfigProvider.cs|14|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/ISoundGroupConfig.cs|36|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/ISoundPersistence.cs|50|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/Misc/EPlaySoundErrorCode.cs|35|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/Misc/SoundParams.cs|110|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/Misc/SoundParams3D.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.Const.cs|27|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.Lifecycle.cs|204|Framework·扫描|未单列|2 / 4 / 2 / 2 / 10|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.Play.cs|355|Framework·扫描|未单列|2 / 0 / 0 / 0 / 11|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.PlaySoundInfo.cs|106|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.SoundAgent.Fade.cs|121|Framework·扫描|未单列|4 / 1 / 1 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.SoundAgent.cs|495|Framework·重点|P2-04, V-04|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.SoundGroup.cs|395|Framework·扫描|未单列|0 / 11 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Sound/SoundModule.cs|327|Framework·扫描|未单列|0 / 9 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Base/TimerBase.cs|87|Framework·重点|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Debug/TimerInfo.cs|122|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Debug/TimerModule.Debug.cs|129|Framework·扫描|未单列|0 / 1 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Sub/CountdownTimer.cs|109|Framework·重点|未单列|0 / 0 / 0 / 1 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Sub/FrameTimer.cs|130|Framework·扫描|未单列|0 / 1 / 1 / 1 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/Sub/IntervalTimer.cs|129|Framework·重点|P2-03|0 / 1 / 1 / 1 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/TimerModule.cs|450|Framework·重点|P2-03|0 / 6 / 1 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/Timer/TimerRegister.cs|265|Framework·扫描|未单列|0 / 5 / 1 / 1 / 11|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Event/ChangeUIVisibleEventArgs.cs|64|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Event/CloseUICompleteEventArgs.cs|64|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Event/OpenUIFailureEventArgs.cs|64|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Event/OpenUISuccessEventArgs.cs|55|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/CustomLoader.cs|385|Framework·重点|P1-06, P1-07, P3-02, P3-05|8 / 0 / 0 / 0 / 12|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/FuiEventRegister.cs|487|Framework·重点|P3-05|1 / 6 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/FuiPkgManager.Ref.cs|108|Framework·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Fui/FuiPkgManager.cs|411|Framework·扫描|未单列|9 / 5 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Framework/UI/IUIConfig.cs|46|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/IUIConfigProvider.cs|16|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIGroup.cs|384|Framework·重点|未单列|0 / 10 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Blur.cs|490|Framework·扫描|未单列|5 / 2 / 1 / 0 / 9|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Close.cs|215|Framework·重点|P2-01|0 / 2 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Const.cs|56|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Get.cs|194|Framework·扫描|未单列|0 / 9 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.Open.cs|357|Framework·扫描|未单列|6 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.UIGroup.cs|104|Framework·扫描|未单列|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/UIModule.cs|333|Framework·重点|未单列|0 / 8 / 1 / 1 / 9|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Utility/BlurCaptureComp.cs|38|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Utility/GObjectSafeAreaExt.cs|59|Framework·扫描|未单列|0 / 0 / 1 / 2 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/Utility/SafeAreaHelper.cs|89|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/IWinLifecycleAware.cs|24|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinBase.EventRegister.cs|82|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinBase.Life.cs|364|Framework·重点|未单列|0 / 1 / 0 / 1 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinBase.TimerRegister.cs|127|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinBase.UIEventRegister.cs|183|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinBase.cs|236|Framework·重点|未单列|0 / 0 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinInfo.cs|54|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/UI/View/WinObject.cs|50|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Data/Base/WebDataBase.cs|93|Framework·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Data/Base/WebJsonDataBase.cs|53|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Data/WebJsonBytesData.cs|80|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Data/WebJsonStringData.cs|80|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Data/WebPbData.cs|70|Framework·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Debug/EWebRequestResult.cs|34|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Debug/EWebRequestState.cs|24|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Debug/WebLiveRequestInfo.cs|83|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Debug/WebLogEntry.cs|111|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Debug/WebModuleDebugInfo.cs|126|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Result/WebBufferResult.cs|33|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/Result/WebStringResult.cs|37|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.API.cs|336|Framework·扫描|未单列|1 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Const.cs|18|Framework·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Debug.Manual.cs|199|Framework·扫描|未单列|3 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Debug.State.cs|462|Framework·扫描|未单列|0 / 10 / 2 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Json.cs|129|Framework·重点|未单列|0 / 2 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.Pb.cs|140|Framework·重点|未单列|0 / 1 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Framework/Web/WebModule.cs|413|Framework·重点|未单列|0 / 3 / 1 / 0 / 10|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/MessageIds/MessageIds.gen.cs|56|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Network/MessageRegistry.gen.cs|120|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/Guide.cs|28|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/Inventory.cs|54|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/Language.cs|22|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/Player.cs|46|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/RedDot.cs|22|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/Sound.cs|48|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/Bag.cs|226|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/Basic.cs|47|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/Common.cs|90|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/Inner_Basic.cs|8|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/User.cs|310|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Extension/ExternalTypeUtil.cs|24|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Extension/L10nKey.cs|27|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Extension/TableManager.Localization.cs|90|Game·重点|P1-08|1 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EDialoguePosition.cs|23|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EItemSubType.cs|35|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EItemType.cs|32|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EItemUseType.cs|26|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EQuality.cs|32|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/EServerCategory.cs|29|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/GuideTrigger.cs|96|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Local/Localization.cs|81|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Local/TbLocalization.cs|68|生成·重点|P1-08|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/PropItem.cs|89|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Property.cs|138|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/TableManager.cs|189|生成·扫描|未单列|1 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/Achievement.cs|125|生成·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/Dialogue.cs|110|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/EntityGroup.cs|110|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/GlobalDefine.cs|89|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/GuideGroup.cs|131|生成·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/GuideStep.cs|110|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/Item.cs|153|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/LanguageDef.cs|124|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/RedDot.cs|117|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/Server.cs|124|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/Sound.cs|96|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/SoundGroup.cs|110|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbAchievement.cs|80|生成·扫描|未单列|1 / 2 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbDialogue.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbEntityGroup.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbGlobalDefine.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbGuideGroup.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbGuideStep.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbItem.cs|80|生成·扫描|未单列|1 / 2 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbLanguageDef.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbRedDot.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbServer.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbSound.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbSoundGroup.cs|69|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/TbUIConfig.cs|68|生成·扫描|未单列|1 / 1 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/Tables/UIConfig.cs|124|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/vec2.cs|83|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/vec3.cs|89|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate/vec4.cs|95|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/Comp/CompBagContent.Gen.cs|204|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/Comp/CompBagItem.Gen.cs|200|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/Comp/CompBagItemInfo.Gen.cs|208|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/Comp/CompGoodItem.Gen.cs|204|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/Comp/CompTypeItem.Gen.cs|198|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Bag/WinBag.Gen.cs|29|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Common/Comp/CompFlyItem.Gen.cs|173|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Common/Comp/CompRedDot.Gen.cs|175|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Common/WinFlyItem.Gen.cs|27|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Common/WinGlobalLoading.Gen.cs|27|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Common/WinReconnecting.Gen.cs|31|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/CustomCompBind.cs|59|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Guide/WinDialogue.Gen.cs|35|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Guide/WinGuidance.Gen.cs|29|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Guide/WinWaitSecondsMask.Gen.cs|27|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Loading/WinLoadingScene.Gen.cs|27|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Login/Comp/CompPlayerListItem.Gen.cs|179|生成·扫描|未单列|0 / 0 / 0 / 0 / 6|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Login/WinLogin.Gen.cs|39|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Login/WinLoginAnnouncement.Gen.cs|29|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Login/WinPlayerCreate.Gen.cs|35|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Login/WinPlayerList.Gen.cs|60|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Main/WinMain.Gen.cs|33|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/AutoGen/UI/Tips/WinDialogMessageBox.Gen.cs|64|生成·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/EntityConfigProvider.cs|78|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/GuideConfigProvider.cs|251|Game·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/LocalizationTableAdapter.cs|36|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/RedDotConfigProvider.cs|83|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/SoundConfigProvider.cs|78|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Config/UIConfigProvider.cs|95|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Events/BagChangedEventArgs.cs|23|Game·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/Events/FlyItemToTargetEventArgs.cs|78|Game·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Data/DialogueData.cs|31|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Data/GuidanceData.cs|178|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Guide/GuiPathFinder.cs|67|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/OpenFingerGuidanceAction.cs|216|Game·扫描|未单列|1 / 0 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/OpenSceneFingerGuidanceAction.cs|184|Game·重点|V-03|1 / 0 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/OpenUIFingerGuidanceAction.cs|184|Game·扫描|未单列|1 / 0 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/ShowDialogueAction.cs|157|Game·扫描|未单列|1 / 0 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/WaitForClickAction.cs|128|Game·扫描|未单列|0 / 0 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Game/Guide/Nodes/WaitSecondsAction.cs|153|Game·重点|未单列|1 / 0 / 0 / 0 / 4|
|Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/AccountManager.cs|13|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/BagManager.cs|124|Game·重点|P1-01, P2-07|2 / 3 / 0 / 1 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Manager_ToDelete/PlayerManager.cs|17|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Model/InventoryModel.cs|140|Game·重点|未单列|0 / 2 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/Model/PlayerModel.cs|139|Game·重点|未单列|0 / 0 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Network/GameApiUrl.cs|25|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Network/GameSessionFlow.cs|132|Game·重点|P1-01, P2-01, V-01|2 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Network/HeartBeatReqCreatorImpl.cs|29|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Network/ReconnectManager.cs|200|Game·重点|P2-01|6 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Network/ServerSelection.cs|258|Game·重点|V-02|0 / 3 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/Save/GuidePersistence.cs|137|Game·扫描|未单列|0 / 2 / 0 / 0 / 5|
|Unity/Assets/Scripts/Hotfix/Game/Save/LanguagePersistence.cs|122|Game·扫描|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/Save/RedDotPersistence.cs|114|Game·扫描|未单列|0 / 2 / 0 / 0 / 3|
|Unity/Assets/Scripts/Hotfix/Game/Save/SaveKeys.cs|39|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/Save/SoundPersistence.cs|220|Game·扫描|未单列|0 / 4 / 0 / 0 / 2|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompBagContent.cs|180|Game·重点|未单列|0 / 0 / 0 / 0 / 1|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompBagItem.cs|49|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompBagItemInfo.cs|84|Game·重点|P3-05|1 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompGoodItem.cs|66|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/Comp/CompTypeItem.cs|46|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Bag/WinBag.cs|74|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/Comp/CompFlyItem.cs|69|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/Comp/CompRedDot.cs|156|Game·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/FlyItem/FlyItemBezier.cs|38|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/FlyItem/FlyItemConst.cs|73|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/WinFlyItem.cs|520|Game·重点|P3-05|0 / 8 / 1 / 1 / 2|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/WinGlobalLoading.cs|66|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Common/WinReconnecting.cs|69|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Guide/WinDialogue.cs|264|Game·扫描|未单列|0 / 0 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Guide/WinGuidance.Hole.cs|246|Game·扫描|未单列|0 / 2 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Guide/WinGuidance.cs|465|Game·扫描|未单列|0 / 1 / 1 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Guide/WinWaitSecondsMask.cs|35|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Loading/WinLoadingScene.cs|66|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Login/Comp/CompPlayerListItem.cs|62|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLogin.cs|228|Game·重点|P0-01, P3-05, V-02|2 / 1 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinLoginAnnouncement.cs|66|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerCreate.cs|140|Game·重点|P0-01, P3-05|2 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Login/WinPlayerList.cs|219|Game·重点|V-01|3 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Main/WinMain.cs|86|Game·重点|P1-01, P3-05, V-01|2 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/Tips/WinDialogMessageBox.cs|123|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/Game/UI/UIHelper.cs|68|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/HotFix.Game.asmdef|25|Game·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Assets/Scripts/Hotfix/HotfixLauncher.cs|392|Game·重点|P1-09, P2-06, P3-05|10 / 0 / 0 / 0 / 4|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Core/BridgeCommandRouter.cs|320|补丁·扫描|未单列|4 / 2 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/DeviceScriptExecutionHandler.Client.cs|180|补丁·扫描|未单列|9 / 2 / 2 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/DeviceScriptExecutionHandler.cs|282|补丁·扫描|未单列|1 / 2 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/PackageManagerHandler.cs|513|补丁·扫描|未单列|0 / 8 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ProjectSettingsHandler.cs|795|补丁·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ScriptExecutionHandler.Compilation.cs|85|补丁·扫描|未单列|0 / 2 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ScriptExecutionHandler.Diagnostics.cs|118|补丁·扫描|未单列|0 / 3 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ScriptExecutionHandler.Injection.cs|219|补丁·扫描|未单列|0 / 6 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ScriptExecutionHandler.LogCapture.cs|188|补丁·扫描|未单列|0 / 1 / 1 / 1 / 2|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/ScriptExecutionHandler.cs|200|补丁·扫描|未单列|1 / 0 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Helpers/PlayModeCommandPolicy.cs|70|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Tests/AnimatorStateHandlerTests.cs|150|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Tests/ComponentHandlerTests.cs|457|补丁·扫描|未单列|0 / 1 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Tests/Helpers/EditorStateResponseTests.cs|55|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Tools/BuiltinToolNames.cs|148|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
|Unity/Packages/com.akiojin.unity-cli-bridge/Editor/UnityCliBridge.Editor.asmdef|28|补丁·扫描|未单列|0 / 0 / 0 / 0 / 0|
