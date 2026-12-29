# 08 · CLI 是怎么认出新命令的（工具注册机制）

> 本篇范围：`unity-cli raw device_script_execute` 这一行，命令名是从哪来的；为什么改 Unity 侧就能扩展 CLI；添加自定义工具的四条硬约束；以及"名字被占用"这个只在特定组合下才暴露的坑。

---

## 一、What：一条命令要过两道门

```
你敲：unity-cli raw device_script_execute --params-file p.json
              │
              ▼
       ① CLI 侧校验：这个名字在我的工具清单里吗？   ← 不在 → INVALID_ARGUMENT: Unknown tool
              │ 在
              ▼
       ② 发帧给 bridge → bridge 侧找到对应处理者     ← 找不到 → Unknown command type
              │
              ▼
          执行 → 返回结果
```

两道门都要过。第 ① 道门是关键——**清单从哪来**决定了"能不能扩展"。

---

## 二、Why：清单来自 bridge，所以 Unity 侧说了算

### 2.1 清单是怎么取的

CLI 的源码（`src/app/runner.rs`）里，工具清单来自一次"向编辑器要"的调用，**只有连不上编辑器时才回退到内置的 154 条**：

```rust
match discovery::discover_tool_specs(&config).await {
    Ok(tools) => Ok(tools),
    Err(error) if … Unreachable … => Ok(discovery::builtin_tool_specs()),   // 离线兜底
    Err(error) => Err(error),
}
```

而 bridge 那边，这个请求落到 `list_tools`：

```csharp
["list_tools"] = command => Success(command, new { tools = CustomToolRegistry.Current.Describe() }),
```

`CustomToolRegistry` 扫的是**带 `[UnityCliTool]` 特性的公开静态方法**。

### 2.2 一个能自证的实验

| 实验 | 结果 | 说明 |
|---|---|---|
| 断开编辑器，`unity-cli tool list` | 照样输出 154 条 | 有内置兜底清单 |
| 加一个合法的 `[UnityCliTool]` | 变成 155 条 | 清单确实来自 bridge |
| 加一个与内置重名的 | 仍 154 条 | 被"保留名"规则挡掉 |

第二条是最直接的证明：**只要在 Unity 侧加一个合法方法，CLI 立刻认识这个新名字**。

### 2.3 这意味着什么

不需要定制 CLI 二进制才能扩展。Unity 侧注册即可。这也是本项目选择"bridge 改本地嵌入包"的根本原因——Git 依赖是只读缓存，改不了；改成嵌入包后可以随意加工具。

---

## 三、How：四条硬约束与三个坑

### 3.1 四条硬约束

| # | 约束 | 违反的后果 |
|---|---|---|
| 1 | `public static`、**同步**、非泛型、不返回 `Task`/`IEnumerator` | 注册被拒（Console 一条 warning） |
| 2 | 名字必须匹配 `[a-z][a-z0-9_]*` | 注册被拒 |
| 3 | 不能与路由表 / 内置名重名 | 注册被拒：`name is reserved by a builtin tool` |
| 4 | 参数只支持 `string`/`bool`/`int`/`long`/`float`/`double`/枚举 | 生成的 schema 不对，调用时参数校验失败 |

约束 4 的直接后果：**不能用一个 `JObject` 参数接全部参数**，必须把每个参数显式列成简单类型。

我们的实现就是这样展开的（`Editor/Tools/ScriptExecutionTools.cs`）：

```csharp
[UnityCliTool("device_script_execute", Description = "编译 C# 探针并投递到真机执行…")]
public static object DeviceScriptExecute(
    string code,
    string class_name = null,
    string method_name = null,
    bool capture_logs = true,
    int timeout_ms = 0,
    string host = null,
    int port = 0)
{
    var parameters = new JObject { ["code"] = code };
    if (class_name != null) parameters["class_name"] = class_name;
    ...
    return DeviceScriptExecutionHandler.Execute(parameters);   // 到这才恢复成 JObject
}
```

参数名用下划线（`class_name`）是因为**它就是 CLI 侧的 JSON 键名**，必须逐字对齐。

### 3.2 坑一：名字以 `_` 开头 → 静默不注册

第一次验证"自定义工具通道是否可用"时，我起名叫 `__custom_probe`，结果 `tool list` 还是 154 条、`raw` 报 Unknown tool。

一度误判为"自定义工具通道是关闭的"。

真实原因：`CustomToolRegistry` 的校验

```csharp
if (name.Length == 0 || name[0] < 'a' || name[0] > 'z' || …)
    throw new ArgumentException("name must match [a-z][a-z0-9_]*");
```

`__custom_probe` 以 `_` 开头，第一条就命中 `name[0] < 'a'`。改成 `probe_channel_check` 后立刻通过。

**教训**：注册失败只在 Console 留一条 warning，不报错、不中断。**验证新工具时，第一件事是回 Console 看有没有 `Cannot register`。**

### 3.3 坑二：同时注册到路由表 → 被当成保留名

先实现阶段，我把两个命令同时加进了 `BridgeCommandRouter.Handlers`（为了走异步路径），又加了 `[UnityCliTool]`。结果：

```
[unity-cli-bridge][CustomTools] Cannot register 'script_execute': name is reserved by a builtin tool
[unity-cli-bridge][CustomTools] Cannot register 'device_script_execute': name is reserved by a builtin tool
```

因为"保留名"= `BuiltinToolNames.Names` + `BridgeCommandRouter.RegisteredCommandTypes`：

```csharp
Current = new CustomToolRegistry(TypeCache.GetMethodsWithAttribute<UnityCliToolAttribute>(),
    BuiltinToolNames.Names.Concat(BridgeCommandRouter.RegisteredCommandTypes));
```

路由表里注册过的名字，也算保留名。**两条路只能选一条**，最终删掉了路由表里的条目。

### 3.4 坑三：同名命令在 `list_tools` 里不出现，但 `raw` 可能仍能调

这里有个容易混淆的地方：

- `list_tools` 返回的是 **custom tools**（`[UnityCliTool]` 扫描结果）
- 路由表（`Handlers` 字典）里注册的命令**不在**这个列表里

所以两种注册方式的可观测性完全不同：

| 注册方式 | 出现在 `tool list` | CLI `raw` 能调 | 支持 async |
|---|---|---|---|
| 路由表 `Handlers` | ❌ | ❌ | ✅ |
| `[UnityCliTool]` | ✅ | ✅ | ❌ |

**"能跑"和"CLI 能调"不是一回事**——这是本项目在这件事上最容易走错的地方。

### 3.5 加一个新工具的最小流程

1. 在 `Editor/Tools/` 下新建一个 `public static` 方法，打 `[UnityCliTool("小写蛇形名")]`
2. 参数全部用简单类型，名字与 CLI 侧 JSON 键一致
3. 重开编辑器（或等域重载）
4. `unity-cli tool list | wc -l` 数量 +1，`grep` 到新名字
5. Console 里**没有** `Cannot register` 警告
6. `unity-cli raw <名字> --json '{…}'` 能调通

第 5 步不能跳——这是唯一能发现"注册失败但没报错"的地方。

---

## 四、自测（随学随考）

### 题目

1. `unity-cli raw xxx` 报 `Unknown tool`，说明问题出在 PC 侧还是 Unity 侧？
2. 断开编辑器 `tool list` 仍有 154 条，说明什么？
3. 名字以 `_` 开头会怎样？怎么发现？
4. 为什么同一个命令不能同时注册进路由表和 `[UnityCliTool]`？
5. 路由表注册的命令，`unity-cli raw` 能调吗？为什么？
6. 加完新工具后，验证清单有哪几步？

### 答案

1. 报 `Unknown tool` 是 **CLI 侧**校验失败——这个名字不在它拿到的清单里。说明要么 Unity 侧没注册成功，要么注册成功但名字不合法（清单里没有它）。
2. 说明 CLI **有内置的兜底工具清单**（154 条），连不上编辑器时会用它。所以"`tool list` 能列出"不代表"编辑器连上了"。
3. 注册被拒，只在 Console 留一条 `Cannot register 'xxx': name must match [a-z][a-z0-9_]*` 的 warning，工具名不会出现。发现方式是看 Console，或用 `tool list | wc -l` 对比数量。
4. 因为路由表里的名字会被算进"保留名"（`BuiltinToolNames.Names.Concat(RegisteredCommandTypes)`），自定义工具注册时发现重名就拒绝注册。
5. **不能。** `unity-cli` 的工具清单只来自 `list_tools`，而 `list_tools` 返回的是 `CustomToolRegistry.Describe()`——只有 `[UnityCliTool]` 扫描出来的方法，路由表注册的不在其中。
6. ①`tool list | wc -l` 数量 +1；②`grep` 能搜到名字；③Console 没有 `Cannot register` 警告；④`raw <名字>` 实际调用一次拿到预期结果。

> 全系列完。回到 [README](README.md) 看看篇目之间的关联，或直接上手：`bash .claude/fu-device-probe.sh check`。
