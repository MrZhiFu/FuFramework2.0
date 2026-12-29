# FuFramework 踩坑记录索引

本文件是团队共享的 traps 索引，**进 git**。与个人自动记忆（`~/.claude/projects/.../memory/`）是两个不同的东西。

## 维护原则

1. **按业务域拆分**：规则写入对应 `traps-*.md`，**不写入本文件**。
2. **沿用目标文件体例**：框架规律写「违反」「必须」，诊断表写「症状」「先查」，详见 `traps-authoring.md`。
3. **禁止重复**：`rules/` 已覆盖的稳定约定不写进 traps。
4. **禁止记录会话上下文**：只记可迁移的工程规律，不记任务状态、待办、本次改动。

## Token 阈值清理规则

任一 `traps-*.md` 超过 5000 token 触发清理，顺序：合并相似 → 删除已被 rules 覆盖 → 通用规律迁入 `rules/`。

## feature-map 维护原则

只做「功能 → 文件路径」索引；**禁止写实现细节与业务结论**。

## 踩坑记录索引

| 文件 | 覆盖域 | 核心内容 |
|---|---|---|
| `traps-framework.md` | 框架通用机制 | 分发结束清空委托快照、缓存淘汰回调重入、双向映射空值残留、目录归属的路径段边界、扩展方法重载回退、备份恢复与在途写入、手动暂停与应用暂停独立恢复、委托并存双字典、Editor 反射三层炸点、Editor 面板反射跨线程集合复用内部锁、枚举解析配 IsDefined、同步回调后复核父子关系版本和池化实例登记、批量操作重入与独立快照、异步重启后旧回调隔离、探针统计互斥、FuLogger 前缀自动生成勿手写、常量收敛不碰区、优化前查调用方、文档漂移以代码为准、外部工具能力必须实测、JNI 跨帧引用、SRP 帧事件数组分配 |
| `traps-ui.md` | UI / FairyGUI | 诊断表：输入框与标签取值混淆、窗口重开残留提示、旧请求提前解锁重开窗口、开窗失败丢失入口、复用窗口残留选择、外图错位、共享下载与纹理驱逐、组件 XML 未导入、发布后手写代码遗留、事件未接线、插件批量保存误报、插件未重载、层级顺序、子对象取错、包不释放、ImportResource 按源文件后缀判定类型、包加载集合与磁盘不一致、FGUI 对象池归还不复位、遮罩图形重绘填充 alpha 不能为 0、反向遮罩镂空不能与同层可触摸遮罩叠加、镂空命中用 initiator 上溯、按所属层取 GetTop、UIModule.Get(string) 先判空、插件隔离自测踩坑、叠窗补拍闪帧、遮挡解除后模糊丢失、冻结背景残留上层提示 |
| `traps-network.md` | 网络 / 协议 | 诊断表：探活响应嵌套类型、消息没进注册表、导出器没重建、脚本不退出或误报成功、推送不触发、重连丢推送、终止通知丢失或被 RPC 取消影响、旧拨号误关新连接、断线提示消失或误弹、重试重复写入、断线后 RPC 挂起与重入、RPC 超时受暂停或帧率影响、重连误取消、推送与回包重复写入、ID 对不上、HTTPS 证书误放行、续传混入旧内容、大消息跨端解码、旧连接排队写入 |
| `traps-config.md` | 配置表 / Luban | 诊断表：表生成了但没类、手写文件消失、改模板无效、脚本乱码、缺列中止、服务端集合异常 |
| `traps-l10n.md` | 本地化 | 诊断表：清理失败误报成功、AOT 文案串行、同名枚举冲突、启动语言不一致、非法语种打断切换、切换失败丢词、并发切换、文案空白、不刷新、输入被清空 |
| `traps-tooling.md` | 工具链（Editor/CLI/探针） | 诊断表：外部命令管道阻塞、超时和长日志内存增长、sh 命令截断、自绘字段悬停提示丢失、网络异常逃逸（`Task.Wait` 抛 `AggregateException`）、`SocketException` 消息 NUL 尾巴、真机连 localhost（含 EmptyPkg 联调）、自定义 Inspector 下新字段不显示、CLI 端口回退、`execute_menu_item` 重发导致重复构建、`delayCall`/`update` 回调、Input System 重启警告、插件 defineConstraints、EditorWindow 窄宽度布局、Ensure 资产重建、MonoScript 过期导入（`GetClass()` 返回 null）、SRDebugger 忽略 EventSystem 警告（有意补丁，升级勿恢复）、hideFlags、OpenFolder、EditorWindow 同名成员 CS0114 与字符串误当样式名、IL2CPP 裁剪 Stopwatch 探针计时、PrintWindow 混帧与窗口标题全匹配、Android 远程 Profiler 端口与有效帧、GPU 计时可用性 |
| `traps-build.md` | 构建/打包/渠道 | 诊断表：构建路径与程序集摘要、停机结果传递、NuGet 条件构建与传递依赖审计、CI 工作区路径与参数引用、CI 请求 JSON 转义、bundle 命名内容寻址（否则覆盖旧文件、回滚失效）、AOT 补充元数据池与裁剪池（含 HybridCLR 长任务勿经 CLI）、上传白名单与发布指针、上传回读校验、Debug/Release 两阶段构建与续跑、渠道身份/签名/SDK/图标/宏、EmptyPkg、PkgAndRes/EmptyPkg 走 HostPlay 断网不可启动、部分首包标签须与收集组 AssetTags 一致、资源包名常量与收集器 PackageName 一致性、平台下载调参需重新出包、平台编号由 BuildTarget 派生须与运行时 PlatformName 一致、窗口与 BuildRunner 两套校验需同步、YooAssetSettings 脚本引用丢失（`m_Script: 0`）、versionCode 锁定与还原、CDN 版本目录语义、回滚面板与 CLI 都只允许已上传版本、versions.json 状态与先记录后切指针、资源加密（Bundle Builder 的 EditorPrefs 选择不生效、WebGL 无 AES 用 XOR、换密钥需重出包）、存档加密密钥构建期注入与稳定性、灰度发布（gray 不切主指针、ratio=0 急停、salt 稳定性、配置缓存时间戳、PkgOnly 不参与）、下拉标签与值数组必须同序、程序集改名需迁移 SerializeReference 资产 asm 字段、热更入口被误裁剪时核对首次编译和保留名单 |

## 其他索引

| 文件 | 用途 |
|---|---|
| `traps-authoring.md` | **写作规范**：准入三问、体例、清理阈值（写 traps 前必读） |
| `feature-map/_index.md` | 功能 → 文件地图的域路由入口 |
