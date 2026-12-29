# 真机脚本探针（DeviceProbe）

[客户端文档首页](../../README.md) · [技术教程](../../README.md#技术教程)

> 面向小白的系列自学资料。每篇都从 **What（是什么）→ Why（为什么这样设计）→ How（真实代码怎么走）** 三个维度展开，
> 每篇末尾附自测题与答案，方便随学随考。
> 内容基于仓库真实代码，可边读边对照：设备侧在 `Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/`，
> PC 侧在 `Unity/Packages/com.akiojin.unity-cli-bridge/Editor/Handlers/`。

## 它解决什么问题

一句话：**让一段临时写的 C# 在手机上的游戏进程里跑起来，把结果带回来**——不用改代码、不用重新出包、不用重启游戏。

和它相对的是编辑器的 `eval_csharp`：同样是"临时跑一段 C#"，但只能在 Unity 编辑器里用。真机上的 IL2CPP、代码裁剪、真实帧率，编辑器都模拟不出来（第 2 篇）。

## 篇目导航

| 篇 | 主题 | 关键词 |
|----|------|--------|
| [01 · 一条探针的一生](01-一条探针的一生.md) | 全景数据流 | 命令行 → bridge → Roslyn → TCP 6500 → Assembly.Load → 反射调用 → JSON 回传 |
| [02 · 为什么需要真机探针](02-为什么需要真机探针.md) | 编辑器与真机的差距 | Mono vs IL2CPP、代码裁剪、HybridCLR 解释执行、四条通道怎么选 |
| [03 · 协议：长度前缀与信封](03-协议-长度前缀与信封.md) | 帧格式 | 4 字节大端长度、为什么不能靠换行分隔、8MB 上限、请求/响应字段表 |
| [04 · PC 侧：Roslyn 编译](04-PC侧-Roslyn编译.md) | 源码变 DLL | 注入 using、补充程序集引用、CSharpCompilation、Emit、CS0246 |
| [05 · 设备侧：加载与反射](05-设备侧-加载与反射.md) | DLL 怎么跑起来 | `Assembly.Load(byte[])`、找入口方法、`Invoke`、为什么这是铁律唯一豁免 |
| [06 · 同步的代价](06-同步的代价.md) | 为什么只能同步 | 自定义工具签名限制、主线程、同进程自测死锁 |
| [07 · 手写 JSON 序列化](07-手写JSON序列化.md) | 没有 Newtonsoft 怎么办 | 热更程序集没有 JSON 库、匿名类型、深度限制、`(null)` |
| [08 · CLI 是怎么认出新命令的](08-CLI是如何认出新命令的.md) | 工具注册机制 | `list_tools`、`[UnityCliTool]`、四条硬约束、保留名冲突 |

## 使用建议

- **学习路线**：01（全景）→ 02（为什么要它）→ 03（协议）→ 04/05（两端实现）→ 06/07（两个坑）→ 08（怎么被 CLI 发现）。
- **先做题再对答案**：答错就回到对应小节重读，别直接看答案。
- **边读边对照代码**：每篇第三节都给了真实文件路径与关键行。
- **想动手**：`bash .claude/fu-device-probe.sh check` 先自检链路，再 `run <探针.cs>`。

## 术语约定（贯穿全篇）

- **探针**：一段临时写的 C# 类，有个公开静态无参方法作为入口。
- **PC 侧**：Unity 编辑器进程。负责编译探针、把 DLL 投递出去。
- **设备侧**：手机上运行的游戏进程。负责加载 DLL、执行、返回结果。
- **bridge**：`unity-cli` 在 Unity 侧的 TCP 服务，端口 6400 起；配置端口被占用时会自动回退（2026-12 实测为 6401），实际值见 `~/.unity-cli/editors/<pid>.json`。
- **探针服务**：我们在设备侧加的那个监听 6500 端口的组件（`DeviceProbeServer`）。

## 相关文档

- 操作手册：`.claude/skills/fu-device-probe/SKILL.md`
- 协议与限制：`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/README.md`
- 工具扩展机制：`.claude/rules/tooling/unity-cli.md` 的「扩展工具集」小节
