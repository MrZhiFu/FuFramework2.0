# FuFramework UI Module

## 1. 概述

UI 模块是 FuFramework 中的用户界面管理系统，基于 FairyGUI 实现，提供完整的 UI 生命周期管理、层级管理、资源加载和动画效果。该模块采用模块化设计，支持界面分组、对象池复用、异步加载等高级功能。

### 1.1 核心特性

- **基于 FairyGUI**：强大的 UI 框架支持，跨平台兼容
- **完整的生命周期管理**：初始化、打开、关闭、暂停、恢复、被覆盖等完整流程
- **多层级的 UI 分组**：支持 SceneUI、MainUI、Normal、Window、Tips、Guide、Loading 等层级
- **对象池管理**：界面实例对象池，减少内存分配和GC压力
- **异步资源加载**：基于 YooAsset 的异步 UI 包加载机制
- **动画效果支持**：内置淡入淡出动画，支持自定义动画效果
- **事件驱动架构**：完整的界面打开/关闭事件通知机制
- **模块化设计**：界面组件化，自定义组件自持 Register 独立管理事件和计时器
- **安全区适配**：自动适配刘海屏/打孔屏，GRoot 偏移到安全区内，普通 UI 自动避让，全屏 UI 可覆盖刘海
- **背景模糊**由 `UIConfig.Blur` 控制。URP 按需捕获场景与下层 UI，各窗口独立缓存原图和按层级、画质生成的 Dual Kawase 模糊图。

## 2. 系统架构

### 2.1 类继承体系

```
ModuleBase (抽象基类)
    ↑
UIModule (UI管理模块)
    ├── m_uiGroupDict (界面组字典)
    ├── m_loadingDict (加载中界面字典)
    ├── m_waitRecycleQueue (待回收界面队列)
    ├── m_winObjPool (界面实例对象池)
    ├── PkgManager (FUI包管理器)
    └── m_blurFrames (按界面层级排列的背景缓存，见 §3.12)

GComponent (FairyGUI)
    ↑
UIGroup (界面组)
    ├── m_uiInfoList (界面信息链表)
    ├── Pause (暂停状态)
    └── Refresh() (刷新界面组)

ObjectBase (对象池基类)
    ↑
WinObject (界面对象池对象)
    └── Target (WinBase)

WinBase (抽象基类)
    ├── 生命周期方法 (OnInit/OnOpen/OnUpdate/OnClose)
    ├── 动画方法 (DoCustomOpenTween/DoCustomCloseTween)
    ├── EventRegister (事件注册器)
    ├── TimerRegister (计时器注册器)
    └── UIEventRegister (UI事件注册器)

IReference (引用池接口)
    ↑
WinInfo (界面信息)
    ├── Win (WinBase)
    ├── Paused (是否暂停)
    └── Covered (是否被覆盖)
```

### 2.2 技术架构图

```
┌─────────────────────────────────────────────────────────────────┐
│                        UIModule                                 │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │  m_uiGroupDict (Dictionary<EUILayer, UIGroup>)          │   │
│  │  - SceneUI, MainUI, Normal, Window, Tips, Guide, Loading│   │
│  └─────────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │  m_winObjPool (ObjectPool<WinObject>)                    │   │
│  │  - 界面实例缓存与复用                                    │   │
│  └─────────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────────┐   │
│  │  PkgManager (FuiPkgManager)                             │   │
│  │  - 包加载、缓存、引用计数管理                            │   │
│  └─────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
                              ↓
                    ┌─────────────────┐
                    │   UIGroup       │
                    │ (GComponent)    │
                    │  - m_uiInfoList │
                    └────────┬────────┘
                             ↓
                    ┌─────────────────┐
                    │   WinInfo       │
                    │  - Win (WinBase)│
                    │  - Paused       │
                    │  - Covered      │
                    └────────┬────────┘
                             ↓
                    ┌─────────────────┐
                    │   WinBase       │
                    │  - WinUI        │
                    │  - EventReg     │
                    │  - TimerReg     │
                    │  - UIEventReg   │
                    └─────────────────┘
```

## 3. 核心类详解

### 3.1 UIModule

UI 管理模块，继承自 ModuleBase，实现 `ICancelAsync`（可取消异步对象），负责所有 UI 界面的统一管理。

> **可取消异步**由 `UIModule.Blur.cs` 中的 `CancellationBarrier` 管理。`InitBlur` 为每次初始化创建新栅栏。Shader 加载和 `_OpenAsync` 都通过 `m_barrier.Register()` 登记在途操作，首层截屏沿用开窗时取得的模块令牌。重启时 `ModuleManager.CancelAllAsync()` 等待这些操作取消并清理完毕，销毁时 `ReleaseBlur` 也会触发取消。详见 [Core 模块说明](../Core/README.md) 和 §3.12。

**核心字段：**

| 字段 | 类型 | 说明 |
|------|------|------|
| m_uiGroupDict | Dictionary<EUILayer, UIGroup> | 界面组字典 |
| m_loadingDict | Dictionary<int, string> | 加载中界面字典 |
| m_waitRecycleQueue | Queue<WinBase> | 待回收界面队列 |
| m_winObjPool | ObjectPool<WinObject> | 界面实例对象池 |
| m_blurFrames | `List<BlurFrame>` | 模糊窗口按层级从低到高排列，同层后打开的排在末尾 |
| PkgManager | FuiPkgManager | FUI包管理器 |

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| GroupCount | int | 界面组数量 |
| BlurCacheCount | int | 已登记的模糊窗口数，含被遮挡且等待重建背景的窗口 |
| BlurLevels | int | 栈顶背景实际烘焙的降采样级数（2 或 3），无栈顶或尚未烘焙时为 0 |
| CachePoolRoot | Transform | UI 对象池回收根节点（GRoot/CachePool，常驻失活）；各 UI 对象池的回收节点挂在其下 |

> **池缓存根节点**：`CachePoolRoot` 由 `UIModule.OnInit` 在 `GRoot` 下创建并立即 `SetActive(false)`（`OnDispose` 销毁）。UI 对象池（如 `WinFlyItem` 的 `FlyItemPool`）把自家回收节点 `SetParent(CachePoolRoot, false)` 挂在其下，归还池的闲置对象随父节点保持失活、不渲染；租出挂回界面容器后恢复显示。

**核心方法：**

```csharp
// 打开界面
public void Open<T>(object userData = null) where T : WinBase, new()
public async UniTask<T> OpenAsync<T>(object userData = null) where T : WinBase, new()

// 关闭界面
public void Close<T>() where T : WinBase
public void Close(int serialId)
public void Close(WinBase win)
public void CloseNow<T>() where T : WinBase
public void CloseAll()

// 获取界面
public T Get<T>() where T : WinBase
public WinBase Get(int serialId)
public WinBase GetTop(EUILayer? uiLayer = null)
public WinBase[] GetAllLoaded()

// 查询界面
public bool Has(int serialId)
public bool Has(string winName)
public bool IsLoading(string winName)

// 界面组管理
public bool AddGroup(EUILayer layer)
public UIGroup GetGroup(EUILayer layer)
public bool HasGroup(EUILayer layer)

// 对象池设置
public void SetUILocked(object winUI, bool locked)
public void SetUIPriority(object winUI, int priority)
```

**打开界面流程：**

1. 检查是否已在加载中或已存在
2. 分配临时序列号
3. 尝试从对象池获取实例
4. 如对象池无实例，创建新的 WinBase 实例
5. 检查并加载 UI 包（异步）
6. 创建 FairyGUI 界面组件
7. 初始化界面（Init）
8. 添加到界面组
9. 触发打开回调和事件

### 3.2 WinBase

界面基类，所有 UI 界面必须继承此类。

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| SerialId | int | 界面序列编号 |
| WinUI | GComponent | FairyGUI 显示对象 |
| UserData | object | 用户自定义数据 |
| WinName | string | 界面名称（可重写） |
| PackageName | string | UI包名称（可重写） |
| UIConfig | IUIConfig | UI 配置数据（Game 层 `IUIConfigProvider` 映射 UIConfig 配置表后注入） |
| UIGroup | UIGroup | 所属界面组 |
| Visible | bool | 是否可见 |
| PauseCoveredUI | bool | 是否暂停被覆盖界面（由 UIConfig 配置表设置） |
| Token | CancellationToken | 界面生命周期取消令牌（protected） |

> **生命周期取消令牌**：`WinBase` 内建 `CancellationTokenIssuer`，每次打开（`_OnOpen`）重建 Token（新生命周期）、
> 关闭（`_OnClose`）取消、销毁（`_OnDispose`）释放。窗口内发起的异步任务（网络请求/资源加载）应传 `Token`，
> 界面关闭时自动取消（抛 `OperationCanceledException`——经 UI 事件适配层挂接的处理器会静默，自行发起的 UniTaskVoid 自行捕获）。
> 框架异步 API（Web/Asset/Entity/Scene）的 `CancellationToken` 参数必传。

**生命周期方法：**

```csharp
// 初始化 - 只执行一次
protected virtual void OnInit()

// 打开 - 每次打开时执行
protected virtual void OnOpen()

// 更新 - 每帧执行
protected virtual void OnUpdate(float deltaTime, float unscaledDeltaTime)

// 暂停/恢复
protected virtual void OnPause()
protected virtual void OnResume()

// 被覆盖/恢复
protected virtual void OnBeCover()
protected virtual void OnReveal()

// 关闭
protected virtual void OnClose()

// 回收/销毁
protected virtual void OnRecycle()
protected virtual void OnDispose()

// 自定义动画
protected virtual void DoCustomOpenTween()
protected virtual GTweener DoCustomCloseTween()
```

**事件注册方法：**

```csharp
// 业务事件
public void Subscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs
public void UnSubscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs
public void Broadcast(GameEventArgs eventArgs)
public void BroadcastNow(GameEventArgs eventArgs)

// UI事件
public void AddUIListener(EventListener listener, EventCallback1 callback)
public void SetUIListener(EventListener listener, EventCallback1 callback)
public void RemoveUIListener(EventListener listener, EventCallback1 callback)

// UI事件（异步处理器：签名直接写 async UniTask，调用写法与同步版一致；
// 异常由适配层统一处理——OCE 静默、其余记日志；取消由处理器内部 await 点携带 Token 实现）
public void AddUIListener(EventListener listener, Func<EventContext, UniTask> callback)
public void AddUIListener(EventListener listener, Func<UniTask> callback)
public void SetUIListener(EventListener listener, Func<EventContext, UniTask> callback)
public void SetUIListener(EventListener listener, Func<UniTask> callback)
public void RemoveUIListener(EventListener listener, Func<EventContext, UniTask> callback)
public void RemoveUIListener(EventListener listener, Func<UniTask> callback)

public void ClearUIListener(EventListener listener)
public void ClearAllUIListener()

// 计时器
// 计时器（Start 返回计时器 Id，失败 -1；不需要按 id 操作时可忽略返回值）
public int StartCountdownTimer(float duration, Action finishCallBack = null, ...)
public int StartIntervalTimer(float interval, Action intervalCallback, ...)
public int StartFrameTimer(int frameInterval, Action intervalCallback, ...)
public void PauseTimer(int timerId)
public void ResumeTimer(int timerId)
public void StopTimer(int timerId)
```

### 3.3 UIGroup

界面组，管理同一层级下的多个界面，继承自 FairyGUI 的 GComponent。

**核心字段：**

| 字段 | 类型 | 说明 |
|------|------|------|
| m_uiInfoList | FuLinkedList<WinInfo> | 界面信息链表 |
| m_pause | bool | 组暂停状态 |
| Layer | EUILayer | 界面组层级 |

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| Pause | bool | 是否暂停 |
| UICount | int | 界面数量 |
| CurrentWinBase | WinBase | 当前（顶部）界面 |

**核心方法：**

```csharp
// 初始化
public void Init(EUILayer layer)

// 更新
public void OnUpdate(float deltaTime, float unscaledDeltaTime)

// 界面管理
public void Add(WinBase win)
public void Remove(WinBase win)
public bool Has(int serialId)
public bool Has(string winName)
public bool Has<T>() where T : WinBase
public WinBase Get(int serialId)
public WinBase Get(string winName)
public T Get<T>() where T : WinBase
public WinBase[] GetAll()

// 刷新界面组状态
public void Refresh()
```

**界面组刷新机制：**

```csharp
// 从链表头部开始遍历
var current = m_uiInfoList.First;
var isCover = false;   // 是否覆盖后面的界面
var isPause = m_pause; // 是否暂停的标志

while (current != null)
{
    // 处理被暂停的界面状态
    HandlePauseState(uiInfo, ref isPause);
    
    // 处理被覆盖的界面状态
    HandleCoverState(uiInfo, ref isCover);
    
    current = current.Next;
}
```

### 3.4 FuiPkgManager

FairyGUI 包管理器，负责 UI 包的加载、缓存和卸载管理。

**核心字段：**

| 字段 | 类型 | 说明 |
|------|------|------|
| m_loadedPkgDict | Dictionary<string, UIPackage> | 已加载的包 |
| m_loadingTasks | Dictionary<string, UniTaskCompletionSource<UIPackage>> | 正在加载的任务 |
| m_loadingCts | Dictionary<string, CancellationTokenSource> | 取消令牌源 |
| m_pkgAssetLoaderDict | Dictionary<string, AssetLoadRegister> | 资源加载器 |
| m_pkgRefCountDict | Dictionary<string, int> | 包引用计数 |

**核心方法：**

```csharp
// 包管理
public bool IsLoadedPkg(string pkgName)                  // 包是否已加载
public UniTask<UIPackage> LoadPkgAsync(string pkgName)  // 加载包（含依赖）
public void RemovePkg(string pkgName)                  // 完全移除包（不可恢复）
public void RemoveAllPkg()                             // 完全移除所有包（游戏退出）

// 引用计数
public void AddPkgRef(string pkgName)                   // 添加引用，0→1 时 ReloadAssets，递归递增依赖包
public void SubPkgRef(string pkgName)                   // 减少引用，递归递减依赖包，归零时卸载资源
```

**引用计数与资源生命周期：**

```
加载:
  LoadPkgAsync → 缓存命中 || 异步加载包元数据 + 依赖包

引用:
  AddPkgRef → count++，0→1 时 ReloadAssets（恢复纹理/音频），递归递增依赖包引用
  SubPkgRef → count--，每次递归递减依赖包引用（对称于 AddPkgRef），
              归零时 UnloadAssets（释放纹理/音频）+ UnloadAll（释放 YooAsset 句柄，让 AssetBundle 可卸载）

彻底卸载:
  RemovePkg → 删元数据 + UnloadAll（释放 YooAsset 句柄）+ FGUI 全局缓存移除，
              按引用数递归递减依赖包计数（不可恢复）
  RemoveAllPkg → 全部 RemovePkg（先取消加载中，再移除已加载）
```

| 场景 | 包元数据 | 纹理/音频 |
|------|----------|-----------|
| 首次打开 | 加载（CPU 一次） | 懒加载 |
| 所有引用清零 | 保留 | UnloadAssets + UnloadAll 释放 |
| 再次打开 | 缓存命中 | ReloadAssets 恢复 |
| 游戏退出 | RemoveAllPkg | 全部销毁 |

> 依赖包引用与父包同步增删：A 依赖 B 时，AddPkgRef(A)/SubPkgRef(A) 递归处理 B，多个父包共享 B 时 B 计数正确累积，最后一个引用释放才卸载 B。

**内部调用链：**

```
LoadPkgAsync (公共入口：缓存检查 + 去重 + 任务管理，立即执行)
  └─ LoadPkgTaskAsync (执行加载，完成后缓存；finally 清理任务/CTS 并 Dispose；丢弃任务不残留)
      └─ LoadPkgAndDepPkgAsync (自身 + 依赖)
          ├─ LoadPkgInternalAsync (加载单个包自身，含取消检查)
          │   └─ LoadDescAsync (加载 _fui.bytes) → UIPackage.AddPackage
          └─ LoadDepPkgAsync (并行加载依赖包，跳过已加载/加载中防循环死锁；完成后取消检查)
```

**包加载流程：**

1. 检查是否已加载或正在加载
2. 创建取消令牌源
3. 加载包描述文件（_fui.bytes）
4. 异步加载包内资源
5. 加载依赖包（并行）
6. 缓存并返回包实例

### 3.5 WinInfo

界面信息类，存储界面在组中的状态信息。

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| Win | WinBase | 界面实例 |
| Paused | bool | 是否暂停 |
| Covered | bool | 是否被覆盖 |

### 3.6 WinObject

界面对象池对象，用于对象池管理界面实例。

**核心方法：**

```csharp
// 创建
public static WinObject Create(string winName, WinBase winBase)

// 释放时调用
protected internal override void OnDispose()
```

### 3.7 自定义组件

自定义组件（Comp*）继承自 FairyGUI 的 GComponent / GButton 等，自行持有 `FuiEventRegister`、`EventRegister`、`TimerRegister`，在 `ConstructFromXML` 中创建、`Dispose` 中释放，无需依赖 WinBase。

Gen 组件实现 `IWinLifecycleAware` 并自持令牌签发器：`WinBase._OnClose/_OnOpen` 遍历组件树广播（关闭取消、打开重建），另订阅 `onAddedToStage/onRemovedFromStage` 兜底列表项进池/复用场景（GList item 摘树/挂树时 FGUI 真实派发这两个事件，GObject 层与 displayObject 层同收到同一次派发）。组件内异步 await 统一使用 `Token` 属性（与窗口侧 `WinBase.Token` 对齐）：`UniTask.Delay(5000, cancellationToken: Token)`。**注意**：item 不经池的原地刷新复用（数据更新后直接重绑，不摘/挂树）不会触发兜底事件——上一条数据的在途异步处理器不会被取消，await 返回后会往已被换绑的 item 写旧数据；此类场景应在 renderer 绑定新数据时手动调组件 `OnWinOpened()` 取消在途任务。窗口关闭同时终止组件计时器（`OnWinClosed` 内 `StopAllTimers`，破坏性不重放，与窗口侧口径一致；需要周期任务的业务在开窗/复用时自行重启）。

代理方法可在组件内部直接使用：

```csharp
// UI事件
protected void AddUIListener(EventListener listener, EventCallback1 callback)
protected void RemoveUIListener(EventListener listener, EventCallback1 callback)

// UI事件（异步处理器：签名直接写 async UniTask，签发器为组件自持，异常由适配层统一处理）
protected void AddUIListener(EventListener listener, Func<EventContext, UniTask> callback)
protected void AddUIListener(EventListener listener, Func<UniTask> callback)
protected void SetUIListener(EventListener listener, Func<EventContext, UniTask> callback)
protected void SetUIListener(EventListener listener, Func<UniTask> callback)
protected void RemoveUIListener(EventListener listener, Func<EventContext, UniTask> callback)
protected void RemoveUIListener(EventListener listener, Func<UniTask> callback)

// 业务事件
protected void Subscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs
protected void UnSubscribe<T>(Action<GameEventArgs> handler) where T : GameEventArgs

// 计时器
// 计时器（Start 返回计时器 Id，失败 -1）
protected int StartCountdownTimer(float duration, Action finishCallBack = null, ...)
protected int StartIntervalTimer(float interval, Action intervalCallback, ...)
```

### 3.8 EUILayer 枚举

```csharp
public enum EUILayer
{
    SceneUI = 0,      // 世界场景UI，如HUD、血条
    MainUI = 1500,    // 主界面
    Normal = 2000,    // 一般全屏界面
    Window = 2500,    // 窗口
    Tips = 3000,      // 提示
    Guide = 3500,     // 引导
    Loading = 4000,   // Loading
}
```

### 3.9 EUITweenType 枚举

```csharp
public enum EUITweenType
{
    None,    // 无动画
    Fade,    // 淡入淡出
    Custom,  // 自定义动画
}
```

### 3.10 SafeAreaHelper / GObjectSafeAreaExt

安全区适配工具，用于刘海屏/打孔屏适配。

**SafeAreaHelper** — 封装 Unity `Screen.safeArea`，提供 FairyGUI 坐标下的安全区偏移数据。

| 属性 | 类型 | 说明 |
|------|------|------|
| OffsetX | float | 左侧刘海/打孔宽度（屏幕像素） |
| OffsetY | float | 顶部刘海/状态栏高度（屏幕像素） |
| SafeWidth | float | 安全区宽度（FairyGUI 设计坐标） |
| SafeHeight | float | 安全区高度（FairyGUI 设计坐标） |

| 方法 | 说明 |
|------|------|
| `Refresh()` | 刷新安全区数据，UIModule 初始化时调用 |
| `OnUpdate()` | 每帧检测安全区变化，由 UIModule.OnUpdate 驱动 |

| 事件 | 说明 |
|------|------|
| `OnSafeAreaChanged` | 安全区变化时触发（横竖屏切换、折叠屏等） |

**核心原理：**

```
屏幕 (0,0)
  ←─── 刘海 50px ───→┌──────────────────────────────┐
                      │  GRoot @ (50, 0)              │  ← SetXY(OffsetX, OffsetY)
                      │  size = (SafeWidth, SafeHeight)│  ← 约束在安全区内
                      │                              │
                      │  普通 UI (AdjustNotch=true)    │  ← MakeFullScreen() 填充 GRoot
                      │  自动避让刘海                   │
                      │                              │
  ┌────────────────────┤                              │
  │ 全屏背景            │                              │  ← AdjustNotch=false
  │ SetXY(-50, 0)      │                              │    负偏移跳出 GRoot 覆盖刘海
  │ 整屏尺寸            │                              │
  └────────────────────┴──────────────────────────────┘
```

**GObjectSafeAreaExt** — FairyGUI GObject 扩展方法，不修改 FairyGUI 源码。

| 方法 | 说明 |
|------|------|
| `IgnoreSafeArea(sideExpand, relationType)` | 使组件忽略安全区，扩展到整屏覆盖刘海。`sideExpand` 为每侧额外扩展量（默认 2），`relationType` 为关联类型（默认 Size）。适用于全屏背景、遮罩等独立元素 |

**WinBase.AdjustNotch** — 控制界面是否适配安全区：

| 值 | 行为 | 适用场景 |
|----|------|---------|
| `true`（默认） | 跟随 GRoot，约束在安全区内 | 登录、背包、商店等普通界面 |
| `false` | 填满全屏覆盖刘海 | 全屏背景、遮罩、引导层 |

```csharp
// 安全区变化时（方向切换等），全屏 UI 自动重新计算偏移
// 普通 UI 跟随 GRoot，无需额外处理
```

### 3.11 UI 配置表（UIConfig）

自 v2.x 起，UI 界面的基本属性（Layer、TweenType、TweenDuration、AdjustNotch、PauseCoveredUI）由 `UIConfig` 配置表驱动，不再通过代码 override。

- **配置表路径**: `Config/Excels/Tables/U-UIConfig-c-UI配置表.xlsx`
- **配置来源**: Game 层 `UIConfigProvider`（`Hotfix/Game/Config/UIConfigProvider.cs`）把表行映射为 `IUIConfig`，经 `UIModule.SetUIConfigProvider` 注入；`UIModule.GetUIConfig(winName)` 按窗口名查询（`WinBase.Init` 与 `GuideModule` 共用）。
- **查询配置**: 运行时通过 `win.UIConfig`（`IUIConfig`）获取当前 UI 的配置，各属性自动从配置表读取
- **新增 UI**: 在 Excel 中添加一行（Name 为 key，值取 WinBase.WinName），运行 `gen-client-bin.bat` 重新生成代码
- **配置列说明**:

| 列名 | 类型 | 说明 |
|------|------|------|
| Name | string | UI 标识 key（值取 WinBase.WinName） |
| Layer | EUILayer | 界面层级（SceneUI=0, MainUI=1500, ...） |
| TweenType | EUITweenType | 动画类型（None=0, Fade=1, Custom=2） |
| TweenDuration | float | 动画时长（默认 0.3s） |
| AdjustNotch | bool | 是否适配安全区（默认 true） |
| PauseCoveredUI | bool | 是否暂停被覆盖界面 |
| Blur | bool | 是否背景模糊（全屏界面一般为 false，弹窗一般为 true） |

- **代码加载方式**:

```csharp
// WinBase 内部自动通过 WinName 查询 UIConfig 配置表完成初始化
// 用户无需手动调用，框架在 OnInit 阶段自动完成配置绑定

// 在 UI 代码中访问当前配置
var config = this.UIConfig;
Debug.Log($"Layer={config.Layer}, TweenType={config.TweenType}, Blur={config.Blur}");
```

### 3.12 背景模糊（Background Blur）

在 `UIConfig` 表中把窗口的 `Blur` 列设为 `true` 即可启用。中、高画质下，打开 `WinBag`，再叠加 `WinDialogMessageBox`，最后关闭对话框，`BlurLevels` 依次为 2 → 3 → 2，压暗强度为 0.30 → 0.35 → 0.30。背包缓存仍有效时，关框直接恢复原背景，无需重拍或再次渐入。

**层级与画质**

| 窗口层级及实例 | Low | Medium / High | 压暗强度 `_MaskPower` | 背景渐入 |
|---|---|---|---|---|
| 低于 `EUILayer.Window`，如 `WinBag`（Normal） | 2 级 | 2 级 | 0.30 | 0.25 秒 |
| `EUILayer.Window` 及以上，如 `WinDialogMessageBox`（Window）、`WinReconnecting`（Loading） | 2 级 | 3 级 | 0.35 | 0.20 秒 |

`BakeBlur` 在生成背景时按窗口层级和 `RenderService.Quality` 选级。切换画质会在下次新开或重建背景时生效，已有缓存保留原级数。低画质只限制级数，压暗强度和渐入时间仍按层级取值。参数集中在 `UIModule.Const.cs`。若 `UIConfig.TweenType` 为 `EUITweenType.None` 或 `TweenDuration` 不大于零，直接显示模糊图。

**URP 取景**

`Launcher.unity` 中的 Main Camera 是 Base 相机（Renderer 0），FairyGUI 的 Stage Camera 是其 Overlay（Renderer 1）。`UIModule.BlurCapture.cs` 根据窗口层级和缓存状态选择取景方式。

| 时机 | 取景和恢复方式 |
|---|---|
| 首个模糊窗口打开前 | `OnWinOpeningAsync` 调用 `UICapture.CaptureAsync`，最多等待 3 帧。`UIBlurCaptureFeature` 在通道入队前调用 `UICapture.CanCopy`。只有 `StageCamera.main` 有待处理请求且目标组上方没有可绘制的前景时，才在 `AfterRenderingTransparents` 用 `Blitter` 拷贝场景和已绘制的 UI。 |
| 首拍时发现前景或主屏拷贝返回 `false` | 发现前景时跳过拷贝，下一帧即可结束等待。若开窗请求仍有效且模糊栈仍为空，归还首拍纹理，换用带模板缓冲的原图，调用 `UICapture.CaptureScreen` 同步重绘一次相机栈。仍失败时窗口照常打开，跳过模糊。 |
| 在有效背板之上再开窗口 | `CaptureStack` 临时将渐入进度设为零，露出未压暗的原图。`UICapture.CaptureUI` 使用独立的 `UIOffscreenCamera`（Renderer 2）同步绘制下层 UI，完成后在 `finally` 恢复显示进度。 |
| 依次打开确认框、背包和加载窗 | 背包在确认框下方，先登记序号。关闭确认框后，背包已在模糊栈顶，但仍被同组的加载窗盖住。此时保留登记，不租纹理、不抓屏。加载窗关闭、背包可见后才补拍一次。 |
| 栈顶窗口可见，原图缺失或屏幕宽高比变化 | `RestoreOriginal` 临时隐藏顶窗和背板，`UICapture.CaptureScreen` 通过 `RenderPipeline.StandardRequest` 同步重画整个相机栈。同帧还原相机目标、活动纹理和仍在组内的原窗口，再显示重建的背板。 |
| 等比调整分辨率或仅模糊图丢失 | 若原图仍有效，缩放原图并重新计算模糊，省去相机重拍。 |

`UICapture` 仅在有取景请求时，从高到低检查 `GRoot` 下排序值高于目标窗口组的可见子节点。即使引导和提示未启用模糊，也要排除它们，避免在背景中留下残影。空容器、未启用或已屏蔽的渲染器不会触发重绘。`CaptureScreen` 和 `CaptureUI` 同步绘制时，通过 `Renderer.forceRenderingOff` 暂时屏蔽可绘制的前景，在 `finally` 中还原本次修改过的渲染器。前景的 FairyGUI 可见性和触摸状态保持不变。

`Stage.afterUpdate` 在布局更新后检查栈顶缓存。若本帧舞台已更新，关窗时发现新栈顶缓存失效会立即检查。`RestoreBlurIfNeeded` 在分配纹理前按组和序号查找窗口，已移除则清理登记，暂时不可见则等待。恢复后调用 `Stage.ForceUpdate()` 刷新排序。

**Dual Kawase 烘焙与显示**

- `BlurFrame` 按开窗 `SerialId` 持有原图 `Original` 和模糊图 `Blurred`。两张纹理都从 Unity 临时纹理池租用，格式为 ARGB32，宽高各为屏幕的一半。相机重绘 UI 时原图额外申请带模板缓冲的 24 位深度附件。
- `UIBlurDown` 从半分辨率原图逐级降采样，中心权重 4，四角各 1。2 级降到屏幕宽高的 1/8，3 级降到 1/16。`UIBlurUp` 反向逐级升采样，轴向四点权重各 1，对角四点各 2。仅最后写入 `Blurred` 时应用一次饱和度 `_BlurSaturation = 0.85`。
- `m_blurPyramid` 只在烘焙时租用 1/4、1/8 及按需的 1/16 无深度纹理。升采样回填已读完的上一层，保留原图。`finally` 恢复 `RenderTexture.active`，归还全部中间纹理并清空引用。每个有效缓存只保留两张半分辨率纹理。
- `UIBlurDisplay` 在渐入时混合原图与模糊图，压暗量为 `_MaskPower × _BlurProgress`。叠拍时进度为零，保留原色，避免重复压暗和降饱和度。渐入结束后关闭 `BLUR_FADE`，每像素只采样一次模糊图。

**背板与场景遮挡**

- 栈顶共用一个不拦截点击的全屏 `GImage`（`__UIBlurBackground`），排序值为窗口层级减一。背板显示后，`RenderService.SetSceneOccluded(true)` 将主相机的 `cullingMask` 设为 0，关闭场景阴影和深度纹理请求。**主相机保持启用**，继续调度 Stage Camera。背板隐藏时按当前场景和画质恢复渲染。

**缓存与释放**

1. `InitBlur` 订阅舞台更新，通过 YooAsset 异步加载 `Assets/Bundles/Shader/UIBlurBackground.shader`。若加载完成时模块令牌已取消或已更换，则释放旧句柄，不写回材质。加载或截屏失败时，窗口仍可打开。
2. 开窗任务先持有背景。`CreateFuiWin` 在 `_OnOpen` 和界面组刷新后核对序号及组内状态，再由 `OnWinOpened` 接管。取消、开窗失败或窗口在 `OnOpen` 内自关时，未移交的纹理由开窗任务归还。
3. `Close` 和 `CloseNow` 都通过 `OnWinClosed` 按序号释放背景。关闭栈顶时立即显示下层的有效缓存。若先关闭下层窗口，所有可能拍入该窗口的上层缓存都会失效，等各自成为栈顶且窗口可见后再重建。
4. `ReleaseBlur` 退订舞台回调、取消在途操作、解除场景遮挡并归还全部纹理，同时释放背板、离屏相机和材质。释放 Shader 句柄后调用 `AssetModule.UnloadAsset` 卸载资源。

## 4. 使用示例

### 4.1 创建自定义 UI 界面

```csharp
using Hotfix.Framework.UI;
using FairyGUI;
using UnityEngine;

// 自定义主界面
public class WinMain : WinBase
{
    // 界面名称
    public override string WinName => "WinMain";
    
    // UI包名称
    public override string PackageName => "Main";
    
    // 以下属性（Layer、AdjustNotch、TweenType、TweenDuration、PauseCoveredUI）
    // 不再通过代码 override，改为在 UIConfig 配置表中设置。
    // 在 Excel 中添加一行（WinName = "WinMain"）并配置各列即可，
    // 运行时通过 win.UIConfig 获取配置。
    // 详见 [UI 配置表（UIConfig）](#311-ui-配置表uiconfig) 小节。
    
    // 界面组件引用
    private GButton m_startButton;
    private GButton m_settingButton;
    
    // 初始化界面
    protected override void OnInit()
    {
        // 获取界面组件
        m_startButton = WinUI.GetChild("start_btn") as GButton;
        m_settingButton = WinUI.GetChild("setting_btn") as GButton;
        
        // 注册按钮事件
        AddUIListener(m_startButton.onClick, OnStartButtonClick);
        AddUIListener(m_settingButton.onClick, OnSettingButtonClick);
        
        Debug.Log("主界面初始化完成");
    }
    
    // 界面打开
    protected override void OnOpen()
    {
        Debug.Log("主界面打开");
    }
    
    // 界面更新
    protected override void OnUpdate(float elapseSeconds, float realElapseSeconds)
    {
        // 每帧更新逻辑
    }
    
    // 界面关闭
    protected override void OnClose()
    {
        Debug.Log("主界面关闭");
    }
    
    private void OnStartButtonClick(EventContext ctx)
    {
        Debug.Log("开始游戏按钮点击");
    }
    
    private void OnSettingButtonClick(EventContext ctx)
    {
        Debug.Log("设置按钮点击");
        CloseSelf();
    }
}
```

### 4.2 打开和关闭界面

```csharp
using Hotfix.Framework.UI;
using UnityEngine;

public class GameController : MonoBehaviour
{
    private UIModule m_uiModule;
    
    private void Start()
    {
        // 获取 UI 管理器
        m_uiModule = ModuleManager.GetModule<UIModule>();
        
        // 打开主界面
        m_uiModule.Open<WinMain>();
        
        // 异步打开设置界面
        OpenSettingAsync();
    }
    
    private async void OpenSettingAsync()
    {
        var settingWin = await m_uiModule.OpenAsync<WinSetting>();
        if (settingWin != null)
        {
            Debug.Log("设置界面打开成功");
        }
    }
    
    private void CloseMainWin()
    {
        // 关闭主界面
        m_uiModule.Close<WinMain>();
    }
    
    private void OnDestroy()
    {
        // 关闭所有界面
        m_uiModule?.CloseAll();
    }
}
```

### 4.3 自定义动画效果

```csharp
public class AnimatedWin : WinBase
{
    public override string WinName => "AnimatedWin";
    // TweenType 不再通过代码 override，改为在 UIConfig 配置表中设置 EUITweenType.Custom。
    // 详见 [UI 配置表（UIConfig）](#311-ui-配置表uiconfig) 小节。
    
    // 自定义打开动画
    protected override void DoCustomOpenTween()
    {
        // 缩放动画
        WinUI.scale = Vector2.zero;
        WinUI.TweenScale(Vector2.one, UIConfig.TweenDuration)
              .SetEase(EaseType.BackOut);
    }
    
    // 自定义关闭动画
    protected override GTweener DoCustomCloseTween()
    {
        // 旋转缩放动画
        return WinUI.TweenScale(Vector2.zero, UIConfig.TweenDuration)
                     .SetEase(EaseType.BackIn);
    }
}
```

### 4.4 设置界面层级

界面的层级不再在代码中 override，改为在 UIConfig 配置表中设置。

在 Excel 配置表（`Config/Excels/Tables/U-UIConfig-c-UI配置表.xlsx`）中，为每个 UI 设置对应的 Layer 列值：

| Layer 列值 | EUILayer 枚举 | 用途 |
|-----------|--------------|------|
| SceneUI (0) | EUILayer.SceneUI | 世界UI - HUD、血条等 |
| MainUI (1500) | EUILayer.MainUI | 主界面 |
| Normal (2000) | EUILayer.Normal | 普通全屏界面 |
| Window (2500) | EUILayer.Window | 窗口界面 |
| Tips (3000) | EUILayer.Tips | 提示界面 |
| Guide (3500) | EUILayer.Guide | 引导界面 |
| Loading (4000) | EUILayer.Loading | Loading界面 |

代码中只需声明 WinName 和 PackageName，运行时框架自动根据 WinName 查询 UIConfig 获取层级等配置。

### 4.5 界面组操作

```csharp
public class UIGroupExample : MonoBehaviour
{
    private UIModule m_uiModule;
    
    private void Start()
    {
        m_uiModule = ModuleManager.GetModule<UIModule>();
        
        // 获取界面组
        var mainUIGroup = m_uiModule.GetGroup(EUILayer.MainUI);
        
        // 暂停界面组
        mainUIGroup.Pause = true;
        
        // 恢复界面组
        mainUIGroup.Pause = false;
        
        // 获取当前界面组中的界面数量
        int uiCount = mainUIGroup.UICount;
        
        // 获取当前界面
        var currentWin = mainUIGroup.CurrentWinBase;
    }
}
```

### 4.6 事件订阅与广播

订阅放 `OnInit`（每实例一次）：框架在窗口关闭时自动挂起订阅（总线退订、账本保留）、打开时自动重放，业务无需在 OnClose 手动退订——也**不要**用 `UnSubscribeAll`（全清语义，会连同框架自身订阅一起清掉）。

```csharp
public class EventExampleWin : WinBase
{
    public override string WinName => "EventExample";
    
    protected override void OnInit()
    {
        // 订阅事件（OnInit 期，每实例一次；关窗自动挂起、开窗自动重放）
        Subscribe<PlayerLevelUpEventArgs>(OnPlayerLevelUp);
        Subscribe<GoldChangedEventArgs>(OnGoldChanged);
    }
    
    protected override void OnOpen()
    {
        // 广播事件（OnOpen 只做数据刷新，勿在此订阅）
        Broadcast(UIOpenedEventArgs.Create(this));   // 事件参数类按 Event README §4.4 模板定义
    }
    
    private void OnPlayerLevelUp(GameEventArgs e)
    {
        Debug.Log("玩家升级了！");
    }
    
    private void OnGoldChanged(GameEventArgs e)
    {
        Debug.Log($"金币变化: {e.Data}");
    }
}
```

> 机制细节（挂起/重放触发时机、账本对称性、Clear 复位）见 Event 模块 README §4.2 生命周期契约。

### 4.7 UI 交互事件与异步处理器（UniTask）

#### 4.7.1 设计说明（What / Why / How）

**What**：交互事件处理器支持同步（`void`）与异步（`async UniTask`）两种签名，调用点写法完全一致。签名选择权在业务侧、编译期自动分流——异步意图是写逻辑的人的事，不是导出/框架的事；首次 genCode 生成的同步桩（`private void OnBtnXxx(EventContext ctx) { }`）只是占位，需要异步时改一行签名即可，`InitUIEvent` 调用点不用动（且手写层只在首次导出生成、永不覆盖）。

**Why**：FairyGUI 的事件委托是 `void EventCallback1(EventContext)`——引擎不认识 UniTask。没有这层机制时，每个异步交互都要"void 门面 + UniTaskVoid 主体 + .Forget() + 自己 try/catch"四件套，且**没有任何取消保障**（窗口关了，在途请求照跑完并写脏 UI）。四条关键裁决及理由：

| 裁决 | 理由 | 被否决的方案 |
|---|---|---|
| 薄适配：防连点不做 | 防连点是业务语义（各界面策略不同），框架管了反而堵路 | 框架自动禁用组件 |
| 取消 = 业务 await 点携带 Token | `AttachExternalCancellation` 经 Play 探针实测是**假取消**：只断最外层 await，处理器内部的 Delay/请求作为孤儿照跑；且 token 已取消时业务异常被 `Forget()` 吞进未观察通道 | 包装层自动挂签发器 |
| 组件自持签发器 + 窗口广播 | 组件实例跨多次开窗存活、无窗口引用；`onAddedToStage/onRemovedFromStage` 是 GList 进出池的真实派发点，天然覆盖虚拟列表 | 窗口透传签发器（虚拟列表漏注入）、FGUI 原生可见性事件（窗口隐藏不派发任何事件） |
| 注册链路不接收签发器 | 取消与注册彻底解耦：包装只管"等待 + 异常契约"，Token 由调用方基类/模板提供 | 保留参数装样子 |

**How（机制如何运转，一条点击的完整旅程）**：

```
玩家点击 → FairyGUI 总线同步调包装回调 Invoke(ctx)
  → InvokeCoreAsync 调用并等待业务处理器，处理器未完成时才挂起
      → 处理器里 await WebModule.PostAsync<T>(url, req, Token)   ← 取消挂在这里
  → 处理器跑完：结果被完整消化（OCE 静默吞 / 其他异常 LogError）

窗口关闭 → _OnClose → Cancel + 广播全树（IWinLifecycleAware）
  → 组件 OnWinClosed：Cancel 自己的签发器 + 停计时器
  → 所有"await 带了 Token"的地方原生中止 → OCE 沿链传到包装层被吞

窗口重开 → _OnOpen → Recreate + 广播 → 组件 OnWinOpened：新生命周期

列表项进出池 → FGUI 真实派发 stage 事件 → 兜底 Cancel/Recreate（窗口广播管不到出池期间）
```

三层各管一段：**包装层**（等完 + 异常契约）、**生命周期层**（Recreate/Cancel 驱动，三重触发：窗口广播 / stage 兜底 / Dispose）、**业务层**（await 带 Token）。

性能：`BroadcastWinLifecycle` 是 O(组件树节点数) 全树遍历，零堆分配（模式匹配 + 数组索引，无 LINQ/委托），只在窗口开关频率触发——与同帧的 `RefreshAllL10n`（同为 O(N) 全树遍历）及 FGUI 首次树构建/SetActive 级联同级，是开窗路径最便宜的工作之一，无需命中缓存。

#### 4.7.2 用法

UI 交互事件处理器支持同步（`void`）与异步（`async UniTask`）两种签名，调用写法完全一致，重载解析自动分流：

```csharp
protected override void OnInit()
{
    // 同步与异步处理器写法一致，按方法签名自动匹配重载
    AddUIListener(btnLogin.onClick, OnBtnLoginClickAsync); // async UniTask 版本
    AddUIListener(inputName.onChanged, OnInputChanged);    // void 版本
}

// 异步处理器：直接 await，无需"void 包装方法 + UniTaskVoid 主体 + .Forget()"三件套，无需 try/catch
private async UniTask OnBtnLoginClickAsync(EventContext ctx)
{
    var rsp = await ModuleManager.GetModule<WebModule>().PostAsync<RspLogin>(url, req, Token); // Token 必传（铁律）
    // ...后续逻辑
}

// 不需要 EventContext 时用无上下文签名
private async UniTask OnInputChanged()
{
    // ...
}
```

**异常与取消契约**（由框架适配层 `FuiEventRegister.FuiAsyncBinding` 统一处理）：

- **异常**：`OperationCanceledException` 静默吞（生命周期约定）；其余异常 `FuLogger.LogError`——业务处理器内无需 try/catch；
- **取消**：由处理器内部 await 点携带 `Token` 实现——网络/资源类 API 按铁律必传 `Token`，延时类须显式传（`UniTask.Delay(5000, cancellationToken: Token)`，注意该重载第二位置参数是 `bool ignoreTimeScale`，Token 必须用命名参数）。窗口关闭（`_OnClose`）时在途处理器于自身 await 点原生取消，`OCE` 沿链传播至适配层静默。未携带 Token 的 await（如裸 `UniTask.Delay`）窗口关闭后**不会**被中断；
- **Gen 组件内**：取消时机由组件**自持签发器**驱动——`WinBase` 开关窗口时遍历组件树广播（`IWinLifecycleAware`），列表项进池/复用由挂树/摘树事件兜底；业务 await 点携带 Token（组件的签发器 Token）的要求不变；
- `SetUIListener` / `RemoveUIListener` 提供对称异步重载，移除按原始委托值语义（Target+Method）匹配；
- **防连点不在框架层**：处理器在途期间重复触发会再次执行，需要互斥的界面自行控制（如点击后 `btn.enabled = false`）。

### 4.8 计时器使用

```csharp
public class TimerExampleWin : WinBase
{
    public override string WinName => "TimerExample";
    
    protected override void OnOpen()
    {
        // 启动倒计时
        StartCountdownTimer(10f, () => Debug.Log("倒计时结束"));
        
        // 启动间隔计时器
        StartIntervalTimer(1f, () => Debug.Log("每秒执行"), repeatCount: 5, immediate: true);
        
        // 启动帧间隔计时器
        StartFrameTimer(30, () => Debug.Log("每30帧执行"));
    }
    
    protected override void OnPause()
    {
        // 暂停所有计时器
        PauseAllTimers();
    }
    
    protected override void OnResume()
    {
        // 恢复所有计时器
        ResumeAllTimers();
    }
    
    protected override void OnClose()
    {
        // 停止所有计时器
        StopAllTimers();
    }
}
```

### 4.9 监听界面事件

```csharp
public class UIEventListener : MonoBehaviour
{
    private UIModule m_uiModule;
    private EventModule m_eventModule;
    
    private void Start()
    {
        m_uiModule = ModuleManager.GetModule<UIModule>();
        m_eventModule = ModuleManager.GetModule<EventModule>();
        
        // 订阅界面打开成功事件
        m_eventModule.Subscribe<OpenUISuccessEventArgs>(OnOpenSuccess);
        
        // 订阅界面关闭完成事件
        m_eventModule.Subscribe<CloseUICompleteEventArgs>(OnCloseComplete);
        
        // 订阅界面可见性变化事件
        m_eventModule.Subscribe<ChangeUIVisibleEventArgs>(OnVisibleChanged);
    }
    
    private void OnOpenSuccess(GameEventArgs e)
    {
        var args = e as OpenUISuccessEventArgs;
        Debug.Log($"界面打开成功: {args.Win.WinName}");
    }
    
    private void OnCloseComplete(GameEventArgs e)
    {
        var args = e as CloseUICompleteEventArgs;
        Debug.Log($"界面关闭完成: {args.WinName}");
    }
    
    private void OnVisibleChanged(GameEventArgs e)
    {
        var args = e as ChangeUIVisibleEventArgs;
        Debug.Log($"界面可见性变化: {args.Win.WinName}, 可见: {args.Visible}");
    }
    
    private void OnDestroy()
    {
        // 非池化 MonoBehaviour 销毁时逐个退订（UnSubscribeAll 属 EventRegister 全清语义，非模块 API）
        m_eventModule.Unsubscribe<OpenUISuccessEventArgs>(OnOpenSuccess);
        m_eventModule.Unsubscribe<CloseUICompleteEventArgs>(OnCloseComplete);
        m_eventModule.Unsubscribe<ChangeUIVisibleEventArgs>(OnVisibleChanged);
    }
}
```

### 4.10 自定义组件

```csharp
// 自定义组件（Comp*）由 FGUI 插件自动生成 .Gen.cs，手写 partial 类补充逻辑
public partial class CompRedDot : GComponent
{
    private void OnInit()
    {
        // 初始化时 Register 已在 ConstructFromXML 中创建好，可直接使用
        Subscribe<RedDotChangedEventArgs>(OnRedDotChanged);
    }
    
    private void OnDispose() { }
    
    public void SetData(int count)
    {
        txtCount.text = count.ToString();
        imgRedDot.visible = count > 0;
    }
    
    private void OnRedDotChanged(GameEventArgs e)
    {
        // 更新红点显示
    }
}
```

## 5. 目录结构

```
Hotfix.Framework/UI/
├── UIModule.cs                    # UI管理模块主类（初始化/帧更新/释放/安全区）
├── UIModule.Const.cs              # UI管理模块常量分部（窗口池默认参数/背景模糊参数，单一事实源）
├── UIModule.Open.cs               # 打开界面功能
├── UIModule.Close.cs              # 关闭界面功能
├── UIModule.Get.cs                # 获取界面功能
├── UIModule.UIGroup.cs            # 界面组管理
├── UIModule.Blur.cs               # 背板显示、窗口层级、纹理所有权和模块取消
├── UIModule.BlurCapture.cs        # BlurFrame、首拍、叠拍、Dual Kawase 烘焙和缓存恢复
├── UIGroup.cs                     # 界面组
├── View/
│   ├── WinBase.cs                 # 界面基类
│   ├── WinBase.Life.cs            # 生命周期方法（含 IWinLifecycleAware 组件树广播）
│   ├── WinBase.EventRegister.cs   # 事件注册功能
│   ├── WinBase.TimerRegister.cs   # 计时器功能
│   ├── WinBase.UIEventRegister.cs # UI事件功能
│   ├── IWinLifecycleAware.cs      # 组件窗口生命周期广播接口
│   ├── WinInfo.cs                 # 界面信息
│   └── WinObject.cs               # 界面对象池对象
├── Utility/
│   ├── SafeAreaHelper.cs          # 安全区辅助工具
│   └── GObjectSafeAreaExt.cs      # GObject安全区扩展方法
├── Fui/
│   ├── FuiPkgManager.cs           # FUI包管理器
│   ├── FuiPkgManager.Ref.cs       # FUI包管理器引用计数分部
│   ├── FuiEventRegister.cs        # FUI事件注册器
│   └── CustomLoader.cs            # 自定义加载器
├── Event/
│   ├── OpenUISuccessEventArgs.cs  # 打开成功事件
│   ├── OpenUIFailureEventArgs.cs  # 打开失败事件
│   ├── CloseUICompleteEventArgs.cs # 关闭完成事件
│   └── ChangeUIVisibleEventArgs.cs # 可见性变化事件
└── README.md                      # 本文档
```

> 注：`EUILayer` / `EUITweenType` 枚举为 Luban 生成代码（`fw` 分组），命名空间为 `Hotfix.Framework.Config`（文件位于 `Framework/Config/AutoGen/`），不在 UI 模块目录。

## 6. 依赖模块

- **Core**: 提供 ModuleBase 基类、日志工具、链表等数据结构
- **Event**: 提供事件系统支持
- **Timer**: 提供计时器功能
- **ObjectPool**: 提供对象池管理
- **ReferencePool**: 提供引用池管理
- **Asset**: 提供资源加载功能
- **Localization**: 提供本地化支持
- **FairyGUI**: UI 框架
- **[AOT.Framework.Rendering](../../../AOT/Framework/Rendering/)** 提供 URP 截屏、离屏相机和场景遮挡控制。
- **UniTask**: 异步任务支持

## 7. 设计特点

### 7.1 层级管理

使用 EUILayer 枚举定义 7 个层级，每个层级对应一个 UIGroup：

- 层级值越大，显示在越上层
- 每个层级独立管理自己的界面列表
- 支持层级暂停/恢复

### 7.2 界面生命周期

完整的 10 个生命周期阶段：

1. **OnInit**：初始化，只执行一次
2. **OnOpen**：打开，每次打开执行
3. **OnUpdate**：更新，每帧执行
4. **OnPause**：暂停，界面被暂停时执行
5. **OnResume**：恢复，从暂停恢复时执行
6. **OnBeCover**：被覆盖，被其他界面遮挡时执行
7. **OnReveal**：恢复显示，从被遮挡恢复时执行
8. **OnClose**：关闭，界面关闭时执行
9. **OnRecycle**：回收，界面回收时执行
10. **OnDispose**：销毁，界面销毁时执行

### 7.3 对象池管理

- 界面实例使用 ObjectPool 管理
- 支持设置锁定和优先级
- 自动释放策略减少内存占用

### 7.4 包管理

- 使用引用计数管理包生命周期
- 支持依赖包自动加载
- 异步加载避免阻塞主线程

### 7.5 动画系统

三种动画类型：

- **None**：无动画
- **Fade**：淡入淡出
- **Custom**：自定义动画（重写方法实现）

### 7.6 事件系统

- 内置 EventRegister 管理业务事件
- FuiEventRegister 管理 UI 事件（支持同步/异步处理器，见 §4.7）
- 自定义组件自持 Register，独立管理事件和计时器
- UI 事件的三条通道各有分工：**冒泡**（onClick 等输入类，沿 UI 树向上）用于横切关注（整窗点击音效/埋点/引导拦截，祖先层用 `ctx.initiator` 分辨来源）；**语义事件**（EventRegister 广播，平的事件总线）用于组件向窗口上抛业务逻辑（嵌套零转发）；**直派**（onChanged 等状态类，只通知自己）用于控件状态的直接订阅。业务逻辑不上冒泡、UI 几何不进总线

### 7.7 安全区适配

刘海屏/打孔屏适配方案，核心思路：

1. **GRoot 移位**：UIModule 初始化时，将 GRoot 移动到安全区起始位置，并缩放到安全区大小
2. **普通 UI 自动适配**：挂载在 GRoot 下的 UI 自动约束在安全区内，无需额外处理
3. **全屏 UI 反向偏移**：需要覆盖刘海的界面在 UIConfig 配置表中把 AdjustNotch 设为 false，框架自动通过负偏移让其扩展到 GRoot 之外
4. **方向切换检测**：SafeAreaHelper 每帧比对 `Screen.safeArea`，变化时触发回调重新适配

```
横屏示例（刘海在左侧）：
  ┌─刘海─┬─────────────────────────┐
  │      │ GRoot (安全区)           │
  │←50px→│ ← 普通 UI 在此区域内 →   │
  │      │                         │
  ├──────┤                         │
  │ 全屏背景（负偏移覆盖刘海）       │
  └──────┴─────────────────────────┘
```

## 8. 应用场景

1. **游戏主界面系统**：主菜单、设置、商店等
2. **HUD 系统**：血条、小地图、技能栏等
3. **弹窗系统**：提示、确认框、奖励展示等
4. **Loading 界面**：场景切换、资源加载等
5. **引导系统**：新手引导、功能引导等

## 9. 注意事项

1. **线程安全**：所有 UI 操作应在主线程执行
2. **资源管理**：及时关闭不再使用的界面，释放资源
3. **对象池配置**：合理配置对象池参数，平衡内存和性能
4. **包引用计数**：注意包的引用计数管理，避免内存泄漏
5. **动画回调**：自定义动画需要正确调用回调
6. **事件清理**：界面关闭时清理所有事件监听
7. **模糊 Shader** 已加入 Always Included Shaders。`Assets/Rendering/UI.shadervariants` 由 `Launcher.WarmupAsync` 分帧预热。降、升采样通道同属 `PassType.ScriptableRenderPipeline`，均无额外关键字。显示通道用 `BLUR_FADE` 区分渐入和稳定显示。修改关键字或通道时同步检查 `UIShaderVariants.GetVariants`，再执行 `FuFramework/渲染/收集界面着色器变体`。
8. **冻结画面**只保留取景时的内容。若背后有转圈动画，模糊图中的转圈会停在截取时的状态。
9. **排查重复截屏**时观察 `UICapture.ScreenCaptures`（主屏拷贝和整栈重绘合计）和 `UICapture.OverlayCaptures`（叠层离屏拍摄）的增量。稳定显示时两者都应保持不变。`BlurCacheCount` 统计已登记的窗口。例如背包被加载窗盖住、等待首次补拍时，可看到 `BlurCacheCount = 1`、`BlurLevels = 0`，揭开后 `ScreenCaptures` 才增加 1。
10. **取消与重启**遵循 §3.1 和 §3.12 的资源释放约定。

### 外部图片加载与复用

`CustomLoader` 按完整网络地址共享同一次下载。控件销毁只取消自己的等待，其他控件仍可接收图片。即使所有控件都已离开，下载仍可完成并写入缓存。UI 模块销毁时调用 `CustomLoader.ClearCache()`，取消旧批次下载并清理内存缓存。旧结果不能覆盖新批次的同址请求。

控件回池时保留当前图片。复用时若数据已变化，先清空或换成目标图片。加载完成时，控件会核对地址、请求序号、缓存批次和销毁状态。例如从 A 切到 B 后又切回 A，只有最后一次请求能更新画面。旧请求失败也不会显示错误图标。本地资源使用独立句柄，过期或重复的句柄由加载器释放。

缓存和使用图片的控件分别持有 `NTexture` 引用。缓存替换、驱逐或清空时只归还缓存的引用。比如两个控件显示同一张图，第 65 个地址使首图被淘汰时，两处仍能显示。一个控件换图后，另一个仍可用原图。最后一份引用归零后，旧条目释放自己的纹理及本地资源句柄。同地址重新加载的新条目不受影响。缓存容量只限制缓存条目数，仍被控件持有的纹理可在缓存外继续存活。

## 10. 常见问题

### Q1: 如何传递数据给界面？

A: 使用 userData 参数：

```csharp
var data = new PlayerData { Name = "Player1", Level = 10 };
m_uiModule.Open<PlayerInfoWin>(data);
```

在 OnInit 或 OnOpen 中通过 UserData 属性获取：

```csharp
protected override void OnOpen()
{
    var data = UserData as PlayerData;
    // 使用数据更新界面
}
```

### Q2: 如何实现界面栈管理？

A: 使用 CloseSelf() 关闭当前界面，框架会自动处理被覆盖界面的恢复：

```csharp
// 在按钮回调中
private void OnBackButtonClick()
{
    CloseSelf(); // 关闭当前界面，自动恢复上一个界面
}
```

### Q3: 如何预加载 UI 包？

A: 使用 PkgManager：

```csharp
await m_uiModule.PkgManager.LoadPkgAsync("Main");
```

### Q4: 如何获取当前最顶部的界面？

A: 使用 GetTop：

```csharp
// 获取指定层级的顶部界面
var topWin = m_uiModule.GetTop(EUILayer.Window);

// 获取所有层级中最顶部的界面
var topWin = m_uiModule.GetTop();
```
