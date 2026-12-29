# FuFramework 构建工具（Common/Build）

## 1. 简介

一句话：**把「选平台 / 渠道 / 环境 → 编译热更 → 打资源包 → 出 APK」串成一条可重复的链路。**

本目录是 Unity **编辑器专用**（`Unity.Editor` 程序集）的构建工具，不参与运行时。日常出包、CI 出包、渠道包、EmptyPkg 空包都由这里驱动。

## 2. 特性

- **两种入口**：单窗口构建（日常）与 JSON 构建请求（CI / 自动化）。
- **平台 × 模式**：Android / iOS / Windows / WebGL；Debug / Release 两套构建模式配置。
- **范围可选**：PkgOnly（只出包）、PkgAndRes（包 + 资源）、ResOnly（只出资源）、EmptyPkg（空包，资源从 CDN 拉）。PkgAndRes 还可选**首包内容**：全量（默认）/ 按标签部分（`firstPackagePartial=true` + `firstPackageTags`，只内置命中 tag 的 bundle，其余走 CDN 热更）。运行模式：PkgAndRes 注入 `BUILD_SCOPE_PKG_AND_RES` → 设备 `HostPlayMode`（内置基线 + CDN 差量热更）；EmptyPkg 注入 `BUILD_SCOPE_EMPTY_PKG` → `HostPlayMode`；PkgOnly 无宏 → `OfflinePlayMode`。HostPlay 启动先请求 `RemoteUpdateConfig.json`，断网会弹重试/退出，纯离线只能用 PkgOnly。
- **渠道支持**：包名 / 应用名 / 图标 / 签名、渠道 SDK 注入与回滚、SDK 哈希锁定。
- **热更链**：编译热更 DLL → 复制 AOT 元数据 → 重建资源包 → Player；AOT 补充元数据缺失或比当前代码旧时，构建前自动执行 `HybridCLR/Generate/All` 重新生成。
- **上传 / 发布 / 回滚**：资源目录上传到环境配置的目标（本地目录或外部命令）；发布 = 更新线上版本号（`DefaultPackage.version`），同时按环境配置生成并上传 `RemoteUpdateConfig.json`（强制更新 / 显示更新提示 / 公告 / App 下载地址 / 独立备用地址）；可按本地历史资源版本回滚。回滚面板只列**上传成功过**的版本（`ListUploadedVersions` 读 `Unity/Logs/*/state.json` 中 `upload` 步骤 = done），未勾上传的本地构建不会出现；CLI 回滚同样校验上传记录。
- **发布治理**：本地目录模式上传后**回读校验**（文件数量、长度、清单/哈希 SHA-256）；发布先写 `versions.json` 再切指针，记录与线上保持一致；发布记录带状态 `release / gray / disabled`；外部命令模式可配置发布后 CDN 清理命令。
- **灰度发布**：`release` 切主指针；`gray` **只写 `RemoteUpdateConfig` 的 `GrayResVersion / GrayRatio / GraySalt / GrayWhitelist`，不动主指针**；`disabled` 只记录。客户端白名单优先、否则按稳定 Hash 落桶；比例 0 对普通设备急停（白名单测试设备仍可进入灰度），转正 = 用 `release` 发布同版本。灰度只对会请求 `RemoteUpdateConfig` 的资源模式（PkgAndRes / EmptyPkg / WebPlay）生效。
- **资源加密**：可按平台开启 YooAsset 资源包与清单加密；密钥值放在构建机/CI 环境变量（默认 `FU_RESOURCE_ENCRYPTION_KEY`，Base64 32 字节），`BuildBaseConfig` 只存环境变量名。非 WebGL 用 AES-CBC，WebGL 自动回退纯托管异或流（混淆级，全平台可解密）。
- **存档加密**：可按平台开启本地存档（`LocalData/*.data`）加密；密钥值放在构建机/CI 环境变量（默认 `FU_SAVE_ENCRYPTION_KEY`），`BuildBaseConfig` 只存环境变量名，构建时烘焙进临时 `EnvironmentConfig.SaveEncryptionKey`；`GameSetting`/场景不保存存档配置。密钥随客户端下发（混淆级）；启用后必须保持稳定，换密钥旧档无法解密。
- **内容寻址命名**：bundle 文件名带内容哈希（`BundleName_HashName`），新版本不覆盖旧文件，回滚才能成立。
- **环境与选服**　安装包包含当前环境的 CDN 和网关根地址，登录时查询网关目录。

## 3. 先看一张图

```
构建请求（BuildRequest）
        │
        ▼
BuildRunner 管线
  prepare → channelSdk → aot → hotfix → resource → player → manifest
  → upload（可选，请求勾选 upload） → publish（可选，请求勾选 publish）
        │                                       │
        │                                       └─ 生成 EnvironmentConfig，随包打进 Player
        └─ 产物 + Logs/{buildId}/state.json + manifest.json
```

`aot` 步骤自动检查 AOT 补充元数据（缺失/过期则生成，新鲜则跳过）；`upload` / `publish` 按请求开关执行。

单窗口与 JSON 请求都汇入同一条 Player 管线，只是参数来源不同。

## 4. 两个核心概念

### 4.1 构建请求（BuildRequest）

构建请求是一份 JSON，描述“这次要出什么包”。常用字段：

| 字段 | 含义 |
|---|---|
| `platform` | `Android` / `iOS` / `Windows` / `WebGL` |
| `scope` | `PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg` |
| `firstPackagePartial` | 仅 `PkgAndRes`：`true` = 首包只内置部分资源（配合 `firstPackageTags`），其余运行时从 CDN 热更；默认 `false` = 全量首包 |
| `firstPackageTags` | `firstPackagePartial=true` 时必填：分号分隔的 YooAsset 收集组 tag（如 `core`）；空则构建失败 |
| `variant` | 构建模式 ID：内置 `dev` / `release`，可在「构建模式配置」窗口添加自定义模式 |
| `channelId` | 渠道编号（`0` 为 default） |
| `environmentId` | 环境 `test` / `pre` / `production`，决定 CDN 和网关根地址 |
| `version` / `buildNumber` | 版本号 / versionCode；`buildNumber=0` 表示不自增、沿用构建前值 |
| `outputKind` | `Apk` / `Aab` / `Exe` / `Directory`；为空时按平台定义默认（当前 Android 为 APK） |
| `outputRoot` | 产物根目录（默认 `Builds`） |
| `upload` | 构建后上传资源（bundle + 清单，不含版本指针（线上版本号））；需要在环境里配置 `BundleUploadMode` / `BundleUploadTarget` |
| `publish` | 上传后发布（更新线上版本号）；需要同时 `upload=true` |

> AOT 补充元数据无需请求字段：构建前自动检查，缺失或过期时自动执行 `HybridCLR/Generate/All`。

> **上传前置校验**：配置了上传方式但 `BundleUploadTarget` 为空时，构建窗口与 `BuildRunner.ValidateRequest` 都会在构建前拦截（不会等 Player 构建完才在 upload 步骤失败）。`PkgOnly` 会删除资源目录，窗口里上传/发布勾选自动禁用，请求层也会拒绝。

> **资源包名（不变量）**：唯一来源是 `GameSetting.DEFAULT_PACKAGE_NAME`（AOT 常量，Inspector 序列化字段已移除），构建、上传/回滚、运行期共用。构建前会校验 YooAsset 收集器里存在该包；收集器有多个包时只构建这一个并打警告。改包名必须同步收集器并重新生成首包/CDN（旧 `{包名}.version` 指针文件不兼容）。

> **平台资源调参**：构建基础配置的每个平台带「下载并发 / 失败重试 / 异步系统时间切片」三项；构建时按**所选平台**烘焙进 `Resources/EnvironmentConfig`（随包），运行时 `GameSetting` 读取后交给 YooAsset。编辑器 Play 没有烘焙配置，回退默认 10/3/30。**改完必须重新出包才生效**；YooAsset 最小时间切片为 10ms。

> **存档加密**：每个平台可勾选「是否对本地存档加密」（`BuildPlatformDefinition.EncryptSaves`）；密钥值放在构建机/CI 环境变量（默认 `FU_SAVE_ENCRYPTION_KEY`），`BuildBaseConfig` 只保存环境变量名，窗口只显示「已设置/未设置」状态，不显示密钥。构建时 `BuildEnvironmentConfigWriter` 把密钥烘焙进临时 `Resources/EnvironmentConfig`（player 后删除）；运行期 `SaveModule.OnInit` 读 `EnvironmentConfig.SaveEncryptionKey`，非空才加密；Editor Play 无烘焙时不加密。密钥随客户端下发，属于混淆级防护；**启用后需保持稳定，换密钥会使旧存档无法解密**（判损坏并隔离）。

> **资源加密**：每个平台可勾选「资源加密」；密钥值放在构建机/CI 环境变量（默认 `FU_RESOURCE_ENCRYPTION_KEY`，Base64 的 32 字节，如 `openssl rand -base64 32`），构建基础配置只保存环境变量名，窗口只显示「已设置/无效」状态，不显示密钥。构建请求路径自己构造 `ScriptableBuildParameters`，会显式设置 `BundleEncryptor / ManifestEncryptor`；运行期 `LaunchAssetHelper` 按烘焙算法注入 `ManifestDecryptor / AssetBundleDecryptor`。WebGL 无 BCL AES，自动使用异或流。加密会改变包格式，**旧包/旧资源不兼容，必须重新出包并重新上传整套资源**；密钥变更同理。

> **平台编号**：`PlatformId` 由 `BuildTarget` 自动派生（窗口只读），必须与运行时 `UtilityAOT.Application.PlatformName` 一致（Android/iOS/Windows/WebGL/MacOs）；产物目录 `Builds/{PlatformId}/...`、上传目录与 `RemoteUpdateConfig` 地址都按它拼。`Adapter` 仅 WebGL 目标在窗口显示，当前构建流程尚未读取。

示例：

```json
{
  "platform": "Android",
  "scope": "PkgOnly",
  "variant": "dev",
  "channelId": 0,
  "environmentId": "test",
  "version": "1.0.0",
  "buildNumber": 0,
  "outputKind": "Apk",
  "outputRoot": "Builds"
}
```

### 4.2 构建数据（BuildBaseConfig / BuildModeConfig）

- **BuildBaseConfig**：平台、渠道、签名档案、环境（环境 ID / 显示名 / CDN / 网关根地址 / 资源包上传方式与目标 `BundleUploadMode`、`BundleUploadTarget` / 发布时写入更新配置的 4 个策略字段：强制更新、显示更新提示、更新公告、App 下载地址）。
- **BuildModeConfig**：Debug / Release 的宏、IL2CPP 编译配置、裁剪级别、Android APK/AAB 等。

> 两者的 `.asset` 在 `Build/Data/`，路径写死在代码常量里；移动资产要同步改常量。
>
> 渠道编辑窗口：`Channel Id` 只读（唯一锚点，新建自动分配）；`Signing Profile Id` 从已有档案下拉选择；`Valid Platforms` 用平台勾选（全不勾=不限，构建窗口渠道下拉与构建校验都按它过滤）；`Sdk Package Hashes` 可点「按 SDK 包计算并填入哈希」按当前包顺序重算（空=不锁定，仅改内存，保存才落盘）；渠道级 CDN 子目录未实现，资源按环境 `CdnRoot` 统一。

## 5. 怎么用

### 5.1 日常出包（单窗口）

1. 菜单 `FuFramework/Build` 打开构建窗口；
2. 选好平台 / 变体 / 环境 / 渠道 / 范围 / 产物，点「开始构建」；需要上传/发布时在「上传与发布」区勾选（环境未配置上传方式时勾选框禁用）；
3. 窗口把选择拼成 `BuildRequest` 交给 `BuildRunner`，产物、`state.json`、`manifest.json` 与请求文件一致；
4. 窗口内的「打开构建基础配置（BuildBaseConfig.asset）」「打开构建模式配置（BuildModeConfig.asset）」维护 `BuildBaseConfig` / `BuildModeConfig`；
5. 平台不匹配时，底部提示可直接「切换到目标平台」；
6. 回滚：窗口底部「发布指定版本（回滚）」选本地历史资源版本并发布（只列上传成功过的版本；平台切换或点「刷新本地版本列表」时重扫）；
7. 只更新热更产物或单独复制 DLL/AOT，用窗口最底部的「热更工具（排障）」。

> 点击后“秒返回”是正常的：先改宏触发域重载，构建在重载后自动续跑。

### 5.2 CI / 自动化（构建请求）

```bash
Unity.exe -batchmode \
  -executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine \
  -buildRequest request.json
```

注意：

- **不要带 `-quit`**。方法返回就退出会让域重载续跑来不及发生；入口检测到 `-quit` 会直接报错退出。
- 结果看 `Logs/{buildId}/state.json` 与产物旁的 `manifest.json`。
- 需要上传/发布时在请求 JSON 里加 `"upload": true` / `"publish": true`（环境需配置 `BundleUploadMode` / `BundleUploadTarget`）。
- 回滚/发布指定历史版本（`-publishStatus` 可选 release / gray / disabled，默认 release）：

  ```bash
  Unity.exe -batchmode \
    -executeMethod FuFramework.Core.Editor.BuildEntry.PublishFromCommandLine \
    -publishVersion 2026-12-06-150957867 -platform Android -environment test \
    -publishStatus gray -grayRatio 10 -graySalt ui-risk-2026-12 -grayWhitelist "dev-device-1;dev-device-2"
  ```

  `-publishStatus` 可选 `release / gray / disabled`；灰度参数只在 `gray` 时生效，比例 0 表示停止灰度。

- Jenkins 模板见仓库根 `Jenkinsfile`（参数化平台/范围/环境/上传/发布，归档 `state.json` 与 `manifest.json`）；完整接入步骤、凭据与排障见 [Jenkins 接入指南](../../../../../../Docs/Client/使用手册/构建与发布/Jenkins接入指南.md)。
- **Jenkins 存档加密凭据（启用存档加密时）**：新增 Secret text 凭据 ID `fu-save-encryption-key`，Secret 为随机强密钥；Job 参数 `SAVE_ENCRYPTION_CREDENTIAL_ID` 填该 ID，`Jenkinsfile` 通过 `withCredentials` 注入 `FU_SAVE_ENCRYPTION_KEY`（不启用时留空）。
- **Jenkins 资源加密凭据**：在 Jenkins → Manage Jenkins → Credentials → System → Global credentials 新增 **Secret text**：
  - ID：`fu-resource-encryption-key`（或改 Job 参数 `RESOURCE_ENCRYPTION_CREDENTIAL_ID`）；
  - Secret：与本机 `FU_RESOURCE_ENCRYPTION_KEY` 相同的 Base64 32 字节值。
  `Jenkinsfile` 通过 `withCredentials` 把它注入 `FU_RESOURCE_ENCRYPTION_KEY`，构建日志会掩码；不要写进 Jenkinsfile 或仓库。未启用加密的 Job 可把该参数留空。**需要 Jenkins 安装 Credentials Binding 插件**（`withCredentials`）。
- 发布后冒烟：`Tools/BuildSmoke/verify-release.ps1 -ConfigUrl <RemoteUpdateConfig URL> -AppVersion 1.0`。

### 5.3 配置网关与加区

1. 在 **FuFramework → Build → 打开构建基础配置 → 环境** 保存「网关根地址」。示例 `http://127.0.0.1:28100` 指向开发机上的本机网关。不要填写 `/directory`、后台地址或 Game 内部端口。
2. 在构建窗口选择环境，核对摘要。窗口和 CLI 都按实际 Development 设置校验。`production` 及所有非开发包要求非回环 HTTPS。`pre` 和 `production` 默认留空，配置真实地址后才能出安装包。
3. 使用 HTTP 网关的非正式开发包在构建 Player 时按需临时应用 [DevelopmentOnly](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/InsecureHttpOption.html)，构建结束恢复工程原值。设备必须能访问网关对外公布的 HTTP 和长连接地址。
4. 加区时更新网关目录，或通过管理后台创建并授权研发环境。客户端下次打开登录窗时重新请求目录。示例区 9001 的接口根为 `http://127.0.0.1:28100/zones/9001`，长连接地址在领票时获取。

本次 AOT 变更需整包更新。今后改包内网关入口也要重新出包，`ResOnly` 不写启动配置。详见[网关接入说明](../../../../../../Docs/Server/使用手册/部署与接入/独立网关与GM管理后台.md)。

### 5.4 改 CDN

改 `BuildBaseConfig` 对应环境的 `CdnRoot`。构建时 `BuildEnvironmentConfigWriter` 会把它烘焙进 `EnvironmentConfig`，AOT 在 YooAsset 初始化前读取。

> 当前 test 环境指向本机 `http://127.0.0.1:8080/CDN/`（本地 staging）；pre / production 为占位地址，上线前替换。

## 6. 单窗口入口与产物

阶段 2 起，`FuFramework/Build` 是唯一菜单入口；旧平台构建、资源包、热更与 JSON 请求菜单已移除，原功能收进窗口。路径中的 `{...}` 为占位。

### 6.1 唯一菜单

| 菜单 | 入口方法 | 作用 |
|---|---|---|
| `FuFramework/Build` | `BuildWindow.Open` | 打开单窗口构建入口 |

窗口内功能：

| 功能 | 位置 | 说明 |
|---|---|---|
| 开始构建 | 底部绿色按钮 | 拼 `BuildRequest` 调 `BuildRunner.Run`；产物、`state.json`、`manifest.json` 与请求一致 |
| 构建基础配置（BuildBaseConfig.asset）/ 构建模式配置（BuildModeConfig.asset） | 底部辅助按钮 | 打开 `BuildBaseConfigWindow` / `BuildModeWindow` |
| 导入 / 导出构建请求 | 底部辅助按钮 | 导入只填参数、不执行；导出可用于 CI |
| 热更工具（排障） | 窗口最底部折叠区 | 更新热更代码产物 -> Bundle目录 / 仅复制HotfixDLL -> Bundle目录 / 仅复制补充元数据AotDLL -> Bundle目录 |
| 平台切换 | 底部平台提示 | 当前平台不匹配时出现「切换到目标平台」 |

> 两个配置窗口的标签标题为「构建基础配置」「构建模式配置」（Unity 标签宽度有上限，完整 SO 文件名放在标签悬停提示里）；构建窗口按钮文案保留完整文件名。

> `BuildBaseConfig.asset` / `BuildModeConfig.asset` 的 Inspector 由 `BuildBaseConfigInspector` / `BuildModeConfigInspector` 接管：只显示说明和「打开窗口」按钮，不绘制可编辑字段。Debug Inspector 或直接改 YAML 仍可绕过，属已知边界。

### 6.2 窗口参数

| 参数 | 字段 | 说明 |
|---|---|---|
| 平台 | `platform` | Android / iOS / Windows / WebGL |
| 变体 | `variant` | 内置开发版（Dev）/ 正式版（Release）；「构建模式配置」窗口可添加自定义模式 |
| 环境 | `environmentId` | test / pre / production，决定 CDN 和网关 |
| 渠道 | `channelId` | 只列出允许当前平台的渠道 |
| 版本号 | `version` | 默认 `PlayerSettings.bundleVersion` |
| 构建号 | `buildNumber` | 0 = 自动沿用当前值；大于 0 = 锁定 |
| 构建范围 | `scope` | PkgOnly / PkgAndRes / ResOnly / EmptyPkg |
| 产物形态 | `outputKind` | Android APK/AAB；Windows Exe；iOS/WebGL Directory |
| 输出根目录 | `outputRoot` | 相对路径按 Unity 工程根解析；默认 Builds |

> 「构建模式配置」窗口底部的「添加模式」可新增自定义模式：模式 ID 写入请求的 `variant`，显示名用于构建窗口下拉。

### 6.3 参数与产物

窗口与请求文件共用 `BuildRunner`，产物落点一致：`Builds/{PlatformId}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}` + `.apk/.aab`，或 `/{productName}.exe`，或目录。资源包为 `Bundles/{BuildTarget}/DefaultPackage/{版本}`。

热更工具区的「更新热更代码产物 -> Bundle目录」固定三步（`BuildProductHelper.CompileAndCopyHotfix`）：

1. `CompileDllCommand.CompileDll(当前 activeBuildTarget)`：编译热更程序集 → `HybridCLRData/HotUpdateDlls/{平台}/HotFix.Framework.dll`、`HotFix.Game.dll`；
2. `CopyHotfixCode()`：复制到 `Assets/Bundles/Code/HotFix.Framework.dll.bytes`、`HotFix.Game.dll.bytes`；
3. `CopyAOTCode()`：按 `PatchedAOTAssemblyList` 从裁剪池复制到 `Assets/Bundles/AOTCode/`。

> **AOT 是复制，不是编译。** 裁剪池由一次 Player 构建或 `HybridCLR/Generate/All` 生成；池子缺失 / 过期时第 3 步会中止。
>
> **完整构建已内置这三步**：窗口的完整构建与请求的 `hotfix` 步骤都会调用同一个方法。热更工具只在“只更新热更代码产物、不出包”时使用；单独点时使用当前工程宏，不会自动套用 `BuildModeConfig` 的 Debug/Release 设置。

> 小游戏平台当前不在 `BuildBaseConfig` 中，窗口暂不提供微信/抖音入口；依赖检查与转换骨架保留在 `BuildProductHelper.MiniGame.cs`，SDK 接入后再补平台定义与窗口选项。
>
> `BuildPlatformDefinition.adapter` 是**预留字段**：用于区分同一 `BuildTarget` 下的不同打包方式（如 WebGL 对应普通网页 / 微信小游戏 / 抖音小游戏）。当前构建流程不读取它；接入小游戏转换后应让转换器按 `adapter` 选择实现。设计背景见 [构建请求与数据模型](../../../../../../Docs/Client/技术教程/构建打包工具链/04-构建请求与数据模型.md) 的「平台定义与适配器」。

### 6.4 Debug/Release 完整链

平台守卫（当前 `activeBuildTarget` 必须匹配）通过后：

1. **应用模式设置**：写入 `BuildModeConfig` 对应模式的宏、IL2CPP 编译配置、裁剪级别、Development / AllowDebugging。宏串变化会触发域重载，构建由 Pending 机制在重载后续跑；
2. **热更链**：`CompileDll(当前平台)` → `Assets/Bundles/Code/HotFix.Framework.dll.bytes`、`HotFix.Game.dll.bytes` → `Assets/Bundles/AOTCode/*.bytes`；
3. **资源包**（完整构建始终执行）：`Bundles/{当前平台}/DefaultPackage/{版本}`，按窗口设置同步 StreamingAssets；
4. **Player**　按请求环境写入 `Assets/Resources/EnvironmentConfig/EnvironmentConfig.asset`（含 CDN、网关和环境编号），执行 `BuildPlayer` 后清理临时资产。
5. **收尾**：`OnPostProcessBuild` 先自增 `versionCode` / `buildNumber`，随后由 `BuildRunner` 按 `buildNumber` 锁定或恢复构建前值；渠道身份按请求 `channelId` 应用并在构建结束恢复。

当前 `BuildModeConfig.asset` 的实际值：

| 设置 | Debug | Release |
|---|---|---|
| Development / AllowDebugging | 开 / 开 | 关 / 关 |
| IL2CPP 编译配置 | Debug | Master |
| 托管裁剪 | Medium | Medium |
| 额外宏 | `ENABLE_LOG`、`ENABLE_NETWORK_REQ_LOG`、`ENABLE_NETWORK_RSP_LOG`、`ENABLE_SRDEBUGGER`、`BUILD_ENV_TEST` | `ENABLE_ERROR_AND_ABOVE_LOG`、`BUILD_ENV_RELEASE` |

> Android 默认产物形态为 APK；需要 AAB 时在构建窗口的「产物形态」里显式选择，或请求写 `"outputKind": "Aab"`。

### 6.5 构建请求管线与产物

| 步骤 | 逻辑 | 产物 / 落点 |
|---|---|---|
| `prepare` | 校验平台 / 渠道 / 环境，应用变体宏，创建状态 | `Logs/{buildId}/state.json` |
| `channelSdk` | 把渠道 `sdkPackages` 的 zip 解压到 `Assets/Plugins/Android/ChannelSDK/` | 包内 SDK 文件；构建结束回滚 |
| `aot` | 检查 AOT 补充元数据；缺失或比当前代码旧时自动执行 `HybridCLR/Generate/All` | `HybridCLRData/AssembliesPostIl2CppStrip/{平台}/` |
| `hotfix` | 同 6.3 的热更链 | `Assets/Bundles/Code/HotFix.Framework.dll.bytes`、`HotFix.Game.dll.bytes`、`Assets/Bundles/AOTCode/*.bytes` |
| `resource` | YooAsset 构建，按范围决定拷贝；bundle 命名为 `BundleName_HashName`（内容寻址） | `Bundles/{BuildTarget}/DefaultPackage/{版本}`；`PkgAndRes` 同步 StreamingAssets（全量，或按 `firstPackageTags` 只拷命中 bundle）；`ResOnly` 不拷贝；`EmptyPkg` 按哨兵 tag 拷贝空集；`PkgOnly` 构建后删除 CDN 版本目录 |
| `player` | 应用渠道身份 → 烘焙 `EnvironmentConfig`（取请求 `environmentId`）→ 构建 Player → 恢复 default 身份 | `Builds/{PlatformId}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}` + `.apk/.aab`，或 `/{productName}.exe`，或目录 |
| `manifest` | 写产物清单 | 产物旁 `manifest.json`（`ResOnly` 写在资源目录内） |
| `upload` | 请求 `upload=true` 时执行：上传资源目录的 bundle 与清单（不含指针）到环境配置的目标 | 目标目录（本地目录或外部命令） |
| `publish` | 请求 `publish=true` 时执行：上传线上版本号指针 `DefaultPackage.version`，并按环境配置生成/上传 `RemoteUpdateConfig.json` | 目标目录的 `DefaultPackage.version`、`versions.json`、`RemoteUpdateConfig.json` |

**窗口与请求文件的差异**

| 维度 | 窗口 | 请求 |
|---|---|---|
| 参数来源 | 窗口控件 + EditorPrefs 记住上次选择 | JSON 文件 |
| 入口 | 菜单 `FuFramework/Build` | CLI `BuildEntry.BuildFromCommandLine` |
| 默认值 | Android / Dev / test / 渠道 0 / PkgAndRes | `BuildRequest` 默认 PkgOnly / release / production |
| 产物、`state.json`、`manifest.json` | 相同 | 相同 |

### 6.7 现状与边界

- 旧平台构建、资源包、热更与 JSON 请求菜单已移除；所有交互收进窗口。
- 小游戏平台未进入 `BuildBaseConfig`，窗口暂无微信 / 抖音入口。
- 窗口禁用 Play / 编译 / 导入期间的「开始构建」与热更工具按钮。
- APK / AAB 的 `manifest.json` 写在时间戳文件的父目录（`.../{版本}/`），同包名同版本多次构建会覆盖；目录 / EXE 产物写在各自时间戳目录内。
- `FuMenuPriority.Build.cs` 只保留 `BUILD_WINDOW`。

## 7. 目录结构

```text
Build/
├── Catalog/            # 构建数据与编辑窗口（BuildBaseConfig*、BuildBaseConfigWindow）
├── Orders/             # 构建请求、Runner、状态、产物清单、入口（BuildRequest/BuildRunner*/BuildState*/BuildManifest/BuildEntry）
├── ProductHelper/      # 构建管线（BuildProductHelper 及其 Player/Resource/Requests/Symbols 分部）
├── Window/             # 单窗口构建入口（BuildWindow 参数、摘要、持久化）
├── Upload/             # 资源包上传 / 发布 / 回滚（BuildUploader）
├── Aot/                # AOT 补充元数据检查与生成（BuildAotChecker）
├── Channel/            # 渠道身份、渠道 SDK 注入、SDK 数据模型
├── Config/             # BuildModeConfig、构建模式配置窗口、环境配置烘焙
├── Hotfix/             # 热更 DLL / AOT 元数据复制
├── Data/               # BuildBaseConfig.asset、BuildModeConfig.asset、ChannelIcons
└── FuMenuPriority.Build.cs   # Build 菜单 priority（仅 BUILD_WINDOW）
```

## 8. 常见问题（按症状）

| 症状 | 先看这里 |
|---|---|
| 构建窗口点了立刻返回 | 正常：两阶段构建，等域重载后续跑 |
| batchmode 只跑到 prepare 就退出 | 命令里带了 `-quit`，去掉 |
| versionCode 比预期大 | 窗口/请求用 `buildNumber` 锁定或恢复；不再有旧的自动自增菜单 |
| 渠道 SDK 目录残留 | 构建结束/编辑器退出/启动会自动清理；强杀后下次启动清理 |
| 编辑器 Play 连错网关 | 检查 GameSetting 的编辑器环境、进程变量 `FU_DIRECTORY_URL` 和构建临时资产，重新进入 Play |
| 登录时没有可选区服 | 核对当前环境的 `/directory` 和区服状态。单区且开放时自动选中并隐藏列表 |
| EmptyPkg 启动报 CDN 为空 | 检查 `BuildBaseConfig` 对应环境的 `CdnRoot` |
| 构建提示网关地址无效 | 检查环境、协议、主机和端口。正式环境或非开发包禁止 HTTP 与回环地址 |

## 9. 注意事项

- **命令显示**　构建基础配置的「环境」中，「上传命令」和「CDN 清理」默认隐藏，可分别点「显示」。悬停在标签或配置状态上可查看字段说明。构建摘要也默认隐藏外部命令，本地目录直接显示。隐藏只影响界面，模板仍保存在配置资产中。
- **上传目标草稿**　在同一环境切换本地目录与外部命令时，窗口分别暂存两种输入。例如切到本地目录再切回外部命令，原命令仍在。保存时只保留当前方式的上传目标。修改环境 ID 后切换方式不会恢复旧 ID 的草稿。
- **命令执行与日志**　Windows 编辑器使用 `cmd.exe /c`。其他平台通过 `ArgumentList` 将 `-c` 和替换占位符后的整条命令分别传给 `/bin/sh`。路径可能含空格时，模板中应写成 `"{file}"`。上传器不记录命令原文、标准输出和标准错误，执行失败时可按退出码、异常错误码或超时提示排查。
- **外部命令时限**：上传资源、版本指针、远端配置和清理 CDN 时，每条外部命令限时 30 分钟。模板含 `{file}` 时逐文件计时，否则一次目录上传共用 30 分钟。仅写入标准错误不代表失败，命令须在时限内正常结束且退出码为 0。超时后本次操作失败，不自动重试。重试前先核对远端实际状态。
- **输出处理**　上传和 CDN 清理同时读取两路输出，读完即丢弃。即使命令持续输出没有换行的长文本，也不会在编辑器中累积整段日志。父进程退出后，后代进程仍可能占用管道。若提示清理未确认，重试前请检查进程及远端状态。
- **构建清单**　查询 Git 提交号限时 3 秒。标准输出超过 65,536 个 UTF-16 代码单元、为空、超时或执行失败时写入 `unknown`，继续构建。
- **执行与清理**：`ExternalProcessRunner` 并行读取两路输出，进程退出和读完输出共用一个时限。同步等待期间编辑器仍可能暂时无法交互。超时后另有 1 秒清理预算。Windows 下仅在原进程仍存活时尝试结束进程树。若提示后代进程清理未确认，应检查外部工具是否仍在执行。
- **不要手写 `.meta`**：移动 `.cs` / `.asset` 时把对应 `.meta` 一起移动；新目录的 meta 由 Unity 生成。
- **菜单 priority** 用 `FuMenuPriority.Build.cs` 的常量，不写数字。
- **唯一入口**：`FuFramework/Build` 窗口与 JSON 请求共用 `BuildRunner`，不要再新增第三条构建管线。
- **热更构建顺序**：DLL → 资源包 → Player，反了会出现“热更行为与代码不符”。
- **AOT 补充元数据**：AOT 池只在 Player 构建后更新，而资源构建在 Player 之前；构建前会自动检查，缺失/过期时自动执行 `HybridCLR/Generate/All`（耗时几分钟），不需要手动跑。
- **资源命名**：`FileNameStyle` 显式固定为 `BundleName_HashName`（不读本机 EditorPrefs），保证各机器/CI 构建一致，且新版本不覆盖旧 bundle 文件——这是回滚能成立的前提。
- **本地上传不删除旧文件**：同名覆盖，旧 bundle 保留；旧文件清理暂不自动做（按 `versions.json` 或 CDN 生命周期外部处理）。
- **构建范围下拉**：`sr_scopeValues`（内部值）与 `sr_scopeLabels`（显示文本）必须同序——按下标一一对应，只改标签顺序会导致选的范围与实际产出错位。
- **签名密码**只存环境变量名（`FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`），不落仓库。

## 10. 验证

```bash
bash .claude/fu-unity-compile.sh          # .cs 改动后 0 错误
```

出包后看：

- `Logs/{buildId}/state.json`：各步骤状态；
- 产物旁 `manifest.json`：版本、产物路径、资源信息；
- 真机按 `.claude/skills/fu-device-verify` 的流程安装并看日志。

## 11. 相关文档

- `Unity/Assets/Editor/README.md`：Editor 目录总览；
- `.claude/memory/feature-map/build.md`：功能 → 路径索引；
- [打包与代码裁剪](../../../../../../Docs/Client/技术教程/打包与代码裁剪/README.md)：裁剪、清单、APK 结构；
- `.claude/skills/fu-build-debug/SKILL.md`：Debug/开发版出包；
- `.claude/skills/fu-device-verify/SKILL.md`：真机/模拟器装机验证；
- `.claude/skills/fu-build-release/SKILL.md`：正式包构建与发布（窗口/CLI/Jenkins）；
- `.claude/plans/2026-12-06-build-roadmap.md`、`2026-12-06-runtime-server-selection-design.md`：构建里程碑与 B1 记录。
