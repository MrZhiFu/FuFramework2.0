---
name: fu-device-probe
description: 在 Android 真机/模拟器里运行中的游戏进程内执行 C# 探针——查运行时状态、翻配置表、断言数据、测 GC。当需要真机（非 Editor）的数据而 Editor 里复现不了时使用。触发词：真机、device_script_execute、手机上看、模拟器验证、装机后、真机 GC。
---

# 真机脚本探针

在**设备**上跑一段临时 C#，不重新出包、不重启。

## 什么时候用

- 问题只在真机出现，Editor 里复现不了（平台差异、打包裁剪、IL2CPP 行为）
- 需要读真机上的运行时状态：模块缓存、配置表、界面数据
- 装机后要验证某段逻辑真实生效

**什么时候不该用**：Editor 里能复现的 → 用 `eval_csharp`（见 `fu-unity-cli-usage`），更快。

## 前置条件

1. 设备/模拟器 adb 在线
2. 装的是 **Development 构建**（正式包不含探针服务，设计如此）
3. 游戏在前台运行

设备上没装 Development 包、装的是 Release 包，或刚改了热更代码要重新出包 → 先走 `fu-build-debug`。

## 用法

```bash
bash .claude/fu-device-probe.sh check             # 先自检：adb + forward + 端到端一条最简探针
bash .claude/fu-device-probe.sh run probe.cs     # 投递执行
bash .claude/fu-device-probe.sh reverse          # 设备→PC 反向转发（本机网关 HTTP 28100 和 TCP 29150）
bash .claude/fu-device-probe.sh doctor           # 出问题时看排查表
```

设备上的 `127.0.0.1` 指设备自己。使用本机网关时执行 `reverse`，自定义端口可设置 `GAME_HTTP_PORT` 和 `GAME_TCP_PORT`。跨机器联调需同时检查构建基础配置中的网关根地址、网关对外公布的 HTTP 和长连接地址。连接同一网关后，核对 `/directory` 中的目标区号及开放状态。

`check` 不通过就别急着写探针，按 `doctor` 的编号排查。

## 探针写法

```csharp
public class Probe
{
    public static object Main()
    {
        return new { frame = UnityEngine.Time.frameCount, module = typeof(ModuleManager).FullName };
    }
}
```

- 入口：**公开静态、无参、非 void** 的方法；省略时自动探测
- 可访问：`Hotfix.*` 全部 + `AOT.*` + FairyGUI + UnityEngine。注入的 using 见 `ScriptExecutionHandler.Injection.cs`
- 返回：基础类型 / 字典 / 可迭代 / 任意带公开属性的对象（含匿名类型），最多 5 层嵌套

## 四条硬限制

1. **只能同步**——`Task`/`async` 入口会被拒绝（`PROBE_ASYNC_UNSUPPORTED`）。不能 `await` 跨帧
2. **探针在主线程同步跑**——长时间循环会卡住游戏；循环必须自己限次
3. **没有 `UnityEditor.*`**——真机不存在该程序集，引用即编译失败
4. **不能在 Play 模式自测**——PC 侧与 Play 模式的服务抢同一个主线程会互等死锁。只能接真机验证

## 详细文档

- 协议、错误码、反射豁免说明：`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/README.md`
- 原理自学教程（8 篇，What/Why/How + 自测）：`Docs/Client/技术教程/真机脚本探针/`
