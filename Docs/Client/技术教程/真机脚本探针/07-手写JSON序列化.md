# 07 · 手写 JSON 序列化（没有 Newtonsoft 怎么办）

> 本篇范围：设备侧为什么不能用现成的 JSON 库；手写的序列化器怎么按类型分流；为什么"匿名类型"会退化成一行字符串；以及日志字段放错层级被静默丢弃的那次事故。

---

## 一、What：一个 244 行的序列化器

`Hotfix/Framework/DeviceProbe/DeviceProbeJson.cs` 只有一个公开方法：

```csharp
public static string Serialize(object value)
{
    var sb = new StringBuilder(256);
    Write(sb, value, 0);
    return sb.ToString();
}
```

`Write` 按类型分流，命中哪条走哪条：

| 值是什么 | 输出 |
|---|---|
| `null` | `null` |
| `string` | `"文本"`（转义 `"` `\` 与所有 < 0x20 的控制字符） |
| `bool` | `true` / `false` |
| 枚举 | `"枚举名"` |
| `float` / `double` | 不变区域格式化（`InvariantCulture`），避免小数点在中文系统变逗号 |
| `int` / `long` / `short` / `byte` … | 数字 |
| `IDictionary` | `{"key":值,…}` |
| `IEnumerable` | `[值,…]` |
| **其它对象** | 反射它的公开属性，逐个写出 `{"属性名":值,…}` |
| 兜底 | `"ToString() 的结果"` |

---

## 二、Why：热更程序集里没有 JSON 库

### 2.1 项目里明明有 Newtonsoft

`Unity/Packages/manifest.json` 里有 `com.unity.nuget.newtonsoft-json 3.2.2`，PC 侧的 handler 也确实在用 `JObject` / `JToken`。

**但那是 Editor 程序集。** 热更程序集（`HotFix.Framework.asmdef` / `HotFix.Game.asmdef`）的引用列表里没有 Newtonsoft：

```
UniTask / FairyGUI / YooAsset / AOT / Luban.Runtime / HybridCLR.Runtime / ProtoBuffer.Runtime / UnityWebSocket.Runtime / Kurisu.AkiBT
```

没有引用就用不了。要加也能加，但那是给游戏运行时引入一个 JSON 库的决策，为一个调试工具不值得。

### 2.2 为什么不用 `JsonUtility`

Unity 自带 `JsonUtility.ToJson`，但它有两个硬限制：

| 限制 | 后果 |
|---|---|
| 只序列化 `[Serializable]` 类的**字段** | 匿名类型、属性、字典都不支持 |
| 不支持 `Dictionary` | 探针最常见的返回值就是字典或匿名对象 |

而探针的返回值恰恰是"随手写的匿名类型"：

```csharp
return new { frameCount = 885, ok = true };
```

所以只能自己写。

---

## 三、How：三个真实的坑

### 3.1 坑一：匿名类型会退化成一行字符串

第一次跑通时的返回是这个：

```json
{ "success": true, "result": "{ frameCount = 1052, ok = true }" }
```

注意 `result` 是一个**字符串**，内容是 C# 的 `ToString()` 输出。

原因：匿名类型既不是 `IDictionary` 也不是 `IEnumerable`，一路掉到最后的兜底分支 `WriteString(sb, value.ToString())`。而编译器为匿名类型生成的 `ToString()` 正好长这样。

修法是在兜底之前加一档：**反射公开属性**。

```csharp
private static bool WriteProperties(StringBuilder sb, object value, Type type, int depth)
{
    var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
    foreach (var property in properties)
    {
        if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;   // 跳过索引器
        object propertyValue;
        try { propertyValue = property.GetValue(value); }
        catch (Exception) { continue; }        // 一个坏属性不该毁掉整条结果
        ...
        WriteString(sb, property.Name);
        sb.Append(':');
        Write(sb, propertyValue, depth + 1);
    }
    return !first;      // 一个属性都没写出来 → 返回 false，交给 ToString 兜底
}
```

修完的结果：

```json
{ "success": true, "result": { "frameCount": 885, "ok": true } }
```

### 3.2 坑二：日志放错层级，被静默丢弃

加了日志捕获之后，第一次跑发现 `logs` 不见了，只剩 `{ "done": true }`。

原因在 PC 侧：`DeviceScriptExecutionHandler.ParseDeviceEnvelope` 只取信封里的 `result` 字段：

```csharp
if (status == "success")
{
    JToken result = envelope["result"];
    ...
    return result;          // ← 同级字段全部丢弃
}
```

如果设备返回的是：

```json
{ "status": "success", "result": {…}, "logs": […] }     ← logs 与 result 同级，被丢
```

正确形状是把内层也包起来：

```json
{
  "status": "success",
  "result": {
    "success": true,
    "result": {…},
    "logs": […],
    "logSummary": { "total": 2, "errors": 0, "warnings": 1, "logs": 1 }
  }
}
```

内层结构与编辑器版 `script_execute` 一致——这样两个通道的调用方看到的结果形状相同，脚本可以共用。

**教训**：跨进程的响应体，字段放错层级不会报错，只会静默少一块。改协议形状后一定要把返回的 JSON 完整打印出来核对，别只看 `success`。

### 3.3 坑三：深度与循环引用

对象可能互相引用（A 的属性指向 B，B 又指回 A），直接递归会栈溢出。所以有硬上限：

```csharp
private const int MAX_DEPTH = 5;
...
if (depth >= MAX_DEPTH) { WriteString(sb, value.ToString()); return; }
```

超过 5 层的值退化成 `ToString()`（比如 `UnityEngine.Vector3` 会变成 `"(1.0, 2.0, 3.0)"`）。这是个有意的取舍：**宁可损失精度，也不能把设备进程搞崩**。

### 3.4 一个使用建议

正因为有深度限制和 `ToString()` 兜底，**探针返回值最好是扁平结构**：

```csharp
// 好：字段少、类型简单
return new { hp = 100, state = "Idle", frame = 885 };

// 差：深层嵌套的整个对象图，超过 5 层会变成字符串
return GlobalModule.SomeModule.GetWholeStateTree();
```

---

## 四、自测（随学随考）

### 题目

1. 项目里有 Newtonsoft，为什么设备侧不用？
2. `JsonUtility.ToJson` 为什么不适合这个场景？举一个具体不支持的返回值。
3. 匿名类型走 `ToString()` 会输出什么？修法是什么？
4. 为什么 `logs` 放在 `result` 同级会被丢掉？正确位置在哪？
5. `MAX_DEPTH = 5` 超了之后怎么处理？为什么不干脆无限递归？
6. 写出一个"适合用探针返回"的对象和一个"不适合"的对象。

### 答案

1. Newtonsoft 是通过 `com.unity.nuget.newtonsoft-json` 提供给 **Editor 程序集**的；热更程序集（`HotFix.Framework.asmdef` / `HotFix.Game.asmdef`）的引用列表里没有它。要加就得改 asmdef 给运行时引入 JSON 库，为一个调试工具不值。
2. `JsonUtility` 只序列化 `[Serializable]` 类的**字段**，不支持字典、不支持匿名类型、不支持公开属性。典型反例：`return new { a = 1 }` 或 `return new Dictionary<string,int>{{"hp",100}}`，都拿不到预期结果。
3. 输出编译器生成的 `{ a = 1, b = ok }` 这种 C# 字面形态，整体变成**一个 JSON 字符串**而不是对象。修法：在兜底分支前增加"反射公开属性"处理（`WriteProperties`）。
4. 因为 PC 侧 `ParseDeviceEnvelope` 只返回 `envelope["result"]`，同级字段一律不读。正确位置是把 `success/result/logs/logSummary` 整体放进 `result` 里（内层形状与编辑器版 `script_execute` 一致）。
5. 超过深度退化成 `value.ToString()`（产生一个字符串）。不无限递归是因为对象图可能有循环引用，递归会栈溢出，直接把设备进程搞崩。
6. 适合：`new { hp = 100, state = "Idle" }`（扁平原生类型）。不适合：某个模块的整棵状态树（深度大、有互相引用、含大量自定义类型），超过 5 层后大部分内容会变成 `"(1.0, 2.0, 3.0)"` 这样的字符串。

> 下一站：整套能力在 Unity 侧写好了，可 `unity-cli` 是怎么"知道"有这么两个命令的？
