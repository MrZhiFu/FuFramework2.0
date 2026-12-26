using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Timer.Handler;

/// <summary>
/// 计时器处理器接口
/// </summary>
public interface ITimerHandler
{
	/// <summary>
	/// 定时任务所属的组件代理类型，用于找到接收回调的 Actor 队列。
	/// </summary>
	Type AgentType { get; }

	/// <summary>
	/// 内部计时器处理器调用函数
	/// </summary>
	/// <param name="agent">组件代理对象，用于与系统其他部分交互</param>
	/// <param name="gameEventArgs">传递给处理器的参数</param>
	/// <returns>一个任务，表示异步操作的结果</returns>
	Task InnerHandleTimer(IComponentAgent agent, GameEventArgs gameEventArgs);
}
