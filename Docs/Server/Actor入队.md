## Actor入队透明 ##
本服务器编译期间由 Roslyn 源生成器 `AgentGenerator`（`ISourceGenerator`）自动注入入队代码, 生成 `{Super}Wrapper` 分部类, 开发人员无需入队逻辑, 只需要像调用普通函数一样书写逻辑。  
```c#
//编译期间会生成一个继承自xxxComponentAgent的Wrapper分部类,来实现自动入队
//同时入队逻辑内部自动处理了线程上下文,开发者只需要像调用普通函数一样书写逻辑
public partial class ServerComponentAgentWrapper : ServerComponentAgent
{
	public override Task CheckCrossDay()
	{
		(bool needEnqueue, long chainId) = base.Actor.WorkerActor.IsNeedEnqueue();
		if (!needEnqueue)
		{
			return base.CheckCrossDay();
		}
		return base.Actor.WorkerActor.Enqueue(() => base.CheckCrossDay(), chainId, false, int.MaxValue);
	}

	public override Task<int> GetDaysFromOpenServer()
	{
		(bool needEnqueue, long chainId) = base.Actor.WorkerActor.IsNeedEnqueue();
		if (!needEnqueue)
		{
			return base.GetDaysFromOpenServer();
		}
		return base.Actor.WorkerActor.Enqueue(() => base.GetDaysFromOpenServer(), chainId, false, int.MaxValue);
	}
}

//服务器类型常量为 GlobalConst.ActorTypeServer (129), 代理所属 Actor 类型由组件注册信息自动推断
var serverComp = await ActorManager.GetComponentAgent<ServerComponentAgent>();
//使用方式(就像调用普通函数一样,无需关心多线程或入队)
_ = serverComp.CheckCrossDay();

```
## 线程上下文 ##
本服务器内部会自动处理线程上下文，由 `FuFramework.Core.Abstractions.RuntimeContext` 实现，主要用于环路调用检测，以及判断是否需要入队，其内部使用 **AsyncLocal** 实现
```c#
namespace FuFramework.Core.Abstractions;

public static class RuntimeContext
{
    private static readonly AsyncLocal<long> ChainContext = new AsyncLocal<long>();
    private static readonly AsyncLocal<long> ActorContext = new AsyncLocal<long>();

    public static long CurrentChainId => ChainContext.Value;
    public static long CurrentActor => ActorContext.Value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void SetContext(long callChainId, long actorId)
    {
        ChainContext.Value = callChainId;
        ActorContext.Value = actorId;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ResetContext()
    {
        ChainContext.Value = 0L;
        ActorContext.Value = 0L;
    }
}
```