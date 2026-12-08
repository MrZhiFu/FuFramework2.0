# 渠道 SDK 目录

构建时由 `BuildChannelSdk`（`Unity/Assets/Editor/FuFramework/Common/Build/Channel/BuildChannelSdk.cs`）把渠道配置里的 zip 解压到
`Unity/Assets/Plugins/Android/ChannelSDK/`，参与 Android 打包；构建结束 / 编辑器退出 / 编辑器启动时自动回滚删除。

## 路径语义
- 渠道 `m_sdkPackages` 里的路径**相对仓库根**（也支持绝对路径）。
- 例：`Tools/ChannelSdk/TestSdk/huawei-test.zip` → 仓库根下的该文件。

## zip 结构
- zip 根直接映射到 `Assets/Plugins/Android/ChannelSDK/`。
- 例：zip 根含 `huawei-test.aar` → 注入为 `Assets/Plugins/Android/ChannelSDK/huawei-test.aar`。
- 多个 zip 按配置顺序解压，同名文件后者覆盖。

## 测试 SDK 与真实 SDK
- `TestSdk/huawei-test.aar` 与 `huawei-test.zip` 入库，唯一权限 `com.fustudio.channel.HUAWEI_SDK_TEST`，用于验证注入机制。
- 真实渠道 SDK 不入库：按上面路径放置到本机即可。
- **哈希锁定**：`BuildBaseConfig` 渠道条目的 `m_sdkPackageHashes` 与 `m_sdkPackages` 同序；对应项非空即锁定，构建预检与注入前比对 SHA-256，不符即失败（错误里会给出期望/实际值）。仓库内测试包已锁定；更换真实 SDK 后，打开渠道编辑窗口点「按 SDK 包计算并填入哈希」重算并保存（命令行等价方式：`sha256sum <file>` 或 `Get-FileHash <file> -Algorithm SHA256`）。别把重算做成自动执行，否则锁定失去意义。
- 仅支持原生插件（AAR/JAR/Manifest）；含托管 DLL 的 SDK 本轮不支持（会触发重编译 / 域重载）。

## 清理
- 注入标记：`Unity/Logs/channel-sdk-active.json`（已在 git 忽略）。
- 标记存在即代表可能残留；编辑器启动会清理并记日志。
