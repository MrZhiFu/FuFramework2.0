# 06 · 本地 CDN 验证链路

> 本篇范围：在**不接真实 CDN**的情况下，用自己电脑模拟一台服务器，把"构建 → 上传 → 启动下载 → 热更成功"整条链跑通。
> 对应工具：`Tools/HttpCDN/stage-empty-pkg.ps1`、`Tools/HttpCDN/miniserve.exe`、`.claude/fu-empty-pkg-accept.sh`。

---

## 一、What：三件套让电脑冒充 CDN

| 组件 | 角色 |
|---|---|
| `stage-empty-pkg.ps1` | 把构建产物目录复制到 `Tools/HttpCDN/CDN/{平台}/v{主.次}/`，并生成 `RemoteUpdateConfig.json` |
| `miniserve.exe` | 一个静态文件服务器，把 `Tools/HttpCDN/` 目录当 Web 根，监听 8080 |
| `adb reverse tcp:8080 tcp:8080` | 把**真机**的 `127.0.0.1:8080` 转发到 **PC** 的 8080 |

为什么需要 `adb reverse`：手机上的 `127.0.0.1` 指手机自己。包里的配置写的是 `http://127.0.0.1:8080/...`，只有把手机的 8080 反向转发到 PC，设备上的游戏请求才能落到 PC 的 miniserve。

---

## 二、How：手动跑一遍

### 2.1 第一步：stage（复制 + 生成配置）

```bash
powershell -NoProfile -File Tools/HttpCDN/stage-empty-pkg.ps1 \
    -ResourceDir "Unity/Bundles/Android/DefaultPackage/2026-12-06-150957867" \
    -Platform Android
```

参数说明（脚本头 `param` 块）：

| 参数 | 必填 | 说明 |
|---|---|---|
| `-ResourceDir` | ✅ | 构建产出的版本目录（第 2 篇的 `Bundles/.../{版本}/`） |
| `-Platform` | 默认 `Android` | 目标平台目录 |
| `-AppVersion` | 默认读 `ProjectSettings.asset` 的 `bundleVersion` | 决定目标目录 `v{主.次}`；如 `-AppVersion 2.1.3` → `v2.1/`（只取前两段） |
| `-CdnRoot` | 默认 `Tools/HttpCDN/CDN` | 输出根 |
| `-NoUpdateTips` | 开关 | 生成 `ShowUpdateTips: false`，自动化跳过人工点"更新" |

> 脚本在复制前会**先删除目标 `v{主.次}/` 目录再重建**（`Remove-Item -Recurse; New-Item`），因此该目录始终是"本次构建的完整快照"，不会残留上一次的文件。上传器在本地模式下也采用同样的"清空重建"语义。

跑完后得到：

```
Tools/HttpCDN/CDN/Android/
├── RemoteUpdateConfig.json     ← 生成的配置
└── v1.0/                       ← 复制的资源（被 .gitignore:69 忽略）
    ├── DefaultPackage.version
    ├── DefaultPackage_{版本}.bytes
    ├── DefaultPackage_{版本}.hash
    └── defaultpackage_*.bundle
```

生成的配置内容（默认参数）：

```json
{
  "ForceUpdate": false,
  "ShowUpdateTips": true,
  "UpdateAnnouncement": "A new version is available.",
  "AppDownloadUrl": "http://127.0.0.1:8080",
  "ResDownloadUrl": "http://127.0.0.1:8080/CDN/Android/{0}/",
  "ResDownloadBackupUrl": "http://127.0.0.1:8080/CDN/Android/{0}/"
}
```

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

### 2.4 一键版：`fu-empty-pkg-accept.sh`

`.claude/fu-empty-pkg-accept.sh` 把上述步骤串起来，并自动断言结果：

```
1. 取最新 EmptyPkg 产物（APK + 资源目录）
2. 空包语义守卫：unzip -l APK | grep 'assets/yoo/DefaultPackage/.*\.bundle$' 必须为 0
3. stage（-NoUpdateTips）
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
| 设备请求 404 | 资源放进了子目录，或目录名不是 `v{主.次}` | 资源必须**扁平**放在 `CDN/{平台}/v1.0/` 下 |
| `启动失败：RemoteUpdateConfig：... Received no data in response` | 设备连不上 PC 的 miniserve | `adb reverse tcp:8080 tcp:8080`；确认 miniserve 在 8080 且 `curl` 200 |
| 弹"发现新版本"卡住，自动化不继续 | `ShowUpdateTips: true` 等人点 | 用 `-NoUpdateTips` 重新 stage |
| 启动报"CDN 根地址为空（EnvironmentConfig 未配置）" | 包构建时所选环境没有 CDN 根 | 检查 `BuildBaseConfig.asset` 的环境定义 |
| 改了资源但设备上没变化 | 设备上已有同版本缓存，或版本指针（线上版本号）没变 | `pm clear` 清数据；确认 CDN 上 `DefaultPackage.version` 已更新 |

> `.gitignore:69` 忽略 `/Tools/HttpCDN/CDN/*/v*/`——因为版本目录里有十几 MB 的 bundle，不能进仓库；而 `RemoteUpdateConfig.json` 这个几百字节的小配置**有意入库**（`2026-12-06-empty-pkg-design.md:56`），供新克隆的仓库开箱对照。

---

## 四、自测（随学随考）

### 题目

1. 为什么设备请求 `127.0.0.1:8080` 之前必须先 `adb reverse`？
2. `stage-empty-pkg.ps1` 做了哪两件事？
3. 验收脚本怎么判断"热更成功"？
4. 为什么 `RemoteUpdateConfig.json` 入库，而 `v1.0/` 下的资源不入库？
5. 设备上资源没更新，除了 CDN 没发布，还有哪些可能？

### 答案

1. 设备的 `127.0.0.1` 是设备自己。`adb reverse tcp:8080 tcp:8080` 把设备的 8080 反向映射到 PC 的 8080，游戏请求才能落到 PC 上的 miniserve。
2. ①按平台/版本把资源目录复制到 `CDN/{平台}/v{主.次}/`；②生成 `RemoteUpdateConfig.json`（含下载基址，`-NoUpdateTips` 时关闭更新提示）。
3. 轮询设备 `logcat`，命中 `Hotfix 程序集加载完成` 即 PASS；命中 `启动失败|启动流程异常` 或超时则 FAIL（并打印关键日志）。
4. 资源目录里有十几 MB bundle，进仓库会显著膨胀且可重复生成；配置 JSON 只有几百字节，是"下载地址"的默认参考，入库方便对照与诊断。
5. ①设备上有同版本缓存（`pm clear` 后重试）；②`DefaultPackage.version` 指针没改；③下载的语言 tag 与当前语种不匹配；④本地/远端清单不一致（清缓存后重下）。
