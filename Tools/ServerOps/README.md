# 本机开发服与版本发布

在仓库根用 PowerShell 7.2 以上版本执行，需 Git、Python 3.10 以上、.NET 8 SDK 和运行中的本地开发 MongoDB。脚本不安装、不启停数据库，也不读取正式库的连接串。默认只监听回环，不依赖 Docker。

## 第一次使用

1. 确认本机 27017 是专用开发库。使用其他端口时，首次启动追加 `-MongoPort 37017` 等实际端口。先在一个终端执行下面的命令并保持打开。

   ```powershell
   pwsh -NoProfile -File Tools/ServerOps/Start.ps1
   ```

2. Windows 交互式终端首次启动时，出现 `Ready` 后会自动打开「设置管理员密码」。为 `admin` 设置 6 至 128 位密码并确认，支持 6 位纯数字或纯字母，完成后自动进入工作台。后台方式、输出重定向或窗口已关闭时，可用 `pwsh -NoProfile -File Tools/ServerOps/OpenAdmin.ps1` 重新打开。另开 PowerShell 终端执行以下命令绑定研发服务并创建桌面快捷方式。使用自定义 `-Root` 时传入启动时的同一路径。

   ```powershell
   pwsh -NoProfile -File Tools/ServerOps/OpenAdmin.ps1 -Install
   ```

   双击桌面「FuFramework 管理后台」，或在 Unity 菜单点「FuFramework → 服务器 → 打开管理后台」。首次完成设置后，默认管理员 `admin` 可一键进入独立 Edge 窗口。升级前未设密码的管理员也会先看到初始化页。两个入口均使用系统自带的 Windows PowerShell 5.1，构建和服务脚本仍需 PowerShell 7.2 或更高版本。不安装快捷方式时运行 `OpenAdmin.ps1` 即可打开，默认使用已绑定的目录或 `Unity/.unity/FuServerOps`。切换绑定时显式传入 `-Root`。

   本机开发脚本只提供回环入口。在「系统管理」给同事建立个人账号，远程访问使用[独立部署的 HTTPS 管理服务](../../Admin/Server/README.md#独立部署)。旧版升级先正常停服并备份 `config` 与 `state`。当前凭证保存在受保护的 `state/identity.json`。详见[后台登录与授权](../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md#管理员和团队如何登录)。

3. 在后台创建环境，选工作台列出的游戏版本。等待运行就绪，核对[区服列表](http://127.0.0.1:28100/directory)中该区为 `open`。本机客户端使用 `http://127.0.0.1:28100`。连接同一网关可查询全部区服，进入游戏无需后台授权。端口 29150 用于网关 TCP，游戏环境从 31000 起每个占四个连续端口。
4. 另开一个终端执行下列命令。等到 `Supervisor stopped` 后再关闭数据库。停机先关闭网关，再等待游戏回存。

   ```powershell
   pwsh -NoProfile -File Tools/ServerOps/Stop.ps1
   ```

停机时，前台和 `Stop.ps1` 都应以退出码 0 结束。脚本会分别等候网关和管理后台退出。若管理后台报告回存超时或游戏异常退出，两个终端都会报错。例如 `Admin exited unexpectedly (code 1)` 表示本次关服未确认成功。保持 MongoDB 运行，核对 `state/DEV-001/` 等实例目录中的游戏日志和残留进程，确认回存后再重启或关闭数据库。

每次启动都有独立的会话编号，当前记录保存在根目录的 `ops.status.json`。只有本次请求匹配同一会话的 `stopped` 结果才会显示成功。根目录不存在、重复执行停机、托管进程意外中断均会返回非零退出码。若进程锁已释放，记录仍是 `running`，请按回存结果未知处理。

不指定 `-Version` 时每次按工作区生成新版本。复用已有管理服务和网关时，传入 Ready 行的完整版本名，例如 `-Version dev-042`。已有游戏环境按各自上次启用的版本恢复。需要第二套管理平台时，首次指定独立的 `-Root`、`-AdminPort`、`-HttpPort`、`-TcpPort` 和 `-PortBase`。以后构建、启动、停止都要用同一 Root，非默认 AdminPort 每次启动都要指定。其余端口从首次配置读取，冲突会拒绝启动。多名使用者通常只需同一后台内的多个个人环境。

默认根目录用于本地调试。重要环境使用仓库外受访问控制的持久目录，并同步备份 `config`、`state`、数据库及环境引用的版本。禁止在保留数据库时擅自删除实例状态或复用其他管理平台的目录。账号配置、研发网关的网络范围和 MongoDB 权限都需由宿主管理。脚本只检查本机 MongoDB 端口能连接，创建环境时由 Game 验证实际可用性。

## 打包、热更和回滚

```powershell
./Tools/ServerOps/Build.ps1 -Version dev-042 -ClientVersion win-res-120
./Tools/ServerOps/Start.ps1 -Version dev-042
# Another terminal
./Tools/ServerOps/Build.ps1 -Version dev-043 -GameOnly -ClientVersion win-res-120
```

- 构建先复制源码并运行离线测试，再发布到独立的暂存目录。校验通过才将 Game 移入 `artifacts/<版本>`，完整构建还包含 `releases/<版本>/gateway` 与 `releases/<版本>/admin`。不覆盖同名版本。暂存失败保留 `build-*` 供排查，确认对应构建已结束后方可清理。
- `-GameOnly` 只新增完整游戏包。刷新后台后，在目标环境选择新版执行热更或重新部署。只有热更模块变化时使用热更。框架、启动器或读表结构变化需整包重部署。只改数据可单独热更配置。回滚会切换程序版本，数据库不会自动还原。涉及存档变更时先验证迁移和备份。
- 两类包各有 `manifest.json`，记录版本、Git 提交、工作区修改标记、客户端资源版本备注、各配置及发布文件的 SHA-256。脚本直接采用 `Server/FuFramework.Config/Data` 内已生成的数据。改表要先按仓库流程执行 `python .claude/run-bash.py .claude/fu-unity-compile.sh --config`，确保两端来自同一批生成结果。`-ClientVersion` 仅供追溯，不构建或分发 Unity 资源，不校验客户端兼容性。
- 原单服仍可在发布副本设置 `DataBaseUrl`、`DataBaseName` 后运行 `quick_start-game.bat`。避免在可信产物目录直接启动，避免两个进程同时连接同一份角色存档。

## 从后台按分支或提交构建

使用新版 `Start.ps1` 启动。默认 Git 来源是本项目工作区，可在启动前将 `FU_SOURCE_REPO` 指向管理员维护的受信本地仓库。分支列表使用本地引用和 `origin` 的远端跟踪引用。拉取需要宿主可用的非交互式只读凭据。预先准备本项目的 `Tools/Luban/bin/Luban.dll`，首次可使用 `Tools/Luban/build-luban.bat ci`。

- 管理员选择指定提交构建时，后台调用 `Build.ps1 -GameOnly -Version <唯一版本> -GitReference refs/heads/main -Commit <完整提交>`。未指定 `-GitReference` 的 `-Commit` 仍校验当前工作区。常规工作区构建使用已生成的数据。
- `Source.py` 确认提交归属于所选引用，再用 `git archive` 导出到隔离目录。仅配置预览读取 Excel 与定义文件，使用宿主的 `luban.conf`、生成器和固定参数。整包构建另外读取提交中的服务器源码与工程，并执行编译和测试。两条路径都不切换现有开发目录。具体操作见[后台运行手册](../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md#发版如何选择)。
- 临时目录只隔离文件。构建项目可能运行 MSBuild 目标、测试和生成器，产物还会在部署后运行。只接入受信仓库，只编译已审核提交，使用权限受限的研发宿主账号。禁止连接不可信作者可写入的远端。需要隔离不可信构建时改用独立 CI 并导入已审核的包。
- 程序版本的 `schema.json` 包含两端生成代码摘要、服务端配置文件摘要和客户端包摘要。`client.json` 只包含客户端业务数据。旧发行包可继续启动，首次使用配置热更需先部署新版游戏。

## 受控 CI 和多机

CI 在固定提交的干净检出中使用预期的完整 40 位 Git SHA。只归档构建得到的 `artifacts` 和 `releases`，不要归档运行目录或凭据。将这两个目录通过受控渠道送到目标机的 `D:/drops/942`，然后在目标机导入。

```powershell
# CI
./Tools/ServerOps/Build.ps1 -Version ci-942 -Commit $env:GIT_COMMIT -Root D:/build/942 -ClientVersion android-82
# Target host
./Tools/ServerOps/Import.ps1 -SourceRoot D:/drops/942 -Version ci-942 -Commit $env:GIT_COMMIT -Root D:/FuDev
./Tools/ServerOps/Start.ps1 -Version ci-942 -Root D:/FuDev
```

只更新游戏服时构建和导入都加 `-GameOnly`，无需重启网关与后台。目标机从可信发布记录取得提交号。摘要能发现文件损坏，无法替代来源认证。只有可信构建账号可写入产物目录，网页不接受任意脚本或 DLL。

管理平台只托管本机进程。跨机静态分区可在 A 机独立运行 Gateway，在 B、C 两机分别运行 Game，并为两区分配独立库名和实例号。例见[网关配置](../../Server/FuFramework.Gateway/gateway.example.json)，把 zones 下 1001 的内部地址改为 `http://10.2.0.12:28081` 和 `tcp://10.2.0.12:29101`，1002 指向 `10.2.0.13` 的相应端口。Game 须监听对应专网地址，防火墙只允许网关及受信管理端访问。网关顶层地址必须是玩家可达的外部地址。公网接入要另外配置 HTTPS、WSS 与访问控制，禁止对外开放管理后台和内部端口。此例不提供集群调度或多网关凭证共享。

## 可选 Compose

[Compose](../../Server/docker-compose.yml) 保留单服默认目录 `Server/running`，MongoDB 只在容器网络中可用。运行前从受保护的环境注入 `MONGO_INITDB_ROOT_USERNAME`、`MONGO_INITDB_ROOT_PASSWORD`、`DataBaseUrl`。游戏连接串指向容器主机 `mongodb`，使用已配置权限的游戏库账号。若旧环境已占用默认目录，禁止让新项目指向该目录。

每个项目必须显式分配不同的 `FU_RUNTIME_DIR` 和宿主端口。示例在新目录启动一套带网关的本机测试环境。

```powershell
$env:FU_RUNTIME_DIR = './running/qa02'
$env:FU_GAME_HTTP_PORT = '38080'
$env:FU_GAME_TCP_PORT = '39100'
$env:FU_GAME_WS_PORT = '39110'
$env:FU_APM_PORT = '39090'
$env:FU_GATEWAY_HTTP_PORT = '38100'
$env:FU_GATEWAY_TCP_PORT = '39150'
$directory = New-Item -ItemType Directory -Path Server/running/qa02/gateway -ErrorAction Stop
$settings = Get-Content -Raw Tools/ServerOps/compose-gateway.example.json | ConvertFrom-Json
$settings.httpUrl = 'http://127.0.0.1:38100'
$settings.wsUrl = 'ws://127.0.0.1:38100/ws'
$settings.socketUrl = 'tcp://127.0.0.1:39150'
$settings | ConvertTo-Json -Depth 8 | Set-Content "$directory/gateway.json" -Encoding utf8NoBOM
docker compose -p qa02 -f Server/docker-compose.yml --profile gateway up --build -d
docker compose -p qa02 -f Server/docker-compose.yml --profile gateway down
```

容器内地址使用服务名和容器端口，改宿主映射时只调整顶层返回地址。宿主挂载目录须允许对应容器用户读写。Compose 示例保留本机 Game 调试端口，仅供隔离开发使用，不含 Admin，也不应直接用于公网。
