using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Timer.Handler;

/// <summary>
/// 热更新程序集的计时器处理器
/// </summary>
/// <typeparam name="TAgent">组件类型，必须实现 <see cref="T:FuFramework.Core.Abstractions.Agent.IComponentAgent" /> 接口</typeparam>
public abstract class TimerHandler<TAgent> : ITimerHandler where TAgent : IComponentAgent
{
	/// <summary>
	/// 定时任务所属的组件代理类型，用于找到接收回调的 Actor 队列。
	/// </summary>
	public Type AgentType => typeof(TAgent);

	/// <summary>
	/// 内部计时器处理器调用。由 Quartz 调用
	/// </summary>
	/// <param name="agent">组件代理对象，用于与系统其他部分交互</param>
	/// <param name="gameEventArgs">传递给处理器的参数</param>
	/// <returns>一个任务，表示异步操作的结果</returns>
	public Task InnerHandleTimer(IComponentAgent agent, GameEventArgs gameEventArgs)
	{
		return HandleTimer((TAgent)agent, gameEventArgs);
	}

	/// <summary>
	/// 计时器调用
	/// </summary>
	/// <param name="agent">调用对象，具体类型的组件代理对象</param>
	/// <param name="gameEventArgs">参数对象，传递给处理器的参数</param>
	/// <returns>一个任务，表示异步操作的结果</returns>
	protected abstract Task HandleTimer(TAgent agent, GameEventArgs gameEventArgs);
}
