---
paths:
  - "**/*.cs"
---

# 注释约定

本文件与 `coding/coding-standards.md` 共同构成编码规范（原 `Docs/代码风格规范.md` 已并入并删除）；注释细则以本文件为准。

FuFramework 的注释以 XML 文档注释为绝对主导，覆盖度远超常规项目。**全部中文**，无一例外。

## XML 文档注释（`///`）

`<summary>` 标签**后面必须换行**，内容可以一行也可以多行，`</summary>` 单独占一行；**禁止 `/// <summary>text</summary>` 单行写法**。
这里说的"三段式 / 三行式"指的就是开标签后换行的格式（不是汇报用的"意图 / 现状 / 案例"三段式），但内容不限制行数。

**错误（开标签后未换行，禁止）：**

```csharp
/// <summary>热更代码入口</summary>
/// <summary>启动入口</summary>
public static class HotfixLauncher
```

**正确（开标签后换行，内容一行或多行均可）：**

```csharp
/// <summary>
/// 热更代码入口
/// </summary>
public static class HotfixLauncher
{
    /// <summary>
    /// 启动入口
    /// </summary>
    public static async UniTask MainAsync()
}
```

```csharp
/// <summary>
/// 手指引导界面：支持 Position/GObject/ViewURLPath/ScenePosition/Jump 五种定位；
/// 强制引导显示镂空遮罩并等待点击目标，弱引导透传任意点击结束。
/// </summary>
public partial class WinGuidance : WinBase
```

**覆盖范围**：每个类、方法、属性、字段、枚举成员都要有 `<summary>`，**包括私有方法**；生成代码（`AutoGen/**`、`*.Gen.cs`）按 `coding-standards.md` 豁免。

## `<param>` / `<returns>` 必须完备

每个方法的**每个参数**都要有 `<param name="...">`，所有非 `void` 返回都要有 `<returns>`。这两个标签允许单行形式。丢弃参数 `_` 也要注明未使用。**有参数缺 `<param>`、有返回值缺 `<returns>` 都算违规**；编译器不会报错，必须人工或 grep 检查。

**错误（缺 `<param>` / `<returns>`）：**

```csharp
/// <summary>
/// 引导组是否已完成
/// </summary>
public bool IsGuideCompleted(int guideId) => m_completedGuideIds.Contains(guideId);
```

**正确：**

```csharp
/// <summary>
/// 请求使用道具
/// </summary>
/// <param name="itemId">道具ID</param>
/// <param name="count">道具数量</param>
/// <returns>是否使用成功</returns>
public async UniTask<bool> RequestUseItemAsync(int itemId, long count = 1)
```

**成员之间空一行**：类、结构体、接口、枚举里的每个成员（字段、属性、枚举成员、方法、构造等）自成一块，与上一个成员之间空一行；注释块紧跟在自己的成员上，不要贴在上一个成员后面。命名空间/类开头的第一个成员紧贴 `{` 后，不加空行。

```csharp
/// <summary>
/// 手指引导界面（WinGuidance）参数对象。
/// </summary>
public sealed class GuidanceData
{
    /// <summary>
    /// 定位模式。
    /// </summary>
    public EGuidanceMode Mode { get; private set; }

    /// <summary>
    /// 是否弱引导（透传）。
    /// </summary>
    public bool IsWeak { get; set; }
}
```

```csharp
/// <summary>
/// 白
/// </summary>
White = 1,

/// <summary>
/// 黑
/// </summary>
Black = 2,
```

## 注释措辞用大白话

避免术语黑话（"基准"、"节流落盘"、"持久化"、"载入"），改为直白描述并写清**具体用途**：写"上次保存的 Xxx 记录"、"攒够间隔才写进本地存档"、"下次打开游戏时用来检测时间作弊"，不写"跨会话恢复基准"、"节流持久化"。

判断标准：把注释读给不熟悉实现的同事听，他能直接知道"这个字段/方法存什么、给谁用、什么时候用"；如果只是把英文术语或类名翻成中文，就不算写清用途。

## 行注释（`//`）

仅用于方法体内的简短说明。固定形态：

| 用途 | 写法 |
|---|---|
| 占位/示例 | `// Example:Subscribe<XxxEventArgs>(OnXxxEventHandler);` |
| 待完成 | `// TODO：刷新逻辑` |
| 格式保护 | `//@formatter:off` / `//@formatter:on` |
| ReSharper 抑制 | `// ReSharper disable once CheckNamespace`（每个文件 namespace 前都要有） |

## 过时注释的四类残留（改代码后必查）

1. **旧命名残留**——被更名/重构掉的类型名、目录名、旧 API 签名。
2. **已删除功能的描述**——搜被删功能的关键词（开关/字段/方法名），注释还在讲它怎么用。
3. **悬空注释块**——删了字段/成员后残留的 `/// <summary>` 孤立块。
4. **语义漂移**——措辞与现行结构不符（如"基类 abstract"但已接口化、"覆盖默认值"但参数层已删）。

这四类不会被编译器发现，只能靠 grep + 逐条判定。

## 何时写、何时省

- **必写**：所有类型与成员声明（XML）、非显然的分支意图、算法不直观处。
- **可省**：显而易见的类型声明内部逻辑、自解释的一行实现。
- **禁止**：复述代码字面意思的注释（`// 加一`）；英文注释；过期未更新的注释（改代码必同步改注释）。
- **`<summary>` 保持简洁**：只写这个类型/成员是什么、做什么，不把汇报用的三段式长文塞进注释；背景、取舍与案例放模块 README 或学习文档。

## 提交前自查（格式项）

改动手写 `.cs` 后执行，命中必须修正（只在被改文件范围内检查）：

```bash
# 1. 单行 summary（必须为零）
grep -n "/// <summary>.*</summary>" <改动的 .cs 文件>

# 2. 列出所有方法签名，逐个核对其上方是否 param/returns 完备
grep -n "public \|private \|protected \|internal " <改动的 .cs 文件>
```

第 1 条命中即违规，没有例外；第 2 条重点查带参数、带返回值的方法是否漏了 `<param>` / `<returns>`。
