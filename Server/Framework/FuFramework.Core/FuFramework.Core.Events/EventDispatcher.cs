using System;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Core.Actors;
using FuFramework.Core.Hotfix;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Events;

/// <summary>
/// 事件分发类 - 负责处理游戏中所有事件的分发和处理
/// </summary>
public static class EventDispatcher
{
	/// <summary>
	/// 将事件交给角色队列处理，角色已回收时丢弃该角色的迟到事件。
	/// </summary>
	/// <param name="actorId">事件所属角色的唯一编号。</param>
	/// <param name="eventId">要分发的事件ID</param>
	/// <param name="eventArgs">事件携带的参数数据，可以为null</param>
	public static void Dispatch(long actorId, int eventId, GameEventArgs eventArgs = null)
	{
		var actor = ActorManager.GetActor(actorId);
		if (actor == null) return;
		actor.Tell(() => DispatchAsync(actor, eventId, eventArgs));
	}

	/// <summary>
	/// 按注册顺序处理事件，单个监听器失败时记录异常并继续分发。
	/// </summary>
	/// <param name="actor">负责按序处理事件的角色。</param>
	/// <param name="eventId">筛选监听器的事件编号。</param>
	/// <param name="eventArgs">发起方附带的事件参数。</param>
	/// <returns>所有匹配的监听器处理完成后结束。</returns>
	private static async Task DispatchAsync(Actor actor, int eventId, GameEventArgs eventArgs)
	{
		var listeners = HotfixManager.FindListeners(actor.Type, eventId);
		if (listeners.Count == 0)
		{
			LogHelper.Warn($"事件：{eventId} 没有找到任何监听者");
			return;
		}

		foreach (var listener in listeners)
		{
			try
			{
				var agent = await actor.GetComponentAgent(listener.AgentType);
				await listener.HandleEvent(agent, eventArgs);
			}
			catch (Exception exception)
			{
				LogHelper.Error(exception);
			}
		}
	}
}
