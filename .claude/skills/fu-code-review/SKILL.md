---
name: fu-code-review
description: FuFramework 代码评审清单：六关扫描——五条铁律、三项机械检查、风格、traps、范围与复用、缺陷导向（调用方破坏/数据风险/规模/验证闭环/健壮性横切）。提交前、评审 PR、或自查改动时使用。
---

# FuFramework 代码评审

按顺序过六关。每关给出**具体证据**（文件:行号），不要只说"通过"。

## 第 1 关：五条铁律（阻塞项）

| 检查 | 怎么查 |
|---|---|
| 无原生 `Task` | grep `\bTask\b`（排除 `UniTask`），看 `using System.Threading.Tasks` |
| 无协程 | grep `IEnumerator` / `StartCoroutine` / `yield return` |
| 无 LINQ | grep `using System.Linq`；`.Where(` / `.Select(` / `.Any(` / `.FirstOrDefault(` |
| 运行时无反射 | grep `Type.GetType` / `GetMethod` / `Activator.CreateInstance` / `GetField` / `Assembly.Load` / `GetAssemblies` / `.GetType` / `Invoke`（Editor 程序集豁免）。按 `.claude/rules/coding/coding-standards.md` 第 4 条逐处核对位置、目标和用途，不跳过启动文件。根据接收者类型区分反射调用与普通委托的 `Invoke`。 |
| 异步链有所有者 | 每个 `async UniTask` 方法的调用方是否持 Token；API 的 `CancellationToken` 是否必传无默认值 |

**任一违反 = Critical，必须修。**

## 第 2 关：三项机械检查（原 check-style.ps1 移交）

1. **私有字段必须 `m_` 前缀**——不是 `_` 前缀。正则：`^\s*(private|protected)\s+\S+\s+(_\w+)`
2. **`UniTask`/`UniTaskVoid` 方法必须有 `Async` 后缀**。按 `.claude/rules/coding/coding-standards.md`「命名」节的「HandleBaseExtensions.ToUniTask 命名例外」逐一核对签名和用途。不得按目录、文件、方法名或扩展方法类别整体跳过。
3. **手写枚举必须有 `E` 前缀**（Luban/Proto/FGUI 生成代码豁免）。

## 第 3 关：风格（rules/coding/coding-standards.md）

- Tab 缩进（不是空格）
- 按 `coding-standards.md` 核对 Allman 大括号换行、空方法体同行、相邻赋值列对齐和逻辑段空行
- 中文 XML 注释，`<summary>` 换行，`<param>`/`<returns>` 完备；成员之间空一行
- 未使用的 `using` 清理（逐个文件检查，`partial` 各分部文件不共享 `using`）
- 访问修饰符显式
- 无魔法数字/字符串
- 单文件 ≤ 500 行
- 文件末尾带换行（`insert_final_newline = true`；Rider 保存删掉换行产生的 diff 不是缺陷）

## 第 4 关：项目 traps 复核

读对应域 `.claude/memory/traps-*.md`，逐条对照本次改动。尤其：

- 事件订阅是否成对退订
- 对象池归还是否复位字段
- 资源/网络异步是否传了 Token

## 第 5 关：范围与复用

- 有没有顺手改了无关代码（超范围发现只报告，改不改由用户裁决——见 `CLAUDE.md`「超出范围也要看」）
- 新方法/类是否符合单一职责、边界干净、依赖单向
- 同一逻辑第三次出现是否抽了公共方法
- 该复用的有没有复用：代码库已有 helper / 模块 / 引擎 API 却手写了（对照 `CLAUDE.md`「简洁优先」的梯子）——点名现成路径

## 第 6 关：缺陷导向（行为与调用方）

规范过了不等于能用。站在"它坏了谁会被呼起来"的视角查：

1. **Bug**：错误结果、崩溃、漏掉的边界（空/零/末项/取整/时区）；**改动破坏了没改到的调用方**——签名、返回值、行为变了就 grep 全部调用方核对；只修了一个调用点而共享函数还是错的。
2. **数据风险**：异常被吞、写入顺序错、无事务/无回滚、资源泄漏（订阅/池化/句柄未释放——对照第 4 关 traps）。
3. **规模**：单机没问题的写法，多人/多进程/大数据量就坏——check-then-write 竞态、每帧 O(n²)、只增不减的列表、每对象一次查询。
4. **验证闭环**：改动声称的行为是否有对应验证（编译通过 ≠ 行为正确；有单测跑单测，没有则说明用什么方式确证过）。
5. **健壮性横切形态**（按改动内容选查，不适用则跳过并注明）：
   - **异步竞态与取消补偿**——关窗/取消打断阻塞标记或计数时，等待方是否被解锁（必须补发完成事件）；打断时队列是否清理。遍历集合前是否快照、循环体内是否 await。
   - **悬挂引用与状态复位**——对象归还池后，持有它的引用是否清空（防悬挂）；复用前字段是否复位（对照第 4 关「池归还复位」，不重复展开）。
   - **幂等与重复进入**——同一窗口/流程重复进入是否安全；关掉立即再开是否竞态（状态残留/双订阅）。
   - **数据链三层核对**——显示异常时逐层对照：显示值、缓存值、配置表原始值三层顺序比对，定位出错层（取数方式见 `rules/tooling/runtime-profiling.md`）。
   - **断线重连推演**——涉及网络收发的改动，推演「收发中、断线、重连、补发」四阶段全链（对照 `.claude/memory/traps-network.md` 重连各条）。

## 输出格式

```
## 评审结果

### Critical（必须修）
- 文件:行 — 问题 — 建议

### Important（应该修）
- ...

### Minor（可延后）
- ...

### 通过项
- 五条铁律 / 三项机械检查 / 风格 / traps / 范围与复用 / 缺陷导向
```

**非平凡 finding 用四段式**（每段一两句），让用户能判断优先级：

```
N. **标题**（文件:行）
   - 是什么: 这段代码想做什么
   - 问题: 什么输入/场景 → 什么错误结果
   - 修法: 最小修复，优先能删代码的修法
   - 不修的后果: 用户实际会看到什么
```

**不要为了显得有用而编造问题**；也不要因为"看起来没问题"就说通过——每关必须真的查。
