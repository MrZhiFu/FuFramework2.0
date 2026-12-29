# FuFramework Admin 管理服务

第一次使用可先读 [GM 管理后台使用手册](../../Docs/Server/使用手册/GM管理后台/README.md)，了解如何重新打开本机后台、给 QA 分享区服、热更配置和排查故障。

管理站点位于 `Admin/Web`，由独立的 .NET 8 管理进程提供网页和同源 API。每个研发环境由一个单独的 Game 进程负责读写。玩家入口和管理入口分别部署，管理接口只应在受控网络中使用。

## 本机运行

在仓库根用 PowerShell 7.2 或以上版本操作。使用专用的开发 MongoDB。下面示例假设它正在本机 58169 端口运行，并且版本名未被使用过。

```powershell
./Tools/ServerOps/Build.ps1 -Version dev-001
./Tools/ServerOps/Start.ps1 -Version dev-001 -MongoPort 58169
```

启动脚本默认使用 `Unity/.unity/FuServerOps`。Windows 交互终端首次启动会打开独立窗口。出现 `Ready` 后也可运行 `./Tools/ServerOps/OpenAdmin.ps1` 手动打开。在「本机开发环境」为 `admin` 设置一次密码，随后可一键进入。添加 `-Install` 可安装桌面快捷方式并绑定 Unity 菜单。在“研发环境”新建一个环境并选择 dev-001。首次空闲编号对应 `DEV-001` 和区号 9001。端口 31000 到 31003 依次分配给 HTTP、TCP、WS 和 APM。同一网关的客户端都能从 `/directory` 查到 9001，开放后即可用游戏账号登录。

结束时用另一个 PowerShell 窗口在同一根目录执行 `./Tools/ServerOps/Stop.ps1`。管理服务退出前会关闭入口、通知 Game 回存并等待进程结束。重新启动会按上次持久化的运行状态恢复，已手动停止的环境保持停止。

## 独立部署

单独发布 `FuFramework.Admin.csproj` 会复制同级 Web 的静态资源至 `wwwroot`。部署目录之外另建状态目录与发行目录，采用绝对路径。只允许宿主账户和受信发布人员写入。管理配置、网关配置、运行目录和身份数据不能放入静态资源目录或版本库。

| 配置 | 用途 |
| --- | --- |
| `FU_ADMIN_CONFIG` | 管理配置 JSON 的绝对路径 |
| `FU_ADMIN_ROOT` | 私有状态目录，不能和发行目录重叠 |
| `ASPNETCORE_URLS` | 默认绑定 `http://127.0.0.1:28200`，远程管理须隔离网络、配置 TLS，并保持请求的同源协议与主机名 |
| `FU_ADMIN_SUPERVISED=1` | 仅在父进程重定向标准输入时启用，接到 `stop` 或 EOF 触发关闭 |

管理配置含 `gatewayConfig`、`artifacts`、`mongoUrl` 和 `portBase`。由 [Start.ps1](../../Tools/ServerOps/Start.ps1) 首次生成，开发启动脚本仅在回环运行，显式传入 `FU_ADMIN_LOCAL=1`。独立部署默认启用正式策略。请勿对公网直接开放后台。

### 首次初始化团队测试或正式生产环境

1. 分别创建私有的 `FU_ADMIN_ROOT` 空目录。只授予部署人员和宿主账号访问权限。将 `FU_ADMIN_CONFIG`、网关配置、发行目录和日志放在状态目录外。无需预置账号或密码。关闭 `FU_ADMIN_LOCAL`，在配置中显式设置 `production`。团队测试为 `false`，正式生产为 `true`。正式环境和非正式环境不能互用身份目录。
2. 在独立宿主配置单个可直接访问的 HTTPS 根地址，例如 `ASPNETCORE_URLS=https://admin.example.com:28200`，同时配置匹配的 Kestrel 证书，通过受保护的渠道提供私钥。首次运行 `dotnet FuFramework.Admin.dll --initialize`。普通启动不会为身份文件缺失的独立部署创建管理员。
3. 用宿主账号私下读取 `FU_ADMIN_ROOT/setup-link.json` 的 `url`，在受信浏览器中打开，切勿将链接复制到工单或共享日志。链接仅在签发进程中有效，10 分钟内限用一次，兑换后删除文件。临时 Cookie 仅允许提交首次设置，另有 10 分钟有效期。首次设置未完成时，如果链接已过期或浏览器关闭且无法恢复，请正常停止当前进程，再用相同参数重新生成链接。
4. 在「团队测试环境」设置管理员密码即可。若显示「正式生产环境」，还要按页面提示录入验证器密钥并验证动态码。通过后才将管理员及会话写入 `identity.json`。团队账号由管理员在「系统管理」中分配。正式环境新账号的验证器密钥只显示一次，请和密码分渠道交付。
5. 初始化完成后可直接使用。后续启动运行 `dotnet FuFramework.Admin.dll`，不要保留 `--initialize`。在已有身份或区服的目录重复初始化会被拒绝。建议配置第二位受信管理员以便恢复遗失的验证器。

### 正式生产密码与操作验证

生产环境单独启用，密码长度 12 至 128 位，无强制字符组合或定期改密。本机和团队测试的最短长度仍为 6 位，不查询外部密码库。

- 部署时允许后台通过 HTTPS 访问 `api.pwnedpasswords.com:443`。首次设置、创建账号、本人改密、管理员重置和账号密码及动态码验证通过的生产登录都会检查风险密码。本地先筛掉常见序列、简单重复片段与项目名组合。未命中时使用 [Pwned Passwords 范围查询](https://haveibeenpwned.com/API/v3#SearchingPwnedPasswordsByRange)，按协议只传完整密码 SHA-1 摘要的前 5 个十六进制字符，启用 `Add-Padding`，其余部分在本机匹配。第三方可见出口地址和查询前缀，不接收账号、密码、完整摘要或动态码。密码存储仍使用 ASP.NET Core Identity。
- 网络失败、超时、异常响应或无法解析时返回 HTTP 503。需要查询的新登录和密码写入暂停，已登录用户的普通操作不受查询服务故障影响。检查主机 DNS、TLS、代理和出站策略，恢复后使用新的动态码重试。不要在反向代理、请求追踪或访问日志中记录认证表单、Cookie、动态码请求头或范围查询路径。
- 升级前签发的生产会话失效。旧密码命中风险规则时，服务撤销该账号全部会话，重新签发仅限查看本人身份、改密或退出的会话。`GET /api/me` 返回 `mustChange=true`，完成改密后必须重新登录。其他管理员也可以重置该账号密码。
- 对完成初始化并已登录的用户，读取数据、注销、查询 Git 引用与历史、仅含 `roleId` 的玩家查询可直接执行。其他业务提交要求操作者再次验证。未提供动态码时接口返回 HTTP 428，业务尚未执行。网页保留原请求并展示目标，确认后在同一个提交中增加 `X-Fu-Verification` 请求头。每次验证只允许当前请求执行，权限和工单检查依然生效。登录及操作共用账号的动态码使用记录和失败限制。遇到 HTTP 403 先核对身份、权限和动态码，HTTP 429 则等待限流窗口结束。网络异常后先查审计与业务结果，不能自动重发写入。
- 例如向 `POST /api/environments/DEV-001/player` 只提交 `roleId` 可直接查询。带物品增量和工单号的变更须提供新的动态码。验证失败见 `account.verify`，强制改密见 `account.requireChange`。成功执行的操作按原有工单、目标账号或区服记录审计。

### 迁移和恢复

开发启动脚本首次导入旧配置 `accounts` 的账号名和角色，随后移除该字段。旧版本机管理员改名与冲突处理见[迁移说明](../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md#迁移旧版后台账号)。原来未设置密码的本机管理员须从授权入口完成首次设置，旧会话不可继续操作。

`identity.json` 含密码散列、验证器密钥、会话摘要和近期登录记录，须限制访问和保护备份。恢复时停止宿主，成套恢复受保护的 `config`、`state` 和对应部署产物，先在隔离网络中核对并撤销旧会话。不要复制研发环境的身份、玩家库或活动会话到正式环境。

### 身份接口

- `GET /api/auth/options` 返回 `mode`（`local`、`team`、`production`）、密码最小长度 `passwordMin` 与初始化状态。`POST /api/auth/local` 兑换启动器许可，独立宿主首次设置由 `POST /api/auth/initialize` 兑换一次性链接。未完成初始化时，只有持有临时 Cookie 的浏览器能向 `POST /api/auth/setup` 提交密码和后续动态码。完成后临时 Cookie 失效，服务端另发全新管理会话。设计参考 [OWASP 会话管理指南](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html)。

- `POST /api/auth/login` 提交 `name`、`password`。正式生产必须同时提交 `code`，会话最长 8 小时，不支持记住登录。其他环境可提交 `remember`，收到 `challenge` 时附上动态码重新提交。账号一分钟内连续失败五次后暂停校验。`POST /api/auth/local` 只消费本机启动器的一次性许可。`GET /api/me` 返回当前身份，`POST /api/auth/logout` 注销当前会话。
- 后台使用 `HttpOnly`、`SameSite=Strict`、路径 `/api/` 的 Cookie，HTTPS 时附加 `Secure`。同源 JSON POST 要求 `X-Fu-Request: admin`。网页附带 `X-Fu-Session` 公开编号，防止多标签页切换身份后借用新会话。每账号最多保留十个会话。详见[登录期限和授权示例](../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md#管理员和团队如何登录)。
- `GET /api/security/users`、`sessions`、`events` 对应账号、在线会话和登录记录。管理员可创建、编辑、重置密码、重新分配验证器及撤销会话。个人可修改密码、绑定验证器并撤销自身会话。角色使用内置权限，变更立即生效。
- 首次设置、新建账号、重置和修改密码共用服务端规则。本机开发和团队测试允许 6 至 128 位，支持六位纯数字或纯字母密码。正式生产要求 12 至 128 位。密码不能全为空白或与账号相同。未命中风险规则的现有密码无需重设。密码由 ASP.NET Core Identity 的 `PasswordHasher` 保存。验证器按 [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html) 使用 30 秒周期、六位数字和 SHA-1，允许相邻时间步，已接受的时间步不能再次登录。

| 角色 | 可见范围 | 权限 |
| --- | --- | --- |
| admin | 全部 | 账号管理、整服构建、查询、GM、部署、分享和维护 |
| developer、design、qa | 本人和受分享环境 | 可创建环境，自己环境可运维，受分享环境可查询和执行 GM |
| viewer | 本人和受分享环境 | 只读 |

「后台授权」使用已配置的账户名，只影响该环境的后台查看和 GM 操作。撤销授权不影响游戏选服和连接。托管区服固定为非默认，避免和手工配置的默认区冲突。

## 发布与回滚

- 发行目录按版本保存完整的 Game 发布包，包括 `FuFramework.Launcher.dll`、`hotfix/FuFramework.Hotfix.dll`、运行依赖和 Data。版本只能由 ASCII 字母、数字、点、短横线和下划线组成，首位为字母或数字，最多 64 个字符，禁止连续点、末尾点、链接和固定 `app_config.json`。
- 建议使用 [Build.ps1](../../Tools/ServerOps/Build.ps1) 发布。首次复制时若有 ServerOps 的 `manifest.json` 文件清单，会核对文件数和 SHA-256 摘要。无清单的本地完整包也可使用，来源信任依赖发行目录的写权限。网页可选择已发布版本，管理员还可以构建指定 Git 提交。网页不接受自定义命令、任意仓库 URL 或程序集上传。
- 每个版本首次部署后保留独立本地快照。版本号不可复用。热更会检查宿主程序集、运行依赖和 Data，确认 Game 返回的实际生效目录后才提交版本。重启时加载已确认的完整快照。宿主或读表结构变更须整包部署。纯数据变更使用独立配置热更。
- 整包部署会先把入口标记为维护，再请求旧进程回存。超过 30 秒不继续切换。新进程要通过携带环境独立凭证的 Game 探活，启动失败时尝试恢复原先运行的版本。回滚恢复上一程序及关联配置，数据库保持不变。涉及存档格式变化的版本须另行规划数据迁移和备份。

## 管理与排障

- `GET /health` 检查管理进程。登录后 `GET /api/environments` 查询环境状态，`GET /api/environments/DEV-001/logs` 查看最近 200 条运维事件。Game 原始日志仅留在私有发布目录下。
- `POST /api/environments/DEV-001/player` 的查询体可为 `{"roleId":"5067117831852347392"}`。角色编号始终使用十进制字符串。修改等级或头像需要 playerVersion，调整背包需要 bagVersion。发送时用字段 `version` 并附唯一 `operationId` 与原因 `reason`。超时先查当前状态，相同操作重试沿用原工单号。收到 409 后核对存档和工单。
- `instances.json` 记录环境、后台授权和 Game 内部管理凭证。托管路由以 `instanceId`、区号和内网端点确认归属。启动时自动迁移旧格式，保留手工区服。只有同一管理宿主可以写共享的网关配置。审计保存在 `audit.jsonl`，网页仅允许查看有权限的最近记录。受理和完成分别留痕，管理进程中断后须核验未完成记录。
- 当前为单机研发管理服务。最多分配 63 个实例编号，端口被占用时可用数量相应减少。操作在同一管理进程内串行提交。环境之间隔离数据库名称，共用 MongoDB 连接身份。需要数据库权限级隔离时应按信任范围分开部署并配置对应数据库账户。发行快照、热更目录、日志和审计需按现有备份与保留策略归档。

## 回归验证

在仓库根执行 `python Admin/Server/smoke.py`。脚本在 `Unity/.unity/server-e/admin/` 新建独立工作区，发布管理后端和临时 Kestrel 测试进程，覆盖嵌套字符串探活、角色长整数、权限、撤销后台授权、旧状态升级、区服默认值、产物异常、热更、回滚、停服及管理进程恢复。不连接 MongoDB。真实角色存档、网关和客户端仍需运行完整联调。

生产策略专项回归执行 `python -B Admin/Server/smoke_production.py`。需要 OpenSSL 和访问 Pwned Passwords 的网络，详见[测试说明](../../Docs/Server/测试与验收/服务器自动化测试说明.md#后台生产策略回归)。

## 研发服 Git 与配置接口

统一使用已登录会话提交同源 JSON POST。网页步骤见[运行手册](../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md#发版如何选择)。

| 路径 | 输入及权限 |
|---|---|
| `/api/source/refs`、`/api/source/fetch` | 非只读用户可列出分支及标签，或从固定的 origin 拉取。请求体为 `{}` |
| `/api/source/history` | `{"ref":"refs/remotes/origin/main"}` 获取最近 60 条提交 |
| `/api/source/build` | 管理员传 `ref` 和完整 `commit`，编译并发布游戏版本。构建和部署分别确认 |
| `/api/source/prepare` | 环境所有者或管理员传 `ref`、`commit`、`env`，例如 `DEV-001`。返回预览编号 `id`、变化的服务端表文件和客户端是否变化 |
| `/api/environments/DEV-001/config` | 环境所有者或管理员传预览 `id`。校验环境、时间、程序、配置版本及摘要后切换 |
| `/api/environments/DEV-001/configRollback` | 相同权限，传 `{}` 恢复上一份配置 |

`state/DEV-001/configs/` 保留生成的配置快照。`base` 表示当前程序自带数据。`state/client/` 只存放客户端导出，以内容摘要命名。`state/build-logs/` 存放程序构建失败时的宿主日志。构建与预览共用单个构建器，期间不锁住其他环境操作。预览和失败构建会占用磁盘，应按保留策略归档。清理前核对全部在用程序、配置和回滚引用。
