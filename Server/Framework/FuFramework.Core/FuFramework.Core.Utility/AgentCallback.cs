using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Utility;

/// <summary>
/// 代理调用回调
/// </summary>
/// <typeparam name="TAgent">当前回调需要的组件代理类型。</typeparam>
public abstract class AgentCallback<TAgent> : IAgentCallback where TAgent : IComponentAgent
{
	/// <summary>
	/// 获取调度回调时应当传入的组件代理类型。
	/// </summary>
	/// <returns>回调声明的组件代理类型。</returns>
	public Type CompAgentType()
	{
		return typeof(TAgent);
	}

	/// <summary>
	/// 执行
	/// </summary>
	/// <param name="agent">执行回调的代理，必须与声明类型匹配。</param>
	/// <param name="gameEventArgs">转交给回调的事件参数，可为空。</param>
	/// <returns>具体代理处理事件后给出的布尔结果。</returns>
	public Task<bool> Invoke(IComponentAgent agent, GameEventArgs gameEventArgs = null)
	{
		return OnCall((TAgent)agent, gameEventArgs);
	}

	/// <summary>
	/// 回调
	/// </summary>
	/// <param name="comp">已转换为声明类型的组件代理。</param>
	/// <param name="gameEventArgs">转交给回调的事件参数，可为空。</param>
	/// <returns>由子类判定本次处理是否成功。</returns>
	protected abstract Task<bool> OnCall(TAgent comp, GameEventArgs gameEventArgs);
}
