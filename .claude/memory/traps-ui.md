# UI / FairyGUI 诊断表

规范见 `rules/ui/fgui-workflow.md`。本文件只做**症状 → 先查什么**。

| 症状 | 先查 |
|---|---|
| 先开高层弹窗再开低层窗口，关闭高层后背景残留或前景闪一帧 | 对照实际显示层级和抓屏时机。低层被遮挡时延后取景。揭开后若需隐藏前景补拍，检查是否在同一帧恢复可见性和渲染目标。对照渲染开始与帧末的可见状态，单看最终截图会漏掉闪帧。 |
| 被遮挡的窗口重新可见后没有背景模糊，关闭重开又正常 | 对照窗口登记和可见性。检查补拍时是否把暂时不可见当成已移除。让另一个同组窗口继续遮挡新栈顶，确认等待期间保留登记且不分配纹理，揭开后只补拍一次。 |
| 上层提示已消失，冻结的背景里仍有提示残影 | 让提示在开窗请求后、实际渲染前出现。检查取景时是否按显示顺序排除了更高层的可绘制对象，只查模糊栈会漏掉未启用模糊的前景。分别核对首拍、叠拍和补拍的原图。 |
| 发布后列表取默认项时空引用（不是返回 null） | 新增组件 XML 是否未被编辑器导入（需重开工程）；扫 `_fui.bytes` 中组件名出现次数 |
| 新增控件的事件没接线 | 是否落在 Gen 层而非手写层（存量手写文件不会被覆盖） |
| 输入内容变化，但请求字段始终是界面标签文字 | 对照生成绑定和组件 XML，核实校验与提交均读取可编辑的 GTextInput。测试时只填输入框，保留相邻标签的原文 |
| 快速切图后旧图覆盖新图，或重开仍显示错图 | 查缓存键是否取自发起时的地址，回填前是否同时核对地址与请求序号。让旧图最后完成，再用另一个控件读新地址验证缓存 |
| 两个控件请求同一图片时只有一个显示 | 查是否重复等待同一个普通 UniTask，或把共享下载绑定到了首个控件的取消令牌。分别销毁发起者与等待者，核对请求次数和剩余控件画面 |
| 缓存满后在场控件图片消失，或回池取出后图片为空 | 同时检查纹理引用数、底层纹理和画面。驱逐只归还缓存的引用。首个等待者可能同步换图并触发驱逐，交接引用应覆盖结果派发，归零时只清理旧条目自身的资源。 |
| 换成有效参数重开窗口，仍显示上一次的错误提示 | 检查窗口复用时是否只更新了 UserData。每次打开和有效重试时清除旧提示，保留需要预填的输入内容 |
| 窗口重开后，新请求还在等待，按钮却已恢复可用 | 让上次请求最后返回，检查旧任务在等待后和 `finally` 中是否用发起时保存的窗口令牌判断取消。重新读取窗口的 `Token` 会拿到新一轮令牌 |
| 切换窗口后原按钮仍可见却点不到，目标窗口也没出现 | 检查来源窗口是否在目标打开前就关闭。区分同名加载中、返回已有窗口和打开失败，核对本次参数与登记实例后再关闭来源窗口 |
| 窗口重开后列表已刷新，详情或待提交的选中项仍来自上次打开 | 复用同一窗口并换一组数据，检查关闭时是否清空选择、详情及待提交标记。提交前核对选中对象仍属于当前列表 |
| 发布后手写代码找不到控件，或编译成功但旧逻辑仍在 | 对照资源 ID、事件与调用方检查改名或替换。查磁盘上的手写分部及未跟踪文件，单看 `git diff` 会漏项。缺少生成配对不能直接判定功能已废弃 |
| 批量保存有包抛错，插件仍报告全部保存成功 | 检查是否忽略了逐包 `pcall` 的首个返回值，直接用尝试数统计成功数。`FPackage:Save()` 正常结束时没有返回值，按 `pcall` 的布尔结果计数，失败时记录包名和异常 |
| 插件行为改了但编辑器里没变化 | 插件需重开编辑器才重载 |
| 界面层级显示顺序不对 | 层级枚举值与期望是否一致（值越大越靠前） |
| 列表项拖拽/重建后取错子对象 | 是否改用了索引取子对象（层级调整会静默错位） |
| 内存里包一直不释放 | 确认打包颗粒度，再判断销毁策略是否真的异常 |
| 切换语言后部分界面文本不变 | 是否漏了整界面刷新调用 |
| FGUI 报 `FairyGUI: not virtual list` | 对非虚拟 `GList` 调了 `RefreshVirtualList()`；非虚拟列表用 `numItems` 创建项 + 逐子项（`GetChildAt(i)`）刷新标题 |
| 编辑器内脚本按包名查包得到 nil，但磁盘 `assets/<包名>/` 明明存在 | `GetPackageByName`/`allPackages` 只反映**编辑器已加载**的包；先核对 `allPackages` 名单，不要以磁盘目录存在为准 |
| XLua 下 `Encoding.UTF8.GetBytes(str)` 报 `invalid arguments to GetBytes` | 重载解析失败；改用 `File.AppendAllText`/`File.WriteAllText` 等更高层 API，或显式构造 byte[] |
| `ImportResource` 导入后 `GetAsset()` 为 nil、条目类型是 misc | `ImportResource` 按**源文件后缀**判定类型，无后缀会建成 misc；导入前保证源文件名带扩展名（无扩展名时先复制为临时 `.png`） |
| 内容重复扫描漏掉了某张图 | `package.xml` 条目可能指向磁盘已缺失的文件；扫描前 `File.Exists` 核对，缺失文件跳过 |
| 池化的 FGUI 图标复用时带着上次的透明度/缩放/内容残留，或补间回调错打到复用对象 | 本仓库 FairyGUI 为原版 `GObjectPool`（`3rdPlugins/FairyGUI/Scripts/UI/GObjectPool.cs`）：`ReturnObject` 只重新挂父节点并入队，**不复位状态、不杀补间**（不同于带 `OnReturnToPool`/`Reset` 钩子的 fork）。**违反**：不手动复位就归还或复用；**必须**：归还前 `GTween.Kill` + 复位 alpha/visible/touchable/scale/pivot/sortingOrder，复用前清空旧内容 |

## 遮罩、命中与界面栈实测踩坑（2026-12）

### 遮罩图形重绘的填充 alpha 不能为 0
违反：遮罩图形用 alpha=0 重绘，想靠 ColorMask=0 不显色；`FairyGUI-Image.shader` 的 `clip(col.a - 0.001)` 会裁掉片元，stencil 写入失效，反向遮罩镂空消失。
必须：遮罩图形填充使用 alpha=1（不显示颜色由材质 ColorMask 与渲染顺序控制）；改遮罩绘制前核对 shader 的 clip 条件。

### 反向遮罩镂空不能与同层全屏可触摸遮罩叠加
违反：同一层级同时存在反向遮罩镂空窗口与可触摸的全屏透明遮罩，遮罩会接住镂空处透传下来的命中，目标控件点不到。
必须：同一时刻只保留一个全屏触摸拦截者；反向遮罩镂空窗口存在时不叠加可触摸遮罩（等待类阻挡步骤先检测该窗口，存在则跳过开遮罩）。

### 镂空命中判定用 EventContext.initiator 沿 parent 上溯
违反：用目标包围盒矩形坐标判断点击是否命中，圆形、多边形等非矩形目标的四角实际落到下层 UI 被误判命中并放行。
必须：从 `EventContext.initiator` 沿 `DisplayObject.parent` 上溯比对目标 `displayObject`，命中目标或其子对象才放行，其余阻断。

### 判断某层界面是否在栈顶必须按所属层取 GetTop
违反：用 `UIModule.GetTop()` 全局栈顶判断低层界面是否在最前，常驻 Tips 层窗口会占顶，导致判定恒假。
必须：按界面所属层调用 `UIModule.GetTop(EUILayer)`（层级取自界面配置表），仅在层级配置缺失时才退化为全局栈顶并记录警告。

### UIModule.Get(string) 调用前必须判空
违反：把可能为 null 或空串的窗口名直接传给 `UIModule.Get(string)`，内部 `NotNullOrEmpty` 抛 `ArgumentNullException`。
必须：调用前先判断窗口名非空，取不到窗口时按不存在处理。

## FGUI 编辑器插件隔离自测踩坑（2026-12-09 AtlasOrganizer 九宫格改动实测）

编辑器插件无法用 unity-cli 驱动，真实逻辑验证靠 MCPBridge 文件队列在编辑器内跑脚本（方法见 `rules/ui/fgui-workflow.md`「插件隔离自测」）。踩到：

- **测试图片必须让 MD5 与工程真实图片不同**：直接从工程复制现有 PNG 当测试源，会与真实条目归入同一「内容重复组」，触发对真实资源的清理。做法：复制后 `File.AppendAllText` 追加标记字节（PNG 解码器忽略 IEND 之后的数据，`GetAsset()` 仍正常）。
- **同一临时文件重复导入会句柄争用**：`ImportResource` 的源文件被编辑器持有期间，再次 `File.Copy(..., overwrite=true)` 到同名目标会报 `being used by another process`。做法：每次导入用唯一文件名（时间戳+计数），同一组的多份副本由「场景源」各自复制；清理与核对只针对本次记录的文件。
- **迁移/删除验证后必须核对包状态**：测试条目落盘会改 `package.xml` 并产生物理文件；按 `.claude/rules/ui/fgui-workflow.md` 的插件隔离自测流程清理本轮测试条目和空目录。对照测试前基线，仅逆向撤销本轮 MCPBridge 临时补丁，保留用户和并发改动。

## FuiPkgManager 资源生命周期实测结论（2026-12-02 OfflinePlayMode 二轮复测）

- **UI bundle 颗粒度 = 资产所在目录**（`DefaultBundlePackRule` 取 `Path.GetDirectoryName(AssetPath)`）。FGUI 每个包独占一个目录 → **每包恰好一个 bundle**（8 包 → 8 bundle；Login 双 atlas 同目录仍 1 bundle）。
- **`DestroyMethod.Unload` 的动机不是补偿 None**：`bundle.Unload(true)` 本身就连带销毁纹理（None 口径纹理也会消失）。选 Unload 是因为 ①`AutoUnloadBundleWhenUnused=false` 下卸载只在显式 `TryUnloadUnusedAsset` 时发生，UnloadAssets 先行保证纹理释放不依赖时序；②**EditorSimulateMode 下 `VirtualAssetBundleHandle.UnloadBundle()` 是空实现**——只有 Unload 口径在编辑器可测，Unload 让编辑器与真机行为一致。**勿改 None**。
- **FGUI 懒加载**：LoadPackage 只登记 atlas 项（texture==null），**被 `GetItemAsset` 引用过才真实加载**；`ReloadAssets` 只恢复"曾加载过"的项。验证内存时先让组件引用触发加载。
- **FGUI 不自卸 bundle**：项目走 `AddPackage(bytes)` 路径，`unloadBundleByFGUI` 分支恒不生效——bundle 卸载完全靠 `FuiPkgManager.UnloadAll()` → YooAsset。
- bundle 卸载语义验证必须在 **OfflinePlayMode**（EditorSimulateMode 无真实 AssetBundle）；实验后用 `RemovePkg` 恢复脏态。atlas 项 `name=""`（匿名），按字符串名查纹理会报 Resource not found。
