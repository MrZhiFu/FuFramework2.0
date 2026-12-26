using FuFramework.Apps.Common.Event;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Hotfix.Logic.Server;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Common.Events;

/// <summary>
/// 将组件事件交给所属 Actor，符合广播条件时转交所有在线角色。
/// </summary>
public static class EventDispatcherExtensions
{
	/// <summary>
	/// 分发事件
	/// </summary>
	/// <param name="agent">代理对象</param>
	/// <param name="eventId">事件ID</param>
	/// <param name="gameEventArgs">事件参数,可以为null</param>
	public static void Dispatch(this IComponentAgent agent, int eventId, GameEventArgs gameEventArgs = null)
	{
		SelfHandle(agent, eventId, gameEventArgs);

		if ((EventId)eventId > EventId.RoleSeparator && agent.OwnerType > GlobalConst.ActorTypeSeparator)
		{
			agent.Tell(() => ServerComponentAgent.OnlineRoleForeach(role => role.Dispatch(eventId, gameEventArgs)));
		}
	}

	/// <summary>
	/// 在当前 Actor 队列中按顺序执行事件监听器。
	/// </summary>
	/// <param name="agent">发起事件的组件代理。</param>
	/// <param name="evtId">用于查找监听器的事件编号。</param>
	/// <param name="evt">由各监听器依次读取的事件参数。</param>
	private static void SelfHandle(IComponentAgent agent, int evtId, GameEventArgs evt)
	{
		agent.Tell(async () =>
		{
			var listeners = HotfixManager.FindListeners(agent.OwnerType, evtId);
			foreach (var listener in listeners)
			{
				var comp = await agent.GetComponentAgent(listener.AgentType);
				try
				{
					await listener.HandleEvent(comp, evt);
				}
				catch (Exception exception)
				{
					LogHelper.Error(exception);
				}
			}
		});
	}

	/// <summary>
	/// 分发事件
	/// </summary>
	/// <param name="agent">代理对象</param>
	/// <param name="eventId">事件ID</param>
	/// <param name="args">事件参数</param>
	public static void Dispatch(this IComponentAgent agent, EventId eventId, GameEventArgs args = null)
	{
		Dispatch(agent, (int)eventId, args);
	}
}
