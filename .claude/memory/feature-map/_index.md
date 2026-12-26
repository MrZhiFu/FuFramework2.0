# 功能地图 · 域路由

需求关键词 → 读哪个域文件。**只做索引，不写实现细节。**

| 域文件 | 覆盖 | 典型关键词 | 诊断文档（相对 `.claude/memory/`） |
|---|---|---|---|
| `framework-core.md` | 框架基座与通用机制 | 模块、生命周期、事件、定时器、对象池、存储、存档、音效、场景、URP、渲染、画质、下载、实体、引导、红点、FSM、流程 | `traps-framework.md` |
| `config.md` | 配置表体系 | 配置表、Luban、生成、表结构、枚举、分组 | `traps-config.md` |
| `network.md` | 网络与协议 | 协议、proto、消息 ID、连接、重连、推送 | `traps-network.md` |
| `ui.md` | 界面体系 | 界面、面板、FairyGUI、组件、图集、UI 层级、背景模糊、抓屏 | `traps-ui.md` |
| `localization.md` | 多语言 | 本地化、翻译、语种、L10n | `traps-l10n.md` |
| `launch.md` | AOT 启动链 | 启动、热更加载、资源初始化、进度条、相机栈、着色器预热 | `traps-framework.md` |
| `build.md` | 打包与热更产物 | 打包、出包、APK、AAB、热更复制、AOTCode、资源包、着色器变体收集、BuildProduct、输入处理弹窗 | `traps-build.md` |

启动域按问题补读对应文档，资源包看 `traps-build.md`，网络看 `traps-network.md`，本地化看 `traps-l10n.md`。编辑器、CLI、脚本和设备探针另读 `traps-tooling.md`。完整索引见 `.claude/memory/MEMORY.md`。

**定位顺序**（三档流强制）：先读本索引定位域 → 读域文件拿到文件路径 → 再精读代码。**禁止盲搜全仓。**

新增域时在此表加一行（索引是域路由的单一入口）；域文件内部按「功能 → 路径」组织。
