# MCPBridge

FairyGUI 编辑器插件。让外部程序（`fairygui-cli.exe`，或任何能读写文件的脚本）**通过文件队列驱动编辑器**：打开/保存组件、切控制器、跑 F5 预览、截图、发布 UI 包。

## 为什么需要它

FairyGUI 编辑器不提供对外的命令接口——它只认窗口里的鼠标点击。而这个插件运行在编辑器**进程内部**（Lua + xLua），可以直接调用 `CS.FairyEditor.*` 下的全部能力。

外部程序做不到这一点，它们只能读写文件。于是双方约定：**用目录传文件**。

```
外部程序                                    编辑器进程
────────                                 ─────────────
写 commands/<id>.json        ────────▶    插件每 0.1s 扫一遍
                                         读文件 → 执行 → 调编辑器 API
读 results/<id>.json         ◀────────    写回结果 → 删命令文件
```

## 目录结构

```
plugins/MCPBridge/
├── package.json              插件清单（name 必须保持 MCPBridge）
├── main.lua                  入口：定时器轮询 / 日志缓冲 / 热重载 / 退出清理
├── src/
│   └── command_handler.lua   41 个命令的全部实现
└── bridge/                   运行时通信目录（内容不进 git）
    ├── commands/             ← 外部写入命令
    ├── results/              ← 插件写回结果
    ├── screenshots/          截图输出
    ├── .alive                心跳时间戳，供外部判断插件在线
    ├── bridge_owner          当前持有队列的编辑器进程 PID
    └── cmd_audit.log         收到的每条命令原文留痕（排查命令格式用）
```

`bridge/` 下的运行时文件已在根 `.gitignore` 中忽略，只有 `bridge/README.md` 进版本库。

## 通信协议

**命令文件** `bridge/commands/<id>.json`：

```json
{"id": "cmd_3f5287b3", "action": "publish_package", "params": {"package_name": "Login"}}
```

**结果文件** `bridge/results/<id>.json`：

```json
{"id": "cmd_3f5287b3", "status": "success", "data": {"published": true, "package": "Login"}}
{"id": "cmd_3f5287b3", "status": "error",   "error": "package not found: Login"}
```

**关联键是文件名，不是 JSON 里的 `id`**——插件写结果时用的是命令文件的文件名。

一次调用的完整时序：

1. 外部程序把命令写进 `commands/`
2. 插件轮询发现它，原文追加到 `cmd_audit.log`
3. `CS.FairyEditor.JsonUtil.DecodeJson` 解析 → 转成 Lua table
4. 按 `action` 在 handlers 表里路由，执行
5. 结果手写 JSON（Lua 侧没有 json 库，序列化是自己实现的）落盘到 `results/`
6. 删掉命令文件

## 可靠性约定

三条不变量，改动 `poll` 时不得破坏：

- **结果文件的存在性 = 「已执行」标记**。轮询时若发现同名结果已存在，只补删命令文件、**不重跑**——防止崩溃或插件热重载后重复执行。
- **结果文件原子写**。先落 `.tmp` 再 `File.Move` 改名，外部程序不会读到写了一半的 JSON。
- **读失败 / JSON 解析失败都回 `status:"error"`**，不静默删命令——否则调用方会白等到超时。

注意第一条的**有效窗口是 10 分钟**（`results/` 的自动清理周期）。排查队列问题时不要手动删 `results/`，否则残留的命令文件会被重新执行。

## 运行时机制

| 机制 | 行为 |
|---|---|
| **轮询** | `CS.FairyGUI.Timers.inst` 每 0.1 秒一次，跑在编辑器主线程——所以 handler 里可以直接调编辑器 API，无需线程调度 |
| **单实例仲裁** | `bridge_owner` 存持有者 PID（写入后回读校验）。非持有者每 5 秒复查一次，持有者进程已死则接管。避免同工程开多个编辑器时互抢命令 |
| **心跳** | 每 5 秒写一次 `.alive` 时间戳；启动时立刻补写一次，避免冷启动窗口被误判离线 |
| **热重载** | 外部创建 `bridge/reload_signal` 文件即可让插件重新 `dofile` 命令处理器，无需重启编辑器（旧定时器回调靠 `_G` 里的回调 ID 比对自杀） |
| **自动清理** | 每 60 秒扫一次：`results/*.json` 与 `results/*.tmp` 保留 10 分钟、`screenshots/*.png` 保留 24 小时、`cmd_audit.log` 超 1MB 删除 |
| **日志缓冲** | 拦截全局 `fprint`，环形缓冲区保留最近 500 条，供 `get_logs` 命令读取 |
| **后台运行** | 每次轮询都重置 `UnityEngine.Application.runInBackground = true`——F5 预览模式会频繁覆盖该值 |

## 命令清单

共 41 个 action，以 `src/command_handler.lua` 里的 handlers 表为准。按用途分组：

**组件与文档**

`open_component` `preview` `save` `close` `get_selection` `get_component_info` `select_element` `search_tree` `activate` `reload`

**控制器与预览测试**

`list_controllers` `switch_controller` `start_test` `stop_test` `switch_device` `list_devices` `capture_preview` `screenshot`

**发布**

`publish_package` `publish_all` `publish_all_native` `open_publish_settings` `publish_dialog_button` `fire_toolbar`

**查询与日志**

`list_packages` `list_components` `get_logs` `clear_logs`

**编辑器 API 探针（13 个，非业务功能）**

`probe_plugin_api` `probe_publish` `probe_toolbar` `probe_publish_dialog` `probe_publish_dialog_ui` `probe_mainview`，以及 7 个 `dev_*`

> 探针是在没有文档的情况下摸编辑器 API 用的——它们靠猜属性名 + `pcall` 试错来枚举 `App` 对象上有什么。要查某个 API 是否存在，用它们比读反编译代码快。

## 发布为什么有两条路径

**单包**走裸 `PublishHandler`：

```lua
handler = CS.FairyEditor.PublishHandler(pkg, branch)   -- xLua 未暴露 New 静态方法，直接构造
handler:Run()
```

不走发布设置对话框，因为**对话框打开时就锁定了目标包**，模拟点击包列表节点改不了它（实测会发错包）。

**全包**走对话框的 `publishAll` 按钮——全包没有选包问题，且这是编辑器原生的并发管线，秒级完成。

两者都有同一个坑：`Run()` 是异步的，`isSuccess` 字段在返回时尚未更新。**完成判定只能看 `{包名}_fui.bytes` 的 mtime 是否变化**，变化后再留 3 秒等图集尾写。发布在途状态挂在 `_G.__mcpPendingPublish`，同一时间只允许一个发布。

## 安装与更新

1. 整个 `MCPBridge/` 目录放进 FairyGUI 工程的 `plugins/` 下
2. **目录名必须保持 `MCPBridge`**——`fairygui-cli.exe` 硬编码了 `plugins/MCPBridge/bridge` 这个路径，改名会让 CLI 往旧路径写、插件在新路径轮询，双方互相看不见
3. 打开编辑器，控制台出现 `[MCPBridge] 插件已启动` 即加载成功
4. **改完 Lua 必须重新加载**：改 `src/command_handler.lua` 可创建 `bridge/reload_signal` 热重载（重开编辑器当然也行）；改 `main.lua` 只能重开编辑器

## 开发

**查 API 签名**：编辑器本体是 IL2CPP 打包，没有托管 DLL 可查。本地权威是

- `Tools/FairyGUI-Editor-master/plugin/LuaAPI/`——每类型一个文件，813 个
- `Tools/FairyGUI-Editor-master/plugin/TsAPI/editor.d.ts`——全量 TS 声明

**加一个新 action**：

1. 在 `command_handler.lua` 写 `function CommandHandler.handleXxx(params, bridgePath)`，返回值会作为结果的 `data`
2. 在 `execute` 的 handlers 表里加一行 `["xxx"] = CommandHandler.handleXxx`
3. 重开编辑器
4. 调用侧不需要改任何 CLI——直接往 `commands/` 写 `{"action":"xxx","params":{...}}` 即可

**返回值约定**：handler 正常返回即 `status:"success"`，`error()` 抛错则被 `execute` 的 `pcall` 捕获为 `status:"error"`。

配套工具与工作流见仓库 `.claude/rules/ui/fgui-workflow.md`。
