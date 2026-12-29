# DeviceProbe（真机探针服务）

在**设备**（或编辑器的 Play 模式）里监听 `127.0.0.1:6500`，接收 PC 侧投递的探针程序集并执行，把返回值序列化回传。

用途：手机/模拟器上出问题时，不重启、不重新出包，临时写一段 C# 查运行时状态、翻配置表、断言数据。

## 只在开发构建中编译

本目录所有文件都被 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 包裹：

| 构建类型 | 是否包含 |
|---|---|
| 编辑器（含 Play 模式） | ✅ |
| Development 构建（勾选 Development Build） | ✅ |
| 正式发布包 | ❌ 整段剔除，零体积零风险 |

启动入口在 `Hotfix/HotfixLauncher.cs` 的 `MainAsync`，模块注册完成后调用 `DeviceProbeServer.Start()`。

## 协议

与 PC 侧 `com.akiojin.unity-cli-bridge` 的 `DeviceScriptExecutionHandler` 共用同一份约定。

**帧格式**：4 字节大端长度前缀 + UTF-8 JSON（单帧上限 8 MB）

**请求**：

```json
{
  "id": "<guid>",
  "type": "probe_execute",
  "params": {
    "dll_base64": "...",   // PC 侧用 Roslyn 编译好的探针程序集
    "class_name": "Probe",
    "method_name": "Main",
    "capture_logs": true,
    "log_limit": 500,
    "timeout_ms": 30000
  }
}
```

**响应**（成功）：

```json
{
  "status": "success",
  "result": {
    "success": true,
    "result": { "frameCount": 885 },
    "logs": ["Log: ...", "Warning: ..."],
    "logSummary": { "total": 2, "errors": 0, "warnings": 1, "logs": 1 }
  }
}
```

内层结构与编辑器版 `script_execute` 同构——PC 侧只透传 `envelope["result"]`，所以日志必须放在内层，放同级会被丢弃。

**响应**（失败）：

```json
{ "status": "error", "code": "PROBE_THROWN", "error": "探针抛出异常：..." }
```

错误码：`PROBE_BAD_PAYLOAD` / `PROBE_LOAD_FAILED` / `PROBE_ENTRY_NOT_FOUND` / `PROBE_ASYNC_UNSUPPORTED` / `PROBE_THROWN` / `PROBE_INVOKE_FAILED` / `BAD_REQUEST`。

## 探针编写契约

```csharp
public class Probe
{
    public static object Main()
    {
        return new { frameCount = UnityEngine.Time.frameCount, ok = true };
    }
}
```

- 入口是**公开静态、无参、非 void** 的方法；`class_name` / `method_name` 省略时自动探测
- 返回值支持：基础类型、字符串、枚举、字典、可迭代对象、任意带公开属性的对象（含匿名类型），最多 5 层嵌套
- 返回 `null` 时渲染为字符串 `"(null)"`
- **暂不支持 async 入口**（`Task` 返回类型会被拒绝，报 `PROBE_ASYNC_UNSUPPORTED`）

## 已知限制

| 限制 | 说明 |
|---|---|
| 同步执行 | 探针在主线程同步跑，无法跨帧 `await`。长时间循环会卡住游戏，PC 侧读超时兜底 |
| 超时不可中断 | 同步方法无法从外部打断，只能靠客户端断开 |
| **同进程自测会死锁** | PC 侧经 `unity-cli raw device_script_execute` 调用时，自定义工具在编辑器主线程同步阻塞等回包；而 Play 模式下的本服务执行探针也要主线程 → 互等。**必须接真机（独立进程）验证**，Play 模式只能验证服务能否起监听 |
| IL2CPP 下未验证 | 当前仅在编辑器 Play 模式验证过「服务起监听」；真机需出 Development 包后实测 |
| 仅回环地址 | 只绑 `127.0.0.1`，外部网络不可直达；真机需 `adb forward tcp:6500 tcp:6500` |

## 原理教程

想弄清这套机制为什么这么设计（帧格式、为什么在 PC 编译、为什么只能同步、手写 JSON 的坑），
看 [真机脚本探针](../../../../../../Docs/Client/技术教程/真机脚本探针/README.md)（8 篇，每篇 What/Why/How + 自测题）。

## 反射豁免说明

本目录是本项目「运行时禁止反射」铁律的**唯一豁免**。

理由：探针代码在 PC 端临时编译、运行时才投递过来，设备上没有任何编译期信息可用——`Assembly.Load` + `GetType` + `GetMethod` + `Invoke` 是功能定义本身，不是偷懒。豁免范围严格限制在本目录 + `#if UNITY_EDITOR || DEVELOPMENT_BUILD`，正式包中不存在这些代码。

新增用途需重新评估，不得扩大范围。
