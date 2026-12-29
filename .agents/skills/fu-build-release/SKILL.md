---
name: fu-build-release
description: 正式包构建与发布全链路：BuildWindow 窗口出包、BuildEntry CLI（-buildRequest / PublishFromCommandLine）、Jenkins 参数化构建；上传资源、发布 / 灰度 / 回滚、发布冒烟。当要出正式 Release 包、发 CDN 资源、上传发布、灰度或回滚、配置 CI 构建时使用。触发词：正式包、Release 包、出包发布、上传资源、发布、灰度、回滚、Jenkins、BuildEntry、EmptyPkg、PkgAndRes。
---

# 构建发布（BuildWindow / BuildEntry CLI / Jenkins）

三条入口全部汇入 `Unity/Assets/Editor/FuFramework/Common/Build/` 的 `BuildRunner` 管线（命名空间 `FuFramework.Core.Editor`），**不要另写构建脚本**。

```
BuildWindow 开始构建 ─┐
BuildEntry -buildRequest ─┼→ BuildRunner.Run(BuildRequest)
Jenkinsfile → BuildEntry ─┘   prepare → channelSdk → aot → hotfix → resource → player → manifest → upload → publish
```

## 适用 / 不适用

- 出正式包（Release 变体）、出 CDN 资源包、上传 / 发布 / 灰度 / 回滚、CI 出包

**不适用**：本机真机验证用的 Development 包 → `fu-build-debug`；装包后的设备验证 → `fu-device-verify`。

## 三条入口怎么选

| 场景 | 入口 |
|---|---|
| 日常出包 / 发布 | 菜单 `FuFramework/Build` 窗口（`BuildWindow`）→ 「开始构建」 |
| 脚本 / 自动化（编辑器在线或 batchmode） | `BuildEntry.BuildFromCommandLine -buildRequest <json>`；回滚 / 指定版本发布 `BuildEntry.PublishFromCommandLine` |
| CI | `Jenkinsfile` 用 `JsonOutput.toJson` 生成请求并调用 `BuildEntry.BuildFromCommandLine`。参数、凭据与排障见 `Docs/Client/使用手册/构建与发布/Jenkins接入指南.md` |

## 发起前必查

- **平台**：与当前 `activeBuildTarget` 一致（窗口底部「切换到目标平台」）；`PlatformId` 由 `BuildTarget` 派生（窗口只读），必须等于运行时 `PlatformName`。
- **签名**：`FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS` 环境变量已设（User 级设置后需重启 Unity；密码不落仓库）。
- **资源加密**（平台开启时）：`FU_RESOURCE_ENCRYPTION_KEY` 已设（Base64 32 字节；CI 用 Jenkins Secret 注入）。
- **环境配置**（`BuildBaseConfig.asset`，构建窗口底部「打开构建基础配置」）：目标环境（通常是 `production`，**不是 prod**）的 `CdnRoot` 非占位、`BundleUploadMode / BundleUploadTarget` 已配（上传/发布需要）、发布策略字段（强制更新 / 更新提示 / 公告 / App 下载地址）已填。
- **渠道**：包名 / 应用名 / 图标 / 签名档案 / `Valid Platforms` / SDK 包哈希锁定（渠道 `Id` 只读，新建自动分配）。渠道 SDK 哈希换了包要回渠道编辑窗口点「按 SDK 包计算并填入哈希」保存。
- 不要手改 PlayerSettings（`ProjectSettingEditor` 启动会重置）；**配置改完必须重新出包 / 重传资源才生效**（下载调参、加密开关/密钥都烘焙进包或改变资源格式）。

## 选对请求参数（BuildRequest）

### 构建范围

| scope | 产出 | 何时用 |
|---|---|---|
| `PkgOnly` | 只出安装包；构建后删除 CDN 版本目录；不拷贝 StreamingAssets | 纯离线包（OfflinePlayMode）；**禁止上传/发布** |
| `PkgAndRes` | 安装包 + 保留 CDN 资源目录（可选部分首包） | 首发 / 需要资源热更的正式包 |
| `ResOnly` | 只出 CDN 资源目录，不出包（manifest 写在资源目录内，`appVersion` 为空属预期） | 只发资源热更，不出包 |
| `EmptyPkg` | 空包（内置零 bundle，强制 HostPlay） | 首启即走 CDN 热更的轻包 |

- `PkgAndRes` + `firstPackagePartial=true` + `firstPackageTags`（分号分隔的 YooAsset 收集组 tag，如 `core`）：只内置命中 tag 的 bundle，其余走 CDN；标签必须与收集组 `AssetTags` 完全一致（区分大小写），停用哨兵 tag `__EMPTY_PKG__`。
- `PkgAndRes` / `EmptyPkg` 走 HostPlay，启动第一步就请求 `RemoteUpdateConfig.json`，断网弹重试/退出，无离线兜底；纯离线只能用 `PkgOnly`。

### 关键字段

| 字段 | 说明 |
|---|---|
| `platform` | `Android` / `iOS` / `Windows` / `WebGL` |
| `variant` | `dev` / `release` / 自定义模式 ID（构建模式配置窗口可添加） |
| `environmentId` | `test` / `pre` / `production` |
| `channelId` | 渠道编号，`0` 为 default |
| `version` / `buildNumber` | 应用版本 / versionCode；`buildNumber=0` 沿用构建前值不自增，**商店发版 / CI 显式给号** |
| `outputKind` | Android：`Apk` / `Aab`；Windows：`Exe`；其他：`Directory`；为空用平台默认（Android 为 Apk） |
| `outputRoot` | 产物根目录，默认 `Builds` |
| `upload` / `publish` | 上传资源 / 上传后发布（只上传不发布会"玩家没更新"） |
| `publishStatus` | `release` / `gray` / `disabled`，默认 `release` |
| `grayRatio` / `graySalt` / `grayWhitelist` | 灰度参数（`gray` 时生效，`grayRatio>0` 时 `graySalt` 必填） |

> **默认值差异**：窗口默认 `Android / 开发版 / test / 渠道 0 / PkgAndRes`；`BuildRequest` JSON 默认 `PkgOnly / release / production`。两者共用 `BuildRunner`，产物、`state.json`、`manifest.json` 一致。

## 窗口操作（BuildWindow）

1. `FuFramework/Build` 打开窗口 → 选平台 / 变体（正式版=Release）/ 环境 / 渠道 / 版本号 / 构建号 / 构建范围 / 产物形态。
2. 「上传与发布」区勾选上传 / 发布（环境未配置上传方式时勾选框禁用；`PkgOnly` 时自动禁用）；需要灰度时选 `publishStatus=gray` 并填比例/盐/白名单。
3. 点「开始构建」。**"秒返回"正常**：改变体宏触发域重载，构建由 Pending 在重载后自动续跑（看 `Editor.log` 与产物，勿判定失败）。
4. 底部辅助按钮：打开构建基础配置 / 打开构建模式配置 / 导入·导出构建请求 / 打开构建状态Logs目录。
5. **回滚**：窗口底部「发布指定版本（回滚）」→ 选本地已上传的历史资源版本 → 选发布状态 → 「发布所选版本」。下拉只列 `Unity/Logs/*/state.json` 里 `upload` 步骤 = done 的版本；看不到点「刷新本地版本列表」。

## BuildEntry CLI

```bash
Unity.exe -batchmode \
  -executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine \
  -buildRequest request.json
```

- **绝不能带 `-quit`**：方法返回即被 Unity 杀掉，域重载续跑不会发生；入口检测到 `-quit` 直接报错 exit 2。
- 第一次运行可能只应用变体宏触发重载（控制台安静一段时间），续跑由 `Pending` 完成；batchmode 若仍只跑 prepare，用两遍法（同请求再跑一次）或预先把变体宏/编译器/Development 落盘。
- 结果以 `Unity/Logs/{buildId}/state.json` 与产物旁 `manifest.json` 为准；进程退出码 0/1。

发布 / 回滚指定历史版本：

```bash
Unity.exe -batchmode \
  -executeMethod FuFramework.Core.Editor.BuildEntry.PublishFromCommandLine \
  -publishVersion <资源版本> -platform Android -environment production \
  -publishStatus gray -grayRatio 10 -graySalt <盐> -grayWhitelist "dev-device-1;dev-device-2"
```

- `-publishStatus` 可选 `release / gray / disabled`；灰度参数只在 `gray` 时生效。
- 版本必须已上传（校验 `ListUploadedVersions`，读 `Unity/Logs/*/state.json`）；CI 临时工作区没有历史 Logs 时需在保留 Logs 的机器上回滚。

## Jenkins

- 模板：仓库根 `Jenkinsfile`；入口 `BuildEntry.BuildFromCommandLine`，参数映射见 `Docs/Client/使用手册/构建与发布/Jenkins接入指南.md` §4。
- 资源加密密钥：Jenkins Secret text 凭据（默认 ID `fu-resource-encryption-key`）→ `withCredentials` 注入 `FU_RESOURCE_ENCRYPTION_KEY`（日志掩码）；未启用加密的 Job 把 `RESOURCE_ENCRYPTION_CREDENTIAL_ID` 留空。
- 签名密码 `FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`：Agent 服务账户环境变量，或按指南附录 A 用 `withCredentials`。
- `Jenkinsfile` 内部把 `Windows` 映射为 `StandaloneWindows64` 传给 `-buildTarget`。
- 仅当 `PUBLISH=true` 且 `PUBLISH_STATUS=gray` 时校验并写入灰度参数。`GRAY_RATIO` 须显式填写 0–100 的整数，大于 0 时 `GRAY_SALT` 不能留空或全为空白。`GRAY_WHITELIST` 可选。要暂停所有设备的灰度，填 `0` 并清空白名单。示例见接入指南附录 B。
- 构建后用 `Tools/BuildSmoke/verify-release.ps1` 做发布冒烟（见下文）。

## 上传 → 发布 → 灰度 → 回滚 语义

- **上传 ≠ 发布**：`upload` 只把 bundle 与清单放进 CDN 目标（不含指针）；`publish` 才更新线上指针 `DefaultPackage.version`，并生成/上传 `RemoteUpdateConfig.json`。
- `release`：先清空灰度配置，再切主指针。`gray`：**只写** `RemoteUpdateConfig` 的 `GrayResVersion / GrayRatio / GraySalt / GrayWhitelist`，**不动主指针**。`disabled`：只写 `versions.json` 状态并禁止再次发布。
- 转正 = 用 `release` 发布同一版本；急停 = `gray` + `grayRatio=0`（白名单设备仍可进入）。
- 灰度只对会请求 `RemoteUpdateConfig` 的资源模式生效（`PkgAndRes` / `EmptyPkg` / `WebPlay`）；`PkgOnly` 收不到灰度。
- 回滚成立的前提：bundle 内容寻址命名（`BundleName_HashName`）且旧文件仍在 CDN（上传不删旧文件）。
- 发布先写 `versions.json` 再切指针；外部命令上传模式无法回读校验，以命令退出码为准且没有本地 `versions.json`。

## 验证门禁

- **构建状态**：`Unity/Logs/{buildId}/state.json`（各步骤状态；`ResOnly` 时 `channelSdk`/`player` 为 `skipped` 属预期）。
- **产物清单**：产物旁 `manifest.json`（`buildNumber` 为实际 versionCode；`artifactPath` / `resourcePath`）。
- **产物路径**：`Unity/Builds/{PlatformId}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}.apk|.aab`（或目录/Exe）；资源目录 `Unity/Bundles/{BuildTarget}/DefaultPackage/{资源版本}`。
- **versionCode 核对**：请求 `buildNumber>0` 用锁定值；`=0` 沿用构建前值。
- **发布冒烟**：

```powershell
powershell -ExecutionPolicy Bypass -File Tools/BuildSmoke/verify-release.ps1 `
  -ConfigUrl "https://<CDN>/<平台>/RemoteUpdateConfig.json" `
  -AppVersion "<版本>"
```

（读 `RemoteUpdateConfig.json` → 版本指针 → 清单 CRC32 比对 `.hash` → 灰度清单 → 备用地址；退出码 0 通过。）

## 故障对照（高频）

| 症状 | 先查 |
|---|---|
| 点构建 / CLI 立刻返回 | 两阶段构建（宏变化触发域重载后续跑），看 `Editor.log` 与 `state.json` |
| batchmode 只跑了 prepare 就退出 | 带了 `-quit`：去掉（入口会报错并 exit 2） |
| 构建在 player 前失败：缺少签名密码环境变量 | 设 `FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`（User 级后重启 Unity） |
| 加密构建报 `FU_RESOURCE_ENCRYPTION_KEY 未设置或为空` | 本机环境变量或 Jenkins 凭据；换密钥要重新出包并重传整套资源 |
| 上传勾了却被拦 / 上传失败：未配置上传方式或目标 | 环境 `BundleUploadMode` / `BundleUploadTarget` |
| 上传成功但玩家没更新 | 只上传没发布（`publish` 未开或 `publishStatus=gray` 不动主指针） |
| 选了 gray 结果全量更新 / 灰度没人命中 | gray 只写灰度配置、不动主指针；检查 `grayRatio>0`、`graySalt` 必填且周期内不变 |
| 发布冒烟报哈希不一致 | 清单与 `.hash` 不匹配：重传完整资源目录，不要只覆盖部分文件 |
| 卡在 `Detecting Android SDK` | `JAVA_HOME` / `ANDROID_HOME`；网络黑洞时设 `SDKMANAGER_OPTS` 超时 |
| 打 Android 包弹 Active Input Handling is set to Both 卡死 | 应为 `0`（Input Manager Old）；`ProjectSettingEditor` 强制 + 构建前预检 |
| versionCode 与预期不符 | `buildNumber` 锁定策略；发版显式给号 |
| 编辑器 Play 服务器分类不对 | `Resources/EnvironmentConfig` 构建残留（正常构建 player 后删除，重载自动清） |

更多症状与处置 → `.claude/memory/traps-build.md`。

## 四条铁律

1. **唯一管线**：任何入口都拼成 `BuildRequest` 走 `BuildRunner`，不新增第三条构建管线 / 不手写 Player 构建脚本。
2. **batchmode 不带 `-quit`**；"秒返回"属正常，以 `Editor.log` + `state.json` + `manifest.json` 为准。
3. **上传与发布分开确认**；转正用 `release`、急停用 `gray + 0`；改灰度参数保持 `graySalt` 不变。
4. **发布后必跑 `verify-release.ps1`**；改加密开关/密钥/烘焙类配置必须重新出包并重传整套资源。

## 相关文档

- `Unity/Assets/Editor/FuFramework/Common/Build/README.md`（构建工具与发布参数）
- `Docs/Client/使用手册/构建与发布/Jenkins接入指南.md`（Jenkins 接入、凭据、排障、附录 A/B）
- `.claude/memory/traps-build.md`（构建/渠道/上传排障）
- `.claude/memory/feature-map/build.md`（功能 → 路径索引）
- `.agents/skills/fu-build-debug/SKILL.md`（开发版包）、`.agents/skills/fu-device-verify/SKILL.md`（装机验证）

<!-- Generated by .claude/sync-codex.py -->
