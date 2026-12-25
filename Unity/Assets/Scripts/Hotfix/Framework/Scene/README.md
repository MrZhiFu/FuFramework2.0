# FuFramework Scene Module

## 1. 简介

FuFramework Scene 模块是游戏框架的场景管理系统，基于 YooAsset 的 `SceneHandle` 实现场景资源的异步加载和卸载。该模块提供完整的场景加载进度回调和丰富的事件通知机制。

## 2. 核心特性

- **异步加载**：基于 YooAsset + UniTask 的异步场景加载，避免卡顿
- **进度回调**：加载过程中提供实时进度反馈
- **场景卸载**：支持异步场景卸载
- **事件通知**：覆盖加载/卸载成功、失败、进度更新与激活场景切换（`SetActiveScene` 公开；模块订阅 `SceneManager.activeSceneChanged` 并广播）
- **YooAsset 集成**：场景作为资源通过 YooAsset 管理，支持 AssetBundle 模式

## 3. 核心概念

### 3.1 场景架构

```
┌─────────────────────────────────────────────────────────────┐
│                     SceneModule                              │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  LoadSceneAsync() → SceneHandle                     │   │
│  │  UnloadSceneAsync() → UniTask                       │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  事件通知:                                          │   │
│  │  - LoadSceneUpdateEventArgs   (进度更新)            │   │
│  │  - LoadSceneSuccessEventArgs  (加载成功)            │   │
│  │  - LoadSceneFailureEventArgs  (加载失败)            │   │
│  │  - UnloadSceneSuccessEventArgs(卸载成功)            │   │
│  │  - UnloadSceneFailureEventArgs(卸载失败)            │   │
│  │  - ActiveSceneChangedEventArgs (激活场景切换)       │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                              │
                              ▼
                    ┌──────────────────┐
                    │    YooAsset      │
                    │  SceneHandle     │
                    └──────────────────┘
```

## 4. 核心类说明

### 4.1 SceneModule

场景管理模块，继承自 `ModuleBase`，实现 `ICancelAsync`（可取消异步对象）。

> **可取消异步**：`SceneModule` 实现 `ICancelAsync`。契约本体（接口语义、`CancellationBarrier` 实现方式、重启排水、与 `CancellationTokenIssuer` 的使用分界、Token 必传铁律）见 `Framework/Core/README.md`「ICancelAsync 可取消异步对象」一节，此处只记模块级行为：
> 模块销毁（`OnDispose`）时触发 `Token` 取消，在途场景加载随之中止（释放句柄、不登记加载字典，
> 抛 `OperationCanceledException`），加载/卸载完成回调也不再广播事件与登记，杜绝旧生命周期残留；
> `OnInit` 重建 `CancellationBarrier`（新 Token = 新生命周期），重启后可正常使用。
> `LoadSceneAsync`/`LoadSceneByNameAsync` 的 `CancellationToken` 参数**必传**（调用方生命周期令牌，窗口传 `WinBase.Token`），与模块自身 Token 竞速。

**核心方法：**

```csharp
// 加载场景（token 必传：调用方生命周期取消令牌）
UniTask<SceneHandle> LoadSceneAsync(string sceneAssetPath, CancellationToken token, LoadSceneMode sceneMode = LoadSceneMode.Additive,
    object userData = null)
UniTask<SceneHandle> LoadSceneByNameAsync(string sceneAssetName, CancellationToken token, LoadSceneMode sceneMode = LoadSceneMode.Additive,
    object userData = null)

// 卸载场景
void UnloadScene(string sceneAssetPath, object userData = null)

// 查询场景状态
bool IsLoaded(string sceneAssetPath)
bool IsLoading(string sceneAssetPath)
bool IsUnloading(string sceneAssetPath)
bool HasScene(string sceneAssetPath)
string GetSceneName(string sceneAssetPath)

// 获取场景路径列表
string[] GetAllLoadedSceneAssetPaths()
void GetAllLoadedSceneAssetPaths(List<string> results)
string[] GetAllLoadingSceneAssetPaths()
void GetAllLoadingSceneAssetPaths(List<string> results)
string[] GetAllUnloadingSceneAssetPaths()
void GetAllUnloadingSceneAssetPaths(List<string> results)
```

### 4.2 场景事件

| 事件类 | 说明 |
|------|------|
| `LoadSceneUpdateEventArgs` | 场景加载进度更新（含 Progress 0-1） |
| `LoadSceneSuccessEventArgs` | 场景加载成功 |
| `LoadSceneFailureEventArgs` | 场景加载失败（含错误信息） |
| `UnloadSceneSuccessEventArgs` | 场景卸载成功 |
| `UnloadSceneFailureEventArgs` | 场景卸载失败 |
| `ActiveSceneChangedEventArgs` | Unity 激活场景切换通知（`SetActiveScene` 或 Single 加载时广播） |

## 5. 使用示例

### 5.1 加载场景

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Scene;
using UnityEngine.SceneManagement;

public class SceneExample
{
    private SceneModule m_sceneModule;

    public void Init()
    {
        m_sceneModule = ModuleManager.GetModule<SceneModule>();
    }

    public async UniTask LoadGameSceneAsync()
    {
        var token = CancellationToken.None; // 调用方生命周期取消令牌（必传）；窗口传 WinBase.Token
        // 异步加载场景
        SceneHandle handle = await m_sceneModule.LoadSceneAsync(
            "Assets/Game/Scenes/GameScene.unity",
            token,
            LoadSceneMode.Single
        );

        Debug.Log("场景加载完成");
    }

    public async UniTask LoadAdditiveSceneAsync()
    {
        // 叠加加载场景（不卸载当前场景，Additive 是默认值）
        var token = CancellationToken.None; // 调用方生命周期取消令牌（必传）；窗口传 WinBase.Token
        SceneHandle handle = await m_sceneModule.LoadSceneAsync(
            sceneAssetPath: "Assets/Game/Scenes/Dungeon_01.unity",
            token: token
        );
    }
}
```

### 5.2 卸载场景

```csharp
// 卸载叠加场景
m_sceneModule.UnloadScene("Assets/Game/Scenes/Dungeon_01.unity");
```

加载成功时，模块按资源路径保存 YooAsset 句柄和 Unity 场景实例。发生 Single 切换或外部卸载时，模块通过 `SceneManager.sceneUnloaded` 对照实例移除旧记录。即使旧句柄已经释放，仍可准确清理。该通知不会重复释放句柄或额外广播主动卸载成功事件。

例如通过模块加载 `Assets/Bundles/Scene/Main.unity` 后，若外部以 Single 模式替换它，旧实例卸载后 `IsLoaded` 和两种路径枚举都不再包含旧记录。新实例若由外部直接创建，模块不会自动登记它。

主动调用 `UnloadScene` 时，模块先保存场景名，再发起卸载。即使完成时句柄已失效，成功事件仍携带原名称和调用方传入的 `userData`。失败时只恢复仍有效、仍加载且未被新请求取代的原实例。模块重启后，旧回调不能清除新请求的同路径记录。

### 5.3 监听场景事件

```csharp
var eventModule = ModuleManager.GetModule<EventModule>();

// 监听加载进度
eventModule.Subscribe<LoadSceneUpdateEventArgs>(e =>
{
    var args = e as LoadSceneUpdateEventArgs;
    Debug.Log($"加载进度: {args.Progress:P1}");
});

// 监听加载成功
eventModule.Subscribe<LoadSceneSuccessEventArgs>(e =>
{
    Debug.Log("场景加载成功");
});

// 监听激活场景切换（SetActiveScene 或 Single 加载时广播）
eventModule.Subscribe<ActiveSceneChangedEventArgs>(e =>
{
    var args = e as ActiveSceneChangedEventArgs;
    Debug.Log($"激活场景切换: {args.ActiveScene.name}");
});
```

## 6. 目录结构

```text
Scene/
├── SceneModule.cs                    # 场景管理模块
├── SceneModule.Load.cs               # 场景加载分部（加载编排与进度/成败广播）
├── SceneModule.Unload.cs             # 场景卸载分部
├── Event/
│   ├── ActiveSceneChangedEventArgs.cs
│   ├── LoadSceneFailureEventArgs.cs
│   ├── LoadSceneSuccessEventArgs.cs
│   ├── LoadSceneUpdateEventArgs.cs
│   ├── UnloadSceneFailureEventArgs.cs
│   └── UnloadSceneSuccessEventArgs.cs
└── README.md                         # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 ModuleBase 基类
- **Hotfix.Framework.Event**：事件系统
- **YooAsset**：场景资源管理
- **UniTask**：异步支持

## 8. 最佳实践

1. **Loading 界面**：加载大场景时监听 `LoadSceneUpdateEventArgs` 事件显示 Loading 进度条
2. **Single 模式**：主场景切换使用 `LoadSceneMode.Single`，自动卸载旧场景
3. **Additive 模式**：子关卡、副本地图使用 `LoadSceneMode.Additive` 叠加加载
4. **资源预热**：场景加载前确保场景依赖的 AssetBundle 已就绪
5. **空值检查**：卸载场景前检查场景是否已加载

## 9. 注意事项

1. 场景资源路径必须与 YooAsset 中配置的资源路径一致
2. 使用 `Additive` 模式加载的场景需要手动卸载
3. 场景加载是异步操作，不要在加载完成前访问场景内容
4. `SetActiveScene` 已公开；模块订阅 Unity `SceneManager.activeSceneChanged` 并广播 `ActiveSceneChangedEventArgs`（Single 加载或业务调用 `SetActiveScene` 均触发）
5. **加载失败**：`AssetModule.LoadSceneAsync` 以异常表达失败；`SceneModule.LoadSceneAsync` 在 catch 中先广播 `LoadSceneFailureEventArgs` 再原样抛出——调用方捕获异常，订阅者收事件
5. **取消与重启**：见 §4.1「可取消异步」——销毁取消在途加载、重启排水，契约本体见 `Framework/Core/README.md` 的 ICancelAsync 节
