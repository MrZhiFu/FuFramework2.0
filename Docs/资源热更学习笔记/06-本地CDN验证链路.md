# 06 · 本地 CDN 验证链路

> 本篇范围：在**不接真实 CDN**的情况下，用自己电脑模拟一台服务器，把"构建 → 上传 → 启动下载 → 热更成功"整条链跑通。
> 对应工具：构建窗口的「上传与发布」（`BuildUploader`）、`Tools/HttpCDN/miniserve.exe`、`.claude/fu-empty-pkg-smoke-test.sh`。

---

## 一、What：三件套让电脑冒充 CDN

| 组件 | 角色 |
|---|---|
| 构建系统的上传/发布（`BuildUploader`） | 把构建产物复制到环境配置的上传目标（本地 `Tools/HttpCDN/CDN/{平台}/v{主.次}/`），发布时生成 `RemoteUpdateConfig.json` 并切换版本指针（线上版本号） |
| `miniserve.exe` | 一个静态文件服务器，把 `Tools/HttpCDN/` 目录当 Web 根，监听 8080 |
| `adb reverse tcp:8080 tcp:8080` | 把**真机**的 `127.0.0.1:8080` 转发到 **PC** 的 8080 |

为什么需要 `adb reverse`：手机上的 `127.0.0.1` 指手机自己。包里的配置写的是 `http://127.0.0.1:8080/...`，只有把手机的 8080 反向转发到 PC，设备上的游戏请求才能落到 PC 的 miniserve。

---

## 二、How：跑一遍

### 2.1 第一步：用构建系统上传并发布

**前置配置**（构建窗口 →「打开构建基础配置」→ test 环境）：

| 字段 | 填什么 |
|---|---|
| Bundle Upload Mode | 本地目录 |
| Bundle Upload Target | `D:/_WorkSpace/Unity/FuFramework2.0/Tools/HttpCDN/CDN` |
| 显示更新提示 | 自动化验收建议关闭（否则设备会弹"发现新版本"等人点） |
| 强制更新 / 更新公告 / App 下载地址 | 按需 |

**触发方式**（二选一）：

- 构建窗口：勾「构建后上传资源」+「上传后发布」，构建范围选 EmptyPkg；
- 请求 JSON：`"upload": true, "publish": true`。

构建结束后自动完成四件事：

1. 资源复制到 `Tools/HttpCDN/CDN/Android/v1.0/`（白名单：bundle / 清单 / 清单哈希；**不删除旧文件**，回滚依赖旧文件）；
2. 生成 `Tools/HttpCDN/CDN/Android/RemoteUpdateConfig.json`（内容来自环境配置的 4 个策略字段；`ResDownloadUrl` 自动为 `{CdnRoot}{平台}/{0}/`，运行期把 `{0}` 替换成 `v{主.次}`）；
3. 上传 `DefaultPackage.version` 指针，切到本次资源版本；
4. 更新发布台账 `Tools/HttpCDN/CDN/Android/v1.0/versions.json`（仅「发布」时写，仅本地目录模式）。

> **发布台账 `versions.json`**：记录每次切指针的资源版本、发布时间与 App 版本，例如：
>
> ```json
> [{ "version": "2026-12-11-015329263", "publishedAt": "2026-12-11 01:57:52", "appVersion": "1.0.0" }]
> ```
>
> 由 `PublishToLocalDirectory` 在拷完指针后调用 `WriteVersionHistory` 写入（`BuildUploader.cs:404-437`、`:687-716`）：同版本号重复发布覆盖原记录，新版本追加，历史保留；文件缺失或损坏按空表重建，写失败只打警告、不影响发布。**客户端不读它**，回滚也不读它（回滚按版本号去本地 `Bundles/...` 历史目录找），它是给人看的发布台账。外部命令上传模式只传指针文件，不会生成这个文件。

生成的配置（test 环境关闭更新提示）：

```json
{
  "ForceUpdate": false,
  "ShowUpdateTips": false,
  "UpdateAnnouncement": "",
  "AppDownloadUrl": "",
  "ResDownloadUrl": "http://127.0.0.1:8080/CDN/Android/{0}/",
  "ResDownloadBackupUrl": "http://127.0.0.1:8080/CDN/Android/{0}/"
}
```

> **与旧 stage 脚本的区别**：①不再有独立的 `stage-empty-pkg.ps1`（已删除），上传、配置生成、发布都由构建系统完成；②本地上传**不删除**旧 bundle（回滚需要），同名覆盖；③更新提示开关来自环境配置，而不是脚本参数。

### 2.2 第二步：起本地服务器

```bash
Tools/HttpCDN/miniserve.exe Tools/HttpCDN --port 8080 --interfaces 127.0.0.1
```

验证配置可访问：

```bash
curl -s http://127.0.0.1:8080/CDN/Android/RemoteUpdateConfig.json
```

### 2.3 第三步：设备转发 + 安装启动

```bash
adb reverse tcp:8080 tcp:8080
adb install -r <你的 APK>
adb shell pm clear <包名>          # 清数据：确保首启/从零下载
adb shell monkey -p <包名> -c android.intent.category.LAUNCHER 1
```

### 2.4 一键版：`fu-empty-pkg-smoke-test.sh`

`.claude/fu-empty-pkg-smoke-test.sh` 把上述步骤串起来，并自动断言结果：

```
1. 取最新 EmptyPkg 产物（APK + 资源目录）
2. 空包语义守卫：unzip -l APK | grep 'assets/yoo/DefaultPackage/.*\.bundle$' 必须为 0
3. 检查 CDN 上已有 RemoteUpdateConfig.json（由构建系统上传；没有则提示先构建时勾上传+发布）
4. 起 miniserve（已可达则跳过），最多等 10 秒
5. adb reverse / install -r / pm clear / logcat -c / monkey 启动
6. 轮询 logcat：
   - 命中 "Hotfix 程序集加载完成"          → PASS
   - 命中 "启动失败|启动流程异常"           → FAIL
   - 超时                                  → FAIL，并打印相关日志
```

它的价值是把"设备怎么知道 PC 的 127.0.0.1 就是服务器"这类手工环节固定下来，任何人都能一条命令复跑。

---

## 三、失败排查

| 现象 | 原因 | 处理 |
|---|---|---|
| 验收脚本报 `CDN config missing` | 构建时没勾「上传+发布」，或环境没配上传方式 | 先在构建窗口勾选并构建 EmptyPkg；检查环境 `BundleUploadMode` / `BundleUploadTarget` |
| 设备请求 404 | 资源放进了子目录，或目录名不是 `v{主.次}` | 资源必须**扁平**放在 `CDN/{平台}/v1.0/` 下 |
| `启动失败：RemoteUpdateConfig：... Received no data in response` | 设备连不上 PC 的 miniserve | `adb reverse tcp:8080 tcp:8080`；确认 miniserve 在 8080 且 `curl` 200 |
| 弹"发现新版本"卡住，自动化不继续 | 环境配置「显示更新提示」为开 | 到构建基础配置把该环境设为关闭，重新发布 |
| 启动报"CDN 根地址为空（EnvironmentConfig 未配置）" | 包构建时所选环境没有 CDN 根 | 检查 `BuildBaseConfig.asset` 的环境定义 |
| 改了资源但设备上没变化 | 设备上已有同版本缓存，或版本指针（线上版本号）没变 | `pm clear` 清数据；确认 CDN 上 `DefaultPackage.version` 已更新 |

> `.gitignore:69` 忽略 `/Tools/HttpCDN/CDN/*/v*/`——因为版本目录里有十几 MB 的 bundle，不能进仓库。`RemoteUpdateConfig.json` 现在由构建系统发布时生成（内容来自环境配置），运行发布会覆盖仓库里入库的那份；本地 CDN 版本目录仍被忽略。

---

## 四、自测（随学随考）

### 题目

1. 为什么设备请求 `127.0.0.1:8080` 之前必须先 `adb reverse`？
2. 本地 CDN 的资源和 `RemoteUpdateConfig.json` 现在由谁生成？更新提示开关从哪里来？
3. 验收脚本怎么判断"热更成功"？
4. 为什么本地上传不删除旧 bundle 文件？
5. 设备上资源没更新，除了 CDN 没发布，还有哪些可能？
6. `versions.json` 是什么？什么时候生成、谁读它？

### 答案

1. 设备的 `127.0.0.1` 是设备自己。`adb reverse tcp:8080 tcp:8080` 把设备的 8080 反向映射到 PC 的 8080，游戏请求才能落到 PC 上的 miniserve。
2. 由构建系统的上传/发布（`BuildUploader`）生成。更新提示开关来自构建基础配置里环境的策略字段：显示更新提示 / 强制更新 / 更新公告 / App 下载地址。
3. 轮询设备 `logcat`，命中 `Hotfix 程序集加载完成` 即 PASS；命中 `启动失败|启动流程异常` 或超时则 FAIL（并打印关键日志）。
4. 新版本 bundle 是内容寻址命名（文件名带内容哈希），旧文件保留是回滚的前提；删除旧文件后，回滚切换指针会因引用的旧 bundle 缺失而校验失败。
5. ①设备上有同版本缓存（`pm clear` 后重试）；②`DefaultPackage.version` 指针没改；③下载的语言 tag 与当前语种不匹配；④本地/远端清单不一致（清缓存后重下）。
6. 发布台账：记录切指针的资源版本、发布时间、App 版本。**仅「发布」且仅本地目录模式**由 `WriteVersionHistory` 写入（`BuildUploader.cs:687-716`），同版本覆盖、新版本追加；客户端与回滚逻辑都不读它，是给人看的发布记录。外部命令模式不会生成。
