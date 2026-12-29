# Jenkins 接入指南

[客户端文档首页](../../README.md) · [使用手册](../../README.md#使用手册)

> 目标：在一台 Jenkins Agent 上跑通本项目的 Unity 构建、资源上传/发布与发布冒烟。
> 对应模板：仓库根 `Jenkinsfile`；构建入口：`FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine`。

## 0. 一页速查

```text
Jenkins Job（Pipeline from SCM，Script Path=Jenkinsfile）
  → 生成 BuildRequest JSON
  → Unity -batchmode（不传 -quit）
  → BuildRunner：prepare → channelSdk → aot → hotfix → resource → player → manifest → upload → publish
  → 产物 + Unity/Logs/{buildId}/state.json + manifest.json
  → Jenkins archiveArtifacts
```

首次接入至少准备：

1. Jenkins 安装 **Pipeline**、**Credentials Binding**、**Timestamps** 插件；
2. Agent 安装 Unity `2022.3.33f1c1`，设置 `UNITY_PATH`；
3. Android 构建设置 `JAVA_HOME`、`ANDROID_HOME`（见第 1 节）；
4. 创建资源/存档加密凭据（见第 3 节，启用对应加密时必需）；
5. 确认 `BuildBaseConfig.asset` 所选环境的 CDN、上传方式与目标。出安装包还要检查[网关根地址](../../../Server/使用手册/部署与接入/独立网关与GM管理后台.md)。`production` 和所有非开发包要求非回环 HTTPS，`ResOnly` 不改客户端入口。

## 1. 前置条件

### 1.1 Jenkins 插件

| 插件 | 用途 |
|---|---|
| Pipeline | 执行 `Jenkinsfile` |
| Credentials Binding | `withCredentials` 注入资源加密密钥 |
| Timestamps | 控制台每行带时间戳 |
| Git | 拉取仓库 |
| (可选) Workspace Cleanup | 控制工作区磁盘占用 |

### 1.2 Agent 环境

| 项 | 要求 |
|---|---|
| Unity | 必须是 `2022.3.33f1c1`（与工程 `ProjectVersion.txt` 一致） |
| `UNITY_PATH` | Unity 可执行文件绝对路径，例如 `D:\Program Files\2022.3.33f1c1\Editor\Unity.exe` |
| Unity License | Agent 上已激活（Personal/Pro 均可，需能 batchmode 启动） |
| `JAVA_HOME` | Unity AndroidPlayer 自带 JDK，例如 `...\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK` |
| `ANDROID_HOME` / `ANDROID_SDK_ROOT` | 例如 `...\Editor\Data\PlaybackEngines\AndroidPlayer\SDK` |
| 磁盘 | 预留足够空间放 `Library/`、`Builds/`、`Bundles/`、`HybridCLRData/` |
| Git LFS | 若仓库启用 LFS，Agent 必须安装并拉取 |

> 如果是 Windows 服务方式运行 Jenkins，环境变量要配在**服务账户**下（不是当前登录用户），否则 Unity 可能读不到 `JAVA_HOME`。
>
> `Detecting Android SDK` 卡住时，额外设置服务账户的 `SDKMANAGER_OPTS=-Dsun.net.client.defaultConnectTimeout=3000 -Dsun.net.client.defaultReadTimeout=5000`。

### 1.3 工程路径

Jenkins 工作区根目录下应有：

```text
Jenkinsfile
Unity/                 ← Unity 工程
Tools/                 ← 渠道 SDK、Keystore、本地 CDN 等
```

Unity 工程位于工作区根目录下的 `Unity/`。Jenkins 写入请求文件和归档产物时使用工作区相对路径。启动 Unity 时，流水线将工程目录、请求文件和日志文件的绝对路径分别放入构建阶段的局部环境变量 `FU_UNITY_PROJECT`、`FU_UNITY_REQUEST` 和 `FU_UNITY_LOG`。每个路径参数都用双引号包围，工作区名称可以包含空格。

## 2. 创建 Jenkins Job

1. **New Item → Pipeline**，名称例如 `FuFramework-Build`；
2. **Pipeline → Definition：Pipeline script from SCM**；
3. SCM 填仓库地址与凭据；
4. Branch：`main`（或你的发布分支）；
5. **Script Path**：`Jenkinsfile`；
6. 保存后先点一次 **Build with Parameters**，Jenkins 会读取 `parameters` 并生成参数表单。

## 3. 凭据配置

### 3.1 资源加密密钥（启用资源加密时必需）

路径：

```text
Manage Jenkins → Credentials → System → Global credentials → Add Credentials
```

| 字段 | 值 |
|---|---|
| Kind | **Secret text** |
| ID | `fu-resource-encryption-key`（或自定义，改 Job 参数 `RESOURCE_ENCRYPTION_CREDENTIAL_ID`） |
| Secret | 与本机 `FU_RESOURCE_ENCRYPTION_KEY` 相同的 Base64 32 字节值 |

本机取值：

```powershell
[Environment]::GetEnvironmentVariable('FU_RESOURCE_ENCRYPTION_KEY','User')
```

`Jenkinsfile` 通过 `withCredentials` 注入 `FU_RESOURCE_ENCRYPTION_KEY`，只在 Unity 构建子进程内可见，Jenkins 控制台会掩码。

- 未启用资源加密的 Job：把 `RESOURCE_ENCRYPTION_CREDENTIAL_ID` 留空；
- 未创建凭据但参数非空：Job 会在构建前报找不到凭据；
- 换密钥：更新 Jenkins 凭据 + 构建机环境变量，然后**重新出包并重新上传整套资源**。

### 3.2 存档加密密钥（启用存档加密时必需）

构建基础配置中勾选了平台的「是否对本地存档加密」时，需要 Secret text 凭据：

| 字段 | 值 |
|---|---|
| Kind | **Secret text** |
| ID | `fu-save-encryption-key`（或自定义，改 Job 参数 `SAVE_ENCRYPTION_CREDENTIAL_ID`） |
| Secret | 随机强密钥（与 `FU_SAVE_ENCRYPTION_KEY` 相同，不要与资源加密密钥复用） |

`Jenkinsfile` 通过 `withCredentials` 注入 `FU_SAVE_ENCRYPTION_KEY`。注意：

- 未启用存档加密的 Job：把 `SAVE_ENCRYPTION_CREDENTIAL_ID` 留空（默认就是空，不会注入）；
- 已启用但未填凭据：构建前校验会报 `平台 X 已启用存档加密，但环境变量 FU_SAVE_ENCRYPTION_KEY 未设置或为空`；
- 密钥随客户端下发（混淆级防护），启用后必须保持稳定；换密钥会导致旧存档无法解密。

### 3.3 Android 签名密码（Android 构建必需）

`BuildRunner` 从环境变量读取：

```text
FU_KEYSTORE_PASS
FU_KEYALIAS_PASS
```

两种做法：

1. 在 Jenkins Agent 的服务账户环境变量里设置（简单，但明文在机器上）；
2. 扩展 `Jenkinsfile`，用 `withCredentials` 注入（推荐，见附录 A）。

### 3.4 其他凭据

| 凭据 | 用途 |
|---|---|
| Git 凭据 | 拉取仓库 |
| Unity License | 若 Agent 尚未激活 Unity |
| CDN 上传凭据（ossutil/aws/rclone 等） | 外部命令上传模式；按工具自身方式配置在 Agent |

## 4. Job 参数说明

当前 `Jenkinsfile` 暴露的参数：

| 参数 | 对应 BuildRequest | 说明 |
|---|---|---|
| `PLATFORM` | `platform` | `Android` / `iOS` / `Windows` / `WebGL`；Jenkins 内部映射 `Windows → StandaloneWindows64` 给 `-buildTarget` |
| `SCOPE` | `scope` | `PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg` |
| `VARIANT` | `variant` | `dev` / `release` / 自定义模式 ID |
| `ENVIRONMENT` | `environmentId` | `test` / `pre` / `production` |
| `CHANNEL_ID` | `channelId` | 渠道编号，默认渠道为 `0` |
| `APP_VERSION` | `version` | 留空沿用 `PlayerSettings.bundleVersion` |
| `BUILD_NUMBER_LOCK` | `buildNumber` | `0` 表示沿用当前 versionCode；商店发版需显式给号 |
| `UPLOAD` | `upload` | 构建后上传资源 |
| `PUBLISH` | `publish` | 上传后切版本指针/灰度配置 |
| `PUBLISH_STATUS` | `publishStatus` | `release` 切主指针 / `gray` 只写灰度配置 / `disabled` 记录并禁止再次发布 |
| `GRAY_RATIO` | `grayRatio` | 灰度发布必填，整数 0–100 |
| `GRAY_SALT` | `graySalt` | 比例大于 0 时必填，不能全为空白 |
| `GRAY_WHITELIST` | `grayWhitelist` | 可选，设备 ID 用分号或逗号分隔 |
| `FIRST_PACKAGE_PARTIAL` | `firstPackagePartial` | 仅 `PkgAndRes`：部分首包 |
| `FIRST_PACKAGE_TAGS` | `firstPackageTags` | 分号分隔的收集组 tag，如 `core` |
| `RESOURCE_ENCRYPTION_CREDENTIAL_ID` | — | Jenkins Secret text ID（资源加密密钥）；留空则不注入 |
| `SAVE_ENCRYPTION_CREDENTIAL_ID` | — | Jenkins Secret text ID（存档加密密钥）；留空则不注入 |

请求通过 `JsonOutput.toJson` 序列化。标签等文本直接填写原文，无需手动转义引号或反斜杠。`CHANNEL_ID` 和 `BUILD_NUMBER_LOCK` 必须能转换为 32 位整数。参数校验失败时，流水线会在写入请求前提示字段名。

## 5. 管线行为

以 Windows 代理上的工作区 `D:\ci\Build Agents\Fu Framework` 和构建标签 `jenkins-fu-17` 为例，Jenkins 将请求写入 `Unity/Builds/Requests/jenkins-fu-17.json`。构建 Android 时，变量展开后的命令等效于以下批处理命令。

```bat
"%UNITY_PATH%" -batchmode -nographics ^
  -buildTarget Android ^
  -executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine ^
  -projectPath "D:/ci/Build Agents/Fu Framework/Unity" ^
  -buildRequest "D:/ci/Build Agents/Fu Framework/Unity/Builds/Requests/jenkins-fu-17.json" ^
  -logFile "D:/ci/Build Agents/Fu Framework/unity-build.log"
```

关键点：

- **不要加 `-quit`**：构建需要域重载后续跑；带 `-quit` 会在方法返回时杀掉 Unity，续跑不会发生。
- 第一次构建可能先应用变体宏并触发域重载，控制台会安静一段时间；续跑由 `BuildProductHelper.Pending` 完成。
- 结果以 `Unity/Logs/{buildId}/state.json` 和产物旁 `manifest.json` 为准；进程退出码 0/1。
- 构建失败时保留产物与 `state.json`，便于排查；不会自动删除半成品。

## 6. 产物与归档

产物路径：

```text
Unity/Builds/{Platform}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}.apk|.aab
Unity/Builds/{Platform}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}/   （Exe/目录产物）
Unity/Bundles/{BuildTarget}/{Package}/{资源版本}/                  （CDN 资源目录）
```

`Jenkinsfile` 的 `post.always` 归档：

```text
unity-build.log
Unity/Logs/**/state.json
Unity/Logs/**/manifest.json
Unity/Builds/**/manifest.json
```

建议在 Job 里额外配置保留策略（默认模板保留 30 次）。

## 7. 上传 / 发布 / 灰度

### 7.1 环境配置

构建机上的 `BuildBaseConfig.asset` 对应环境必须配置：

- `CdnRoot`：CDN 根地址，以 `/` 结尾；
- `BundleUploadMode`：`LocalDirectory` 或 `ExternalCommand`；
- `BundleUploadTarget`：本地目录或命令模板；
- 外部命令模式：Agent 上必须安装 ossutil/aws/rclone 等命令。

上传/发布由请求的 `UPLOAD` / `PUBLISH` 开关控制。`PkgOnly` 会删除资源目录，禁止上传/发布。

### 7.2 发布状态

| 状态 | 行为 |
|---|---|
| `release` | 先清空灰度配置，再切主指针 `DefaultPackage.version` |
| `gray` | 只写 `RemoteUpdateConfig.json` 的 `GrayResVersion/GrayRatio/GraySalt/GrayWhitelist`，不动主指针 |
| `disabled` | 只写 `versions.json` 状态并禁止该版本再次发布，不改线上入口 |

### 7.3 灰度参数

仅在勾选 `PUBLISH` 且 `PUBLISH_STATUS=gray` 时校验并写入三个灰度字段。其他情况会忽略表单残留的灰度参数。发布仍需勾选 `UPLOAD`。

比例留空会中止请求。显式填写 `0` 时，普通设备暂停灰度，白名单设备仍可进入。比例大于 0 时请在整个灰度周期内保持盐值不变，首尾空格也会参与分桶。操作示例见附录 B。

## 8. 发布冒烟

发布后运行：

```powershell
powershell -ExecutionPolicy Bypass -File Tools/BuildSmoke/verify-release.ps1 `
  -ConfigUrl "https://<CDN>/<平台>/RemoteUpdateConfig.json" `
  -AppVersion "1.0.0"
```

脚本会：

1. 读取 `RemoteUpdateConfig.json`；
2. 请求版本指针；
3. 下载清单并计算 CRC32，与 `.hash` 比对；
4. 若配置了灰度版本，同时校验灰度清单；
5. 校验独立备用地址（若配置）。

退出码 0 通过，非 0 失败。建议作为 Jenkins 的独立后置 Job 或 `post` 步骤。

## 9. 常见问题

| 现象 | 先查 |
|---|---|
| Job 找不到凭据 | Credentials Binding 插件是否安装；ID 是否与 `RESOURCE_ENCRYPTION_CREDENTIAL_ID` / `SAVE_ENCRYPTION_CREDENTIAL_ID` 一致 |
| 构建报 `环境变量 FU_RESOURCE_ENCRYPTION_KEY 未设置或为空` | Job 参数是否留空、凭据是否存在；Agent 服务账户是否能读到变量 |
| 构建报 `环境变量 FU_SAVE_ENCRYPTION_KEY 未设置或为空` | 平台是否勾选存档加密；`SAVE_ENCRYPTION_CREDENTIAL_ID` 是否填写且凭据存在 |
| 构建卡在 `Detecting Android SDK` | Agent 是否设置 `JAVA_HOME`/`ANDROID_HOME`；`SDKMANAGER_OPTS` 超时设置 |
| Unity 启动即退出/只跑了 prepare | 是否误加了 `-quit`；去掉后重试 |
| 构建成功但没有产物 | 检查 `state.json` 的 `player`/`manifest` 步骤；`Builds` 路径是否被清理 |
| 上传失败：未配置上传方式/目标 | 检查环境的 `BundleUploadMode` / `BundleUploadTarget` |
| 灰度发布后没人命中 | 检查 `GRAY_RATIO` 是否 >0、`GRAY_SALT` 是否填写、白名单/比例是否符合预期 |
| 老客户端灰度后启动失败 | 灰度版本必须与正式版本在同一个 `v{主.次}` 目录；确认清单/资源已上传 |
| 发布冒烟报哈希不一致 | 清单与 `.hash` 不匹配；重新上传完整资源目录，不要只覆盖部分文件 |

## 10. 首次接入检查清单

- [ ] Agent Unity 版本 `2022.3.33f1c1`
- [ ] `UNITY_PATH` 指向 Unity.exe
- [ ] `JAVA_HOME` / `ANDROID_HOME` 对 Jenkins 服务账户可见
- [ ] Credentials Binding 插件已安装
- [ ] 资源加密 / 存档加密 Secret text 已创建（启用对应加密时）
- [ ] Android 签名密码环境变量或凭据已配置
- [ ] `BuildBaseConfig.asset` 的环境 CDN/上传方式/目标已配置
- [ ] Jenkinsfile 的 `PLATFORM=Windows` 能正确映射为 `StandaloneWindows64`
- [ ] 首次构建后确认 `state.json` 为 `succeeded`、`manifest.json` 已归档
- [ ] 发布后跑一次 `verify-release.ps1`

## 附录 A：签名密码用 withCredentials 注入

如果不想把签名密码放在 Agent 机器环境变量里，在 `Jenkinsfile` 的 `stage('Unity 构建')` 中扩展：

```groovy
def credentials = []
def encId = params.RESOURCE_ENCRYPTION_CREDENTIAL_ID?.trim()
if (encId) {
    credentials << string(credentialsId: encId, variable: 'FU_RESOURCE_ENCRYPTION_KEY')
}
if (params.PLATFORM == 'Android') {
    credentials << string(credentialsId: 'fu-keystore-pass', variable: 'FU_KEYSTORE_PASS')
    credentials << string(credentialsId: 'fu-keyalias-pass', variable: 'FU_KEYALIAS_PASS')
}

if (credentials) {
    withCredentials(credentials) { runUnity() }
} else {
    runUnity()
}
```

对应创建两个 Secret text 凭据：

- `fu-keystore-pass` → `FU_KEYSTORE_PASS`
- `fu-keyalias-pass` → `FU_KEYALIAS_PASS`

## 附录 B：灰度发布示例

勾选 `UPLOAD` 和 `PUBLISH`，选择 `PUBLISH_STATUS=gray`。灰度版本须与正式版本位于同一 `v{主.次}` 目录。

| 目标 | GRAY_RATIO | GRAY_SALT | GRAY_WHITELIST |
|---|---|---|---|
| 只允许两台测试设备 | `0` | 留空 | `DevA;DevB` |
| 白名单优先，其余设备按 10% 分流 | `10` | `release-01` | `DevA;DevB` |
| 暂停所有设备的灰度 | `0` | 留空 | 清空 |

转正时选择 `PUBLISH_STATUS=release` 发布同一版本。

## 附录 C：参考文档

- `Unity/Assets/Editor/FuFramework/Common/Build/README.md`（构建工具与发布参数）
- [上传与发布](../../技术教程/构建打包工具链/10-上传与发布.md)
- `.claude/memory/traps-build.md`（构建/渠道/上传排障）
