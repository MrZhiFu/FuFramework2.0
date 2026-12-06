# UI / FairyGUI 诊断表

规范见 `rules/ui/fgui-workflow.md`。本文件只做**症状 → 先查什么**。

| 症状 | 先查 |
|---|---|
| 发布后列表取默认项时空引用（不是返回 null） | 新增组件 XML 是否未被编辑器导入（需重开工程）；扫 `_fui.bytes` 中组件名出现次数 |
| 新增控件的事件没接线 | 是否落在 Gen 层而非手写层（存量手写文件不会被覆盖） |
| 插件行为改了但编辑器里没变化 | 插件需重开编辑器才重载 |
| 界面层级显示顺序不对 | 层级枚举值与期望是否一致（值越大越靠前） |
| 列表项拖拽/重建后取错子对象 | 是否改用了索引取子对象（层级调整会静默错位） |
| 内存里包一直不释放 | 确认打包颗粒度，再判断销毁策略是否真的异常 |
| 切换语言后部分界面文本不变 | 是否漏了整界面刷新调用 |
| FGUI 报 `FairyGUI: not virtual list` | 对非虚拟 `GList` 调了 `RefreshVirtualList()`；非虚拟列表用 `numItems` 创建项 + 逐子项（`GetChildAt(i)`）刷新标题 |

## FuiPkgManager 资源生命周期实测结论（2026-12-02 OfflinePlayMode 二轮复测）

- **UI bundle 颗粒度 = 资产所在目录**（`DefaultBundlePackRule` 取 `Path.GetDirectoryName(AssetPath)`）。FGUI 每个包独占一个目录 → **每包恰好一个 bundle**（8 包 → 8 bundle；Login 双 atlas 同目录仍 1 bundle）。
- **`DestroyMethod.Unload` 的动机不是补偿 None**：`bundle.Unload(true)` 本身就连带销毁纹理（None 口径纹理也会消失）。选 Unload 是因为 ①`AutoUnloadBundleWhenUnused=false` 下卸载只在显式 `TryUnloadUnusedAsset` 时发生，UnloadAssets 先行保证纹理释放不依赖时序；②**EditorSimulateMode 下 `VirtualAssetBundleHandle.UnloadBundle()` 是空实现**——只有 Unload 口径在编辑器可测，Unload 让编辑器与真机行为一致。**勿改 None**。
- **FGUI 懒加载**：LoadPackage 只登记 atlas 项（texture==null），**被 `GetItemAsset` 引用过才真实加载**；`ReloadAssets` 只恢复"曾加载过"的项。验证内存时先让组件引用触发加载。
- **FGUI 不自卸 bundle**：项目走 `AddPackage(bytes)` 路径，`unloadBundleByFGUI` 分支恒不生效——bundle 卸载完全靠 `FuiPkgManager.UnloadAll()` → YooAsset。
- bundle 卸载语义验证必须在 **OfflinePlayMode**（EditorSimulateMode 无真实 AssetBundle）；实验后用 `RemovePkg` 恢复脏态。atlas 项 `name=""`（匿名），按字符串名查纹理会报 Resource not found。
