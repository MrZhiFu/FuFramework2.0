# 07 · 踩坑与验证：红绿测试、设备裁剪与 Stopwatch

> 本篇范围：这次迁移实际踩过的坑和怎么验证的——Editor 红绿测试、红灯故障注入、MuMu 设备探针、IL2CPP 裁剪踩坑，以及性能对比测试的坑。

---

## 一、What：这次用了哪几层验证

| 层级 | 方式 | 结果 |
|---|---|---|
| 编译 | `bash .claude/fu-unity-compile.sh` | PASS（0 错误） |
| Editor 功能/回归 | Play 模式临时 `MenuItem` 测试运行器 `SaveTests/Run` | `GREEN total=62 failed=0` |
| Editor 红灯对照 | 临时注入 3 处回归再跑 | `RED total=62 failed=4` |
| 设备（MuMu） | Development 包 + 设备探针断言 | `all=true`（DTO 往返 / `.bak` / 隔离 / 恢复） |
| 性能对比 | Editor + MuMu 各跑一次 1000 件 InventorySave | 见第 01 篇 |

> 注意：`SaveTestRunner` 是临时验证代码，验证完已删除；项目目前没有常驻自动化测试套件。

---

## 二、Why：为什么叫"红绿测试"

**红（Red）** = 测试能抓到错误，先在代码里故意制造已知 bug，断言必须失败。
**绿（Green）** = 修好/恢复源码后，所有断言通过。

### 2.1 红灯注入的三个故障

在临时备份源码后，故意改坏了三处并编译跑同一套 62 条断言：

| 注入的回归 | 对应改动 |
|---|---|
| 去掉主档损坏回退后的 `.corrupt` 隔离 | `SaveFileStore.Read` 少一句 `TryQuarantine(path)` |
| 去掉 CRC 校验 | `SaveFileStore.TryReadFile` 少 `if (ComputeCrc32(stored) != m_Crc32) return false;` |
| 去掉 Sound 持久化 Dispose 落盘 | `SoundPersistence.Dispose` 只留 `Unregister` |

红灯结果（4 条失败，正好命中注入的回归）：

```
RED total=62 failed=4
FAIL store.corrupt-fallback detail=st=Loaded
FAIL store.corrupt-quarantine
FAIL store.bad-crc detail=Loaded
FAIL persist.sound-dispose-flush detail=vol=-1 mute=False
```

恢复源码用 `md5sum` 比对一致 → 重新编译 → 复跑 `GREEN total=62 failed=0`。

> 价值：绿灯全过不能证明测试有效（可能全是空断言）；红灯阶段证明"坏的时候真的会红"。

### 2.2 Editor 测试覆盖什么

62 条断言分成 5 组：

| 分组 | 条数 | 例子 |
|---|---:|---|
| `store.*` | 25 | 写读/头字段/`.bak`/损坏回退+隔离/截断/坏 magic/版本/长度/CRC/加密读写/错误密钥/空密钥/非法 key 与 slot |
| `service.*` | 14 | Missing/Corrupt Load、SaveSync/SaveAsync、写盘期间 MarkDirty 保留脏、同键写顺序、不同键互不误杀、provider 异常隔离、FlushDirty、WaitIdle |
| `binding.*` | 5 | Load/SaveSync/SaveAsync/Unregister/损坏档不 apply |
| `persist.*` | 8 | 语言/音效/红点往返、未 Flush 直接 Dispose 兜底、重复设置不增版本、返回值副本 |
| `module/model.*` | 10 | 组合根注入（反射查私有 `m_persistence`）、真实 `LocalData` 路径、Player/Inventory 1000 件、Player 损坏不覆盖 |

---

## 三、How：踩过的坑与修法

### 3.1 真机/模拟器上 `Stopwatch` 方法被裁剪

设备探针测性能时第一版用了 `System.Diagnostics.Stopwatch`：

```csharp
var sw = System.Diagnostics.Stopwatch.StartNew();
...
sw.Restart(); // ← MissingMethodException: MethodNotFind System.Diagnostics.Stopwatch::Restart
```

改成 `StartNew` + `Stop` 后继续报：

```
MissingMethodException: MethodNotFind System.Diagnostics.Stopwatch::Stop
```

**原因**：IL2CPP 托管代码裁剪会移除没有被静态引用到的 BCL 方法；`Stopwatch` 的 `Restart/Stop` 在设备包里不存在。

**修法**：设备探针计时改用 `DateTime.UtcNow.Ticks`：

```csharp
var t0 = System.DateTime.UtcNow.Ticks;
// 跑操作
var ms = (System.DateTime.UtcNow.Ticks - t0) / (double)System.TimeSpan.TicksPerMillisecond;
```

这条已沉淀进 `.claude/memory/traps-tooling.md`。

### 3.2 IL2CPP 与 Newtonsoft 反射 DTO 的历史坑

项目已有踩坑记录：AOT 里 Newtonsoft 反序列化的 DTO，属性 setter 只有反射调用点，会被 IL2CPP 裁剪，导致真机全默认值；需要在 `link.xml` 给类型 `preserve="all"`。

本次 protobuf DTO 在 `HotFix.Game` 程序集里（HybridCLR 解释执行、元数据完整），并且设备探针实测了 `InventorySave` 1000 件序列化后反序列化，**逐项断言 `ItemId/Count/Level` 字段一致**（`proto.roundtrip=true`）。教训：**设备的"反序列化不抛异常"不等于字段正确**，要断言字段值。

### 3.3 性能测试的坑

实际测性能时要注意：

- **测试环境不同**：Editor Mono JIT 与 MuMu 上 IL2CPP + HybridCLR 解释执行的绝对值差几十倍，只能比同一环境下的相对比值；
- **反序列化调用方式与旧方案不同**：旧方案用 `JsonConvert.PopulateObject(json, this)` 填已有对象，测试用 `DeserializeObject<DTO>` 新建对象，反序列化数字只是近似；
- **只测载荷层**：不含磁盘 IO、CRC、AES（这些新方案新增但两边共用/不同）；报告里必须写清口径；
- **多轮取最小**：GC、JIT/调度抖动会抬高耗时，预热后多轮取最小；GC 分配量用 `GC.GetTotalMemory` 只能做粗略参考；
- **设备探针同步入口**：设备侧只支持同步 `Main()`，循环次数要限制，避免卡住主线程。

### 3.4 写测试本身也会写错

这次测试第一次运行就暴露了几个测试自身的 bug，值得记住：

1. **临时目录未创建**：直接 `File.WriteAllText(临时目录/service/BadLoad.data)` 抛 `DirectoryNotFoundException`——测试自己要先 `Directory.CreateDirectory`。
2. **状态被前面用例改变**：测加密"空密钥读取"时，前一个"错误密钥"用例已经把主文件隔离成 `.corrupt` 了，再读变成 `Missing`——用例之间要么隔离目录/key，要么按顺序安排。
3. **把全局脏计数当单键断言**：`DirtyCount == 0` 被其他测试遗留的脏键影响，应断言 `SnapshotDirtyContains(key)` 或 `GetVersion`。
4. **备份里到底是哪一份数据**：先写 A、再写 B，`.bak` 里是 A 不是 B；篡改后回退读到的自然是 A。断言前先想清楚 `File.Replace` 的备份语义。

### 3.5 隔离测试数据

测试不要直接往真实 `LocalData` 写的建议：

- 单元层用 `Path.Combine(Path.GetTempPath(), "FuSaveTests-" + Guid.NewGuid().ToString("N"))` 作为 `SaveFileStore` 根目录，结束时 `Directory.Delete(root, true)`；
- 只有模块/ Model 集成测试才使用真实 `SaveModule.Service`，跑完清掉 `LocalData`，并恢复 `Player.data` 等测试污染。

---

## 四、自测（随学随考）

### 题目

1. 红绿测试里"红"和"绿"分别代表什么？只跑绿够不够？
2. 设备探针为什么用不了 `Stopwatch`？替代方案是什么？
3. 为什么设备反序列化 DTO 要断言字段值，而不能只看"没抛异常"？
4. 性能对比测试有哪些容易误导读者的口径问题？至少说 3 个。
5. 设备探针返回 1000 件的 `InventorySave` 往返结果异常时，怎样快速区分是 protobuf 编码问题还是文件层问题？
6. 临时测试跑完后，需要清理哪些东西？

### 答案

1. 红 = 注入已知 bug 时测试必须失败（证明断言能抓错）；绿 = 恢复代码后所有断言通过。只跑绿不能证明测试有效，可能断言写错/空转。
2. IL2CPP 裁剪移除了未被静态引用的 BCL 方法，`Stopwatch.Restart/Stop` 在设备包不存在（`MissingMethodException`）；改用 `DateTime.UtcNow.Ticks` 或 `UnityEngine.Time.realtimeSinceStartup`。
3. 编辑器 Mono 与设备 IL2CPP 行为差异大（裁剪/反射/DTO setter 等），"加载成功"不代表字段被正确填充；必须按字段断言，防止静默全默认值。
4. ① Editor Mono vs 设备 IL2CPP+解释执行绝对耗时差几十倍；② 旧 JSON 用 PopulateObject、新用 DTO 新建对象，调用方式不同；③ 只测序列化层不含磁盘/CRC/AES；④ 单次测量受 GC/调度抖动影响，应预热多轮取最小；⑤ 模拟器/真机性能与 PC 不等价。
5. 先单独跑 protobuf DTO 的 `Serialize → Deserialize` 断言（不经过文件层）区分编码问题；再跑 `SaveFileStore.Write/Read` 的 `.bak`/CRC/隔离断言区分文件层问题；两者分开测试（本次设备探针就是这样分组的）。
6. 删除临时测试运行器 `.cs` 及 `.meta`、测试临时目录、真实 `LocalData` 测试文件、临时 probe/结果文件、构建产物；确认 `git status` 没有测试残留。
