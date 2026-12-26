using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Utility;

/// <summary>
/// 代理调用回调
/// </summary>
public interface IAgentCallback
{
	/// <summary>
	/// 执行
	/// </summary>
	/// <param name="agent">组件代理</param>
	/// <param name="gameEventArgs">参数</param>
	/// <returns>代理处理本次事件后给出的布尔结果。</returns>
	Task<bool> Invoke(IComponentAgent agent, GameEventArgs gameEventArgs = null);

	/// <summary>
	/// 组件代理类型
	/// </summary>
	/// <returns>执行回调需要的组件代理类型。</returns>
	Type CompAgentType();
}
