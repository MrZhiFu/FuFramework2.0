# FuFramework Download Module

## 1. 简介

FuFramework Download 模块是游戏框架的下载管理系统，基于任务池架构实现高效的并发下载调度。该模块使用 `UnityWebRequest` 作为底层下载引擎，支持断点续传、下载速度计算、超时控制和丰富的下载事件系统。

## 2. 核心特性

- **任务池调度**：基于 `TaskPool` 的任务调度机制，支持并发下载和优先级控制
- **断点续传**：通过 `DownloadHandler` 支持 HTTP Range 请求，实现断点续传
- **速度监控**：`DownloadCounter` 通过链表节点实时计算下载速度
- **超时控制**：下载超时为模块常量（固定 30 秒），不可按任务调整
- **异步支持**：基于 `UniTask` 的 async/await 异步模式
- **丰富事件**：覆盖下载开始、进度更新、成功、失败全流程事件

## 3. 核心概念

### 3.1 下载架构

```
┌─────────────────────────────────────────────────────────────┐
│                     DownloadModule                           │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  m_taskPool (TaskPool<DownloadTask>)                │   │
│  │  任务调度与并发控制，内嵌 N 个 DownloadAgent：        │   │
│  │    DownloadAgent → UnityWebRequestDownloadAgentHelper │   │
│  │                → DownloadHandler（接收数据流）        │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  m_downloadingTaskDict (serialId → DownloadData)    │   │
│  │  下载中任务登记，并持有异步完成信号(Tcs)              │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  m_downloadCounter (DownloadCounter + CounterNode)  │   │
│  │  实时下载速度计算                                    │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
```

### 3.2 下载任务状态

```
Todo → Doing → Done
         ↓
       Error
```

## 4. 核心类说明

### 4.1 DownloadModule

下载管理模块，继承自 `ModuleBase`。采用分片组织：`DownloadModule.cs` 承载生命周期与内部实现，公共 API（配置属性及添加/移除/查询接口）统一收敛在 `DownloadModule.API.cs`。模块内部实现类均已独立为 `Task/`、`Agent/` 下的顶层 `internal` 类，不再作为模块嵌套类。

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| `Paused` | `bool` | 是否暂停任务池调度（详见 5.4；仅冻结调度与检测，不中断网络收发） |
| `TotalAgentCount` | `int` | 总下载代理数量 |
| `FreeAgentCount` | `int` | 空闲代理数量 |
| `WorkingAgentCount` | `int` | 工作中下载代理数量 |
| `WaitingTaskCount` | `int` | 等待中的下载任务数量 |
| `CurrentSpeed` | `float` | 当前下载速度（字节/秒） |

**核心方法：**

```csharp
// 添加下载任务（可选参数：标签/优先级/自定义数据；写盘临界与超时为模块常量直取，无配置属性）
int AddDownload(string downloadedFullPath, string downloadUri, CancellationToken token, string taskTag = null, int priority = 0, object userData = null)

// 异步下载（await 方式）
UniTask<bool> AddDownloadAsync(string downloadPath, string downloadUri, CancellationToken token, string taskTag = null, int priority = 0, object userData = null)

// 移除下载任务
bool RemoveDownload(int serialId)
int RemoveDownloads(string taskTag)
int RemoveAllDownloads()
```

**调用方取消**

两个入口都要求在下载地址后传入调用方的生命周期令牌。旧调用若使用位置参数，原来的标签、优先级和自定义数据依次后移，迁移后重新编译。

- 调用前已取消或模块正在退出时不入队。同步入口返回 `-1`，异步入口返回 `false`。
- 取消通知通过 `UniTask.Post` 转到主线程，按序列号和原登记对象核对归属。排队任务取消后不发起请求，活动任务中止传输并保留有效断点。已结束任务的迟到通知不会移除新任务。
- 成功返回 `true`。最终失败、取消、手动移除或模块退出时，原等待只完成一次，返回 `false`。模块在唤醒等待方前释放取消注册。

### 4.2 DownloadAgent

下载代理（模块内部实现类，位于 `Agent/DownloadAgent.cs`，实现 `ITaskAgent<DownloadTask>`）。每个代理持有一个 `UnityWebRequestDownloadAgentHelper`，真正驱动一次下载。

**核心功能：**
- 通过 `UnityWebRequestDownloadAgentHelper` + `DownloadHandler` 执行 HTTP 下载
- 独占写入 `.download` 临时文件，核对响应、进度和落盘长度后才替换正式文件
- 管理下载超时与错误处理
- 驱动模块的进度/成功/失败事件与速度统计

**中断后恢复**

下载代理通过 `DownloadResumeRecord` 在临时文件旁保存 `.download.resume` 记录，包含地址摘要、强 ETag、文件总长、已写长度和记录校验值。再次发起任务时，地址和实际长度必须匹配有效记录。旧版临时文件没有记录，或服务器只提供弱 ETag 时，从头下载。记录校验值用于发现记录损坏，不验证临时文件内容。

例如，文件共 10 字节，已保存前 3 字节。续传请求带上 `Range: bytes=3-` 和原强 ETag 对应的 `If-Range`。

- 收到 206 时，先核对 `Content-Range: bytes 3-9/10` 和强 ETag。区间正确但版本无法确认时，同一任务最多再发一次完整请求。
- 收到 200 时，先清空临时文件并重置进度，再写入完整响应。显式指定起止位置的请求只接受匹配区间的 206。
- 续传请求收到 HTTP 416 时，原代理先使断点记录失效，清空临时文件并重置进度和计时，再发一次不带 Range 的完整请求。任务 ID、令牌和等待保持不变，首次 416 不发失败事件。清理失败或完整请求再次收到 416 时终止，保留已有正式文件。错误文本出现 416 不触发重试。
- 错误区间不写盘。当前所有入口均拒绝非 `identity` 的内容编码，包括压缩的完整响应。服务端应避免对下载文件动态压缩，并在文件变化时更新强 ETag。

### 4.3 DownloadTask

下载任务（模块内部实现类，位于 `Task/DownloadTask.cs`），继承 `TaskBase`，封装单次下载的元数据，并经引用池创建与复用。

| 属性 | 说明 |
|------|------|
| `Status` | 下载任务状态（`EDownloadTaskStatus`：Todo/Doing/Done/Error） |
| `DownloadedFullPath` | 下载后存放全路径 |
| `DownloadUri` | 远程下载地址 |
| `Token` | 调用方的取消令牌，任务归池时清空 |

> `SerialId`/`Tag`/`Priority`/`UserData`/`Description` 等继承自 `TaskBase`。
> 写盘临界（`DownloadModule.FLUSH_SIZE_BYTES` = 1 MiB）与超时（`DownloadModule.TIMEOUT_SECONDS` = 30f）为模块常量，代理处直取，不在任务上配置。

### 4.4 DownloadCounter

下载计数器（模块内部实现类，位于 `Agent/DownloadCounter.cs`），使用链表节点（`DownloadCounterNode`）记录历史下载量，实时计算下载速度。

### 4.5 UnityWebRequestDownloadAgentHelper 与 DownloadHandler

`UnityWebRequestDownloadAgentHelper`（位于 `Helper/UnityWebRequestDownloadAgentHelper.cs`）是基于 `UnityWebRequest` 的下载辅助器，支持：
- HTTP Range 断点续传
- HTTPS 请求沿用 Unity 所在平台的默认证书校验。普通下载和两种续传入口均不设置自定义证书处理器。接入新平台时，分别用可信和不受信任的证书验证实际行为。
- 通过独立的 `DownloadHandler`（`Helper/DownloadHandler.cs`，继承 `DownloadHandlerScript`）接收数据流，并广播字节/长度更新事件

### 4.6 下载事件

| 事件类 | 说明 |
|------|------|
| `DownloadStartEventArgs` | 下载开始事件 |
| `DownloadUpdateEventArgs` | 下载进度更新事件 |
| `DownloadSuccessEventArgs` | 下载成功事件 |
| `DownloadFailureEventArgs` | 下载失败事件 |

## 5. 使用示例

### 5.1 基本下载

调用方传入自己的生命周期令牌。以下示例在已引入 `System.Threading`、`Cysharp.Threading.Tasks`、`UnityEngine` 和下载模块命名空间的类中使用。

```csharp
public UniTask<bool> DownloadFileAsync(DownloadModule module, CancellationToken token)
{
	return module.AddDownloadAsync(
		downloadPath: Application.persistentDataPath + "/config.json",
		downloadUri: "https://cdn.example.com/config.json",
		token: token);
}
```

### 5.2 批量下载

同一批下载可以共用调用方令牌。取消该令牌会中止本批尚未完成的任务，已完成的结果保持不变。

```csharp
public async UniTask<bool[]> DownloadMultipleFilesAsync(DownloadModule module, CancellationToken token)
{
	var root = Application.persistentDataPath;
	var downloads = new[]
	{
		module.AddDownloadAsync(root + "/file1.bundle", "https://cdn.example.com/file1.bundle", token),
		module.AddDownloadAsync(root + "/file2.bundle", "https://cdn.example.com/file2.bundle", token),
		module.AddDownloadAsync(root + "/file3.bundle", "https://cdn.example.com/file3.bundle", token)
	};

	return await UniTask.WhenAll(downloads);
}
```

### 5.3 监听下载事件

```csharp
var eventModule = ModuleManager.GetModule<EventModule>();

// 监听下载进度
eventModule.Subscribe<DownloadUpdateEventArgs>(e =>
{
    var args = e as DownloadUpdateEventArgs;
    // 更新事件仅携带当前已下载字节数（CurrentLength），不含总大小；进度请由业务侧自行比对期望文件长度
    Debug.Log($"已下载: {args.CurrentLength} 字节，速度: {m_downloadModule.CurrentSpeed / 1024}KB/s");
});

// 监听下载完成
eventModule.Subscribe<DownloadSuccessEventArgs>(e =>
{
    var args = e as DownloadSuccessEventArgs;
    Debug.Log($"下载完成: {args.DownloadPath}");
});
```

### 5.4 暂停和恢复

```csharp
// 暂停任务池调度
m_downloadModule.Paused = true;

// 恢复任务池调度
m_downloadModule.Paused = false;
```

**`Paused` 的语义边界**（暂停 ≠ 停网）：

- **只暂停任务池调度**：`TaskPool.Update` 暂停后不再每帧调用 `DownloadAgent.Update`，即不再调度新任务、不再轮询下载辅助器的完成/错误、超时计时（`WaitTime`）也一并冻结。
- **不暂停引擎驱动的网络收发**：`UnityWebRequest` 底层的 `DownloadHandler.ReceiveData` 仍会被 Unity 持续调用，数据继续接收、写盘，进度事件继续广播。因此**暂停期间带宽占用与磁盘写入照常发生**，只是完成判定与超时检测被冻结。
- **真正停网需中止**：若需要彻底停止网络传输，可取消调用方令牌或移除任务（内部中止 `UnityWebRequest`）后，再依赖 HTTP Range 断点续传重新发起。注意：主动「中止但保留任务以便原地恢复」的接口当前未实现。

## 6. 目录结构

代码位于 `Assets/Scripts/Hotfix/Framework/Download/`：

```text
Download/
├── DownloadModule.cs                          # 模块核心（生命周期 / 内部实现 / 私有回调）
├── DownloadModule.Const.cs                    # 模块常量分部（下载运行时参数，单一事实源）
├── DownloadModule.API.cs                      # 模块公共 API（属性 / 添加·移除·查询接口）
├── Task/                                      # 下载任务域（顶层 internal 类）
│   ├── DownloadTask.cs                        # 下载任务（继承 TaskBase）
│   ├── DownloadTaskStatus.cs                  # 下载任务状态枚举
│   └── DownloadData.cs                        # 下载中登记数据（含异步完成信号）
├── Agent/                                     # 下载执行与统计（顶层 internal 类）
│   ├── DownloadAgent.cs                       # 下载代理（实现 ITaskAgent<DownloadTask>）
│   ├── DownloadResumeRecord.cs                # 断点版本记录的读取、保存与失效
│   ├── DownloadCounter.cs                     # 下载速度计数器
│   └── DownloadCounterNode.cs                 # 计数器链表节点
├── Helper/
│   ├── UnityWebRequestDownloadAgentHelper.cs  # UnityWebRequest 下载辅助器
│   └── DownloadHandler.cs                     # 数据流接收处理器
├── Event/
│   ├── DownloadStartEventArgs.cs              # 下载开始事件
│   ├── DownloadUpdateEventArgs.cs             # 下载进度更新事件
│   ├── DownloadSuccessEventArgs.cs            # 下载成功事件
│   ├── DownloadFailureEventArgs.cs            # 下载失败事件
│   ├── DownloadAgentHelperCompleteEventArgs.cs
│   ├── DownloadAgentHelperErrorEventArgs.cs
│   ├── DownloadAgentHelperUpdateBytesEventArgs.cs
│   └── DownloadAgentHelperUpdateLengthEventArgs.cs
└── README.md                                  # 本文档
```

## 7. 依赖

- **Hotfix.Framework.Core**：提供 ModuleBase、ModuleManager 等基础能力
- **Hotfix.Framework.Core（TaskPool）**：任务池（`Core/TaskPool/` 下的 TaskPool/TaskBase/ITaskAgent），负责 DownloadTask 调度与 DownloadAgent 管理
- **Hotfix.Framework.Event**：事件系统
- **Hotfix.Framework.Core（ReferencePool）**：引用池（与上条同程序集）
- **UnityEngine.Networking**：UnityWebRequest / DownloadHandlerScript 底层下载
- **UniTask**：异步支持

## 8. 注意事项

1. **断点续传**：服务器需支持 HTTP Range、提供已知总长和稳定的强 ETag。缺少可靠版本信息时完整下载，详见 4.2。
2. **并发控制**：通过添加的下载代理数量控制并发数
3. **超时**：固定 30 秒（`DownloadModule.TIMEOUT_SECONDS`），不可按任务调整；大文件依靠断点续传，而非延长超时
4. **线程安全**：下载操作通过 UnityWebRequest 在后台线程执行，回调在主线程
5. **资源释放**：下载完成后会自动释放 UnityWebRequest 资源
