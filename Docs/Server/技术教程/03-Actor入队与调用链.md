# 03　Actor 入队与调用链

[服务器文档首页](../README.md) · [技术教程](../README.md#技术教程) · [上一篇 · 实体组件与状态](02-实体组件与状态.md) · [下一篇 · 事件机制](04-事件机制.md)

在 [第 02 篇](02-实体组件与状态.md)里，玩家使用物品时直接调用 `OnUseBagItem`。往上翻，你找不到 `[Service]`，方法内部也没有 `Enqueue`。**既然没有写“排队”，这个请求在哪里排的队？**

答案藏在两个不同入口里。先看玩家发来的请求，再看服务端代码调用另一个组件提供的服务。读源码时，从入口向下追，比单看方法名更有用。

## 路线一，玩家点击使用

先认三个词。**处理器**接收一种请求。**入队**就是把一项工作交给 Actor 安排执行。**代理**提供这项工作最终要调用的业务方法。

| 顺序 | 打开的文件 | 只看这件事 |
|---|---|---|
| 1 | [ReqUseItemHandler](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqUseItemHandler.cs#L13) | 它继承 `BagRequestHandler<RspUseItem>`，实际扣减在 `ActionAsync` 中调用 |
| 2 | [BagRequestHandler](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagRequestHandler.cs) → [PlayerComponentHandler.InitActor](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/PlayerComponentHandler.cs#L37) | 根据连接上已绑定的角色取 `ActorId`。没有合法角色时，准备拒绝响应 |
| 3 | [BaseComponentHandler.Init](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L48) | 找到这个角色的组件代理，保存在 `CacheComponent` |
| 4 | [BaseComponentHandler.InnerAction](../../../Server/Framework/FuFramework.Core/FuFramework.Core.BaseHandler/BaseComponentHandler.cs#L67) | 处理拒绝分支，否则把实际执行工作交给代理的 `SendAsync` |
| 5 | [BaseComponentAgent.SendAsync](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Hotfix.Agent/BaseComponentAgent.cs#L155) → [Actor.SendAsync](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors/Actor.cs#L302) | 两层都在转交，最后到达 `WorkerActor` |
| 6 | [ReqUseItemHandler.ActionAsync](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/ReqUseItemHandler.cs#L26) | 队列执行到这里，才会调用 `OnUseBagItem` |

第 4 步的关键行很短。

```csharp
return CacheComponent.SendAsync(base.InnerActionAsync, timeout, cancellationToken: cancellationToken);
```

这里的 `base.InnerActionAsync` 表示“稍后要执行的工作”。不要把 `SendAsync` 理解成发网络包。看它左边的对象就能分辨，`CacheComponent.SendAsync` 调度角色工作，`NetWorkChannel.WriteAsync` 才向连接写消息。

**结论**　沿这条请求路径，进入 `OnUseBagItem` 前就已经安排好执行顺序。单独从其他地方直接调用这个普通方法，不能凭方法名推断它也会入队。

## 路线二，直接调用一个服务方法

打开 [BagComponentAgent.UpdateChanged](../../../Server/FuFramework.Hotfix/Logic/Player/Bag/BagComponentAgent.cs#L38)，先只读声明。

```csharp
[Service]
public virtual async Task UpdateChanged(INetWorkChannel netWorkChannel, Dictionary<int, long> itemDic)
```

`[Service]` 是给代码生成器看的标记。所谓代码生成器，是编译项目时帮你写好重复代码的工具。`virtual` 表示子类可以改写方法的入口。编译时，[AgentGenerator.ShouldGenerate](../../../Server/FuFramework.CodeGenerator/Agent/AgentGenerator.cs#L197) 决定哪些方法要生成转发代码，[AgentTemplate](../../../Server/FuFramework.CodeGenerator/Agent/AgentTemplate.cs#L46) 负责产生这些代码。教程中的代码用来对照阅读，不需要把生成的方法复制进项目。

### 入队示例

下面是从本项目 Debug 构建产物 `BagComponentAgentWrapper` 中摘出的实际方法。包装类继承 `BagComponentAgent`，它在原方法前加了一次判断。

```csharp
public override async Task UpdateChanged(INetWorkChannel netWorkChannel, Dictionary<int, long> itemDic)
{
    var (needEnqueue, chainId) = base.Actor.WorkerActor.IsNeedEnqueue();
    if (!needEnqueue)
    {
        await base.UpdateChanged(netWorkChannel,itemDic);
        return;
    }
    await base.Actor.WorkerActor.Enqueue(() => base.UpdateChanged(netWorkChannel,itemDic), chainId, false, 2147483647);
}
```

把它翻译成两句话。调用 `IsNeedEnqueue()` 后，如果可以沿当前调用链继续，就直接执行原来的 `base.UpdateChanged`。否则把调用交给 `Enqueue`，等角色轮到这项工作。

这里的 `2147483647` 是 `int.MaxValue`，是这个生成方法传递的超时参数。看到它不必记数字，只要知道调用者显式传了值，就不会采用 `Enqueue` 的默认值。

**这段代码在哪里生效？** 当拿到的是框架提供的包装对象时，调用会经过重写的入口。[CheckBagAsync](../../../Server/FuFramework.Tests/DataTests.cs#L202) 为了单独测背包逻辑，直接构造了 `new BagComponentAgent()`。这个测试对象没有经过包装类。不要把这种测试构造方式搬到线上请求路径。

## 线程上下文

调用链编号是“一系列关联工作”的标识。角色 ID 回答“给谁办”，调用链编号回答“这一步是接着哪次工作做”。它也不同于第 07 篇中客户端用来配对回包的请求号。

[WorkerActor.IsNeedEnqueue](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L71) 只有几行。

```csharp
public (bool needEnqueue, long chainId) IsNeedEnqueue()
{
    var chainId = RuntimeContext.CurrentChainId;
    return chainId == 0 ? (true, NextChainId()) : (chainId != CurrentChainId, chainId);
}
```

`RuntimeContext.CurrentChainId` 从当前异步执行环境中读取编号。右边的 `CurrentChainId` 则属于**目标队列**。比较它们就能决定是否排队。

| 当前环境 | 目标队列正在执行 | 判断结果 |
|---|---|---|
| 0，外部首次进入 | 任意 | 生成新编号后排队 |
| 42 | 42 | 同一调用链，可以直接执行 |
| 42 | 73 或空闲的 0 | 带着编号 42 排队 |

编号只是演示。[RuntimeContext](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Abstractions/RuntimeContext.cs) 用 `AsyncLocal` 让这份信息跟着异步调用走。[WorkWrapper](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkWrapper.cs#L86) 在工作开始和结束时设置、清除上下文。因此，不能只看调试器里的线程号来判断是不是同一条调用链。

## 开发时怎么选

- **处理现有玩家请求**　先查外层处理器是否已把工作送到正确角色，再在角色内部调用业务方法。
- **需要跨角色等结果**　检查目标代理、`[Service]` 和生成器的规则，确认谁会等谁。[生成条件](../../../Server/FuFramework.CodeGenerator/Agent/AgentGenerator.cs#L208) 会检查 `virtual` 和异步返回类型，带 `[ThreadSafe]` 或 `[Discard]` 的方法另有处理。
- **只需要投递通知**　[Tell](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/WorkerActor.cs#L262) 用新调用链投递，调用方不会拿到业务完成结果。发奖、扣费这类需要确认结果的操作，不能把“已经投递”当作“保存成功”。

## 练习，排队时玩家断了线

打开 [CheckQueuedDisconnectAsync](../../../Server/FuFramework.Tests/DataTests.QueuedDisconnect.cs#L24)。测试故意让角色先做一件需要等待的工作，然后让旧连接提交一次扣减。

1. 搜 `blocker`。第一项占住队列，扣减 `pending` 只能等待。
2. 搜 `KickOffLineByUserIdAsync`。角色被踢下线，旧连接的 `ClosedToken` 被取消。这个标记用来告诉尚未开始的工作，原连接已失效。
3. 搜 `release.Release()`。放行第一项后，排到扣减。[执行前的取消检查](../../../Server/Framework/FuFramework.Core/FuFramework.Core.Actors.Impl/ActionAsyncWrapper.cs#L41) 在调用业务逻辑之前先检查令牌。

**应该发生什么？** [最后的断言](../../../Server/FuFramework.Tests/DataTests.QueuedDisconnect.cs#L63) 要求库存不变、写入次数不变、扣减任务为取消状态。若扣减已经进入业务逻辑，断开连接本身不能撤销已经做出的变更。这个区别也解释了为什么重连后要重新查询数据。

---

[服务器文档首页](../README.md) · [技术教程](../README.md#技术教程) · [上一篇 · 实体组件与状态](02-实体组件与状态.md) · [下一篇 · 事件机制](04-事件机制.md)
