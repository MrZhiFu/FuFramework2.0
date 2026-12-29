---
name: fu-device-verify
description: 把已打出的 Development 包装到真机/模拟器并验证是否生效：adb 装机、Development 水印、热更日志核对、探针 6500 端口与 fu-device-probe、logcat。设备上没包或刚改了热更代码先走 fu-build-debug。触发词：真机验证、装机、设备上试一下、看水印、看热更日志、探针 6500。
---

# 真机验证（已打出的 Development 包）

只管**装包和验证**：出包走 `fu-build-debug`，深入查运行时数据走 `fu-device-probe`。

## 适用

- 已有 Development 包，要装到真机/模拟器确认刚改的逻辑生效
- 需要在设备上跑探针（`fu-device-probe`）

**不适用**：包还没打 / 包是旧的 → `fu-build-debug`；编辑器能复现的 → `eval_csharp`（见 `fu-unity-cli-usage`）。

## 前置条件

1. 设备/模拟器 adb 在线
2. 装的是 **Development 构建**（正式包不含探针服务，设计如此）
3. 游戏在前台运行

设备上没装 Development 包、装的是 Release 包，或刚改了热更代码要重新出包 → 先走 `fu-build-debug`。

## 第 4 步：装机验证

```bash
adb -s <serial> install -r <apk>
adb -s <serial> shell "monkey -p <包名> -c android.intent.category.LAUNCHER 1"

# 探针服务是否起来（设备端 6500 = 0x1964）
adb -s <serial> shell "grep -c ':1964 ' /proc/net/tcp"

# 端到端
bash .claude/fu-device-probe.sh check
```

**启动画面右下角应有 "Development Build" 水印**——没有水印说明构建没带 Development 标志（见下方对照）。
**热更日志核对**：`补充 AOT 元数据` 的条数应与 `PatchedAOTAssemblyList` 一致，随后按序出现两条 `热更程序集加载完成：HotFix.Framework`、`热更程序集加载完成：HotFix.Game`。

**探针 check 通过 ≠ 业务正确**，还要看 logcat 的实际错误。

需要更深的运行时检查（读模块缓存、翻配置表、断言数据、测 GC）→ 调用 `fu-device-probe`。

## 验证不通过怎么查

| 症状 | 先查 |
|---|---|
| 改了代码但设备上行为没变 | ①顺序反了（bundle 比 DLL 旧）②包不是 Development ③装的还是旧包；出包门禁见 `fu-build-debug` |
| 设备探针 6500 端口不起 / 无 Development Build 水印 | 包不是 Development 构建（`BuildOptions.Development` 缺失）；用构建窗口选「开发版」重新出包，见 `fu-build-debug` |
| 启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem` / `Assembly.Load` 抛 `TypeLoadException` | 裁剪掉反射/热更引用的类型：重跑 `HybridCLR/Generate/All` + 手补 `link.xml`，见 `traps-build.md` |
| 探针报错 / 超时 / check 不通过 | `bash .claude/fu-device-probe.sh doctor`，见 `fu-device-probe` |

更多症状 → `.claude/memory/traps-build.md`。

## 铁律：验证落到设备

设备端 `6500` 监听 + `device-probe check` + logcat，三者都看。

## 详细文档

- 出包流程：`.claude/skills/fu-build-debug/SKILL.md`
- 真机探针：`.claude/skills/fu-device-probe/SKILL.md`
- 协议、错误码、反射豁免说明：`Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/README.md`
- 原理自学教程（8 篇，What/Why/How + 自测）：`Docs/Client/技术教程/真机脚本探针/`
