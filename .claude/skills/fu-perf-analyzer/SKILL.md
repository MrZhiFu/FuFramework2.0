---
name: fu-perf-analyzer
description: 性能问题排查与瓶颈定位：掉帧/卡顿/发热/GPU 负载/draw call。按 Edit 层（unity-cli 探针）、真机层（device-probe）、adb 层（GPU 采集）三层数据源编排，产出结构化报告。性能问题排查先查新改动。
---

# FuFramework 性能分析

先定位数据源再采集——不要一上来就跑全量采集。三层按成本递增，**先低层后高层**。

## 第 0 步：先查新改动

定位 Bug 同款纪律：先查最近改动（`git log --oneline -20` + 相关文件 diff），不要未经验证就归因"历史遗留/环境"。性能回归大概率是新改动引入的（新分配、新遍历、新加载）。

## Edit 层（编辑器内，成本最低）

取数方式见 `rules/tooling/runtime-profiling.md` 的四层取数（本技能的三层是数据源编排，不是取数方法），要点：

- **CPU 纳秒级**：`Stopwatch` 多轮取最小值 + 扣空循环基线；结果写文件不读控制台（`read_console` 消费式）。
- **GC 差值**：`GC.GetTotalMemory(false)` 差值——<1KB 被噪声淹没，几十 KB 以上才可信；分配次数用 `GC.CollectionCount(0)` 差值；测前强制 `GC.Collect()` 两段式。
- **帧率/渲染指标**：unity-cli `profiler_start`、`profiler_get_metrics`（`listAvailable:true` 先枚举指标）、`profiler_stop`，按此顺序调用。
- **热路径验收标准是零分配**；非零先怀疑闭包/装箱/字符串拼接/临时集合。

适用：纯逻辑热点、算法复杂度、分配定位。局限：Editor 数值含编辑器开销，只做相对对比。

## 真机层（Development 包 + device-probe）

`bash .claude/fu-device-probe.sh run <探针.cs>`（详见 `fu-device-probe` 技能）。

**硬约束**：

- 真机探针经 HybridCLR 解释执行，耗时**绝不能与编辑器 JIT 数值直接对比**——只做真机侧前后对比（定性结论见 `rules/tooling/runtime-profiling.md`）。
- 探针**只能同步**（`PROBE_ASYNC_UNSUPPORTED`，不能 await 跨帧让帧）——长时间循环会卡住游戏，循环必须自己限次（四条硬限制见 `fu-device-probe`）。
- 真机数值写回文件供 diff，不依赖控制台。

适用：真机帧率、真机内存、设备差异。前提：Development 包已打出（见 `fu-build-debug`）。

## adb 层（不改代码的整机观测）

- **GPU overdraw**：`adb shell dumpsys gfxinfo <包名>` 取帧统计；`adb exec-out screencap -p > file.png` 截图。
- **整机状态**：`adb shell dumpsys batterystats`（发热）、`adb shell top -m 10`（CPU 占用排行）。
- **帧耗时直方图**：`adb shell dumpsys gfxinfo <包名> framestats` 取最近帧耗时分布。

适用：不依赖探针的整体验证、卡顿是否 GPU/CPU/脚本侧。

## 采集纪律

1. **采集开销会失真**——探针自身有成本，只看相对值与前后对比，绝对值须注明采集方式。
2. **按相机分段归属**——多相机场景下 Profiler 指标是合计的，结论前先按相机拆分（RenderPipeline / 每相机 Culling + DrawCall）。
3. **一次只改一个变量**——A/B 对比时除被测项外一切保持原样。
4. **没有测量数据的优化不是优化，是猜测**——任何"我觉得慢"都必须先有数据。

## 报告格式（结构化，落 `Docs/Client/测试与验收/性能分析/` 或任务简报）

```
## 问题
<现象一句话>

## 建议
<最小修复方向，点名疑似热点 file:line>

## 后果
<不修的话用户会看到什么>

## 证据
<采集方式 + 关键数值（前后对比）+ 数据文件路径>
```
