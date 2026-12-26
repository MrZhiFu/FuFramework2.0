# Rendering 模块

[`RenderingModule`](RenderingModule.cs) 按业务场景的加载顺序管理主相机参数，向热更代码提供画质切换入口。`HotfixLauncher.RegisterBaseModules()` 在 `AssetModule` 之后、`UIModule` 之前注册它。常驻相机、管线参数和抓屏由 [AOT 渲染服务](../../../AOT/Framework/Rendering/RenderService.cs) 管理。

## 切换画质

通过 `ModuleManager` 获取已注册的模块。例如在画质设置中切换到低档，随后读取实际生效的档位。

```csharp
using AOT.Framework.Rendering;
using Hotfix.Framework.Core;
using Hotfix.Framework.Rendering;

var rendering = ModuleManager.GetModule<RenderingModule>();
rendering.SetQuality(ERenderQuality.Low);
var current = rendering.Quality;
```

- `SetQuality` 仅在模块存活时生效。传入 `ERenderQuality.Auto` 会重新按设备内存和处理器核心数分档，`Quality` 返回实际档位。模块重新初始化时也会恢复自动分档。
- [RenderConfig.asset](../../../../Rendering/RenderConfig.asset) 定义阈值、渲染比例、阴影距离和 LOD 偏移。任一指标低于中档门槛时选低档，两项均达到高档门槛时选高档，其余选中档。
- 切档立即更新全局画质，并保留当前视角和遮挡状态。已显示的冻结背景沿用缓存，下次开窗或重建时按新档位计算。低档最多使用两级模糊，具体策略见 [UI 模块 §3.12](../UI/README.md#312-背景模糊background-blur)。

## 场景切换与释放

1. `OnInit` 清空旧记录，扫描已加载的场景，再订阅 `SceneManager.sceneLoaded` 和 `sceneUnloaded`。跳过构建索引为 0 的启动场景、未加载的场景和重复通知。
2. `RenderService.GetSceneProfile` 用 `scene.path` 精确匹配 `RenderConfig.m_Scenes`，未配置时使用启动相机的默认参数。每个场景实例独立持有快照，同一路径重复加载也能分别还原视角。
3. 最后加载的业务场景控制主相机。卸载非顶层场景仅移除记录，卸载顶层时恢复上一实例的快照。没有业务场景时只绘制 UI。
4. `OnDispose` 退订场景事件，清空记录并解除遮挡。常驻相机和全局画质的最终清理由 [Launcher](../../../AOT/Launcher.cs) 在销毁时调用 `RenderService.Shutdown()` 完成。

## 主相机与 FairyGUI

`Main Camera` 是 Base 相机，负责调度 Overlay 的 `Stage Camera`。场景被遮挡时保持 Base 启用，由 `RenderService` 清空其可见层，切换为纯色清屏，关闭场景阴影和深度纹理请求。直接禁用 Base 会中断同栈的 UI 渲染。

例如进入 `Assets/Bundles/Scene/Main.unity` 时，主相机的 `cullingMask` 为 23，舞台相机为 32。打开背包且冻结背景就绪后，主相机掩码变为 0。关闭背包时若仍在原场景，掩码恢复为 23。若此时业务场景已全部卸载，掩码保持 0。舞台相机在上述过程中始终绘制 UI。
