using FuFramework.Apps.Server.Component;
using FuFramework.Apps.Server.Entity;
using FuFramework.Core.Abstractions.Attribute;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Core.Timer.Handler;
using FuFramework.Hotfix.Logic.Player.Login;
using FuFramework.Hotfix.Logic.Role.Login;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Server;

/// <summary>
/// 维护全服在线角色和每日跨天调度。
/// </summary>
public class ServerComponentAgent : StateComponentAgent<ServerComponent, ServerState>
{
	/// <summary>
	/// 首次启动时先写入开服时间，再登记午夜跨天任务。
	/// </summary>
	/// <returns>组件激活完成后结束，失败时传递异常。</returns>
	public override async Task Active()
	{
		if (State.FirstStartTime == default)
		{
			State.FirstStartTime = TimeHelper.UnixTimeSeconds();
			await OwnerComponent.WriteStateAsync();
		}
		WithCronExpression<CrossDayTimeHandler>("0 0 0 * * ? *");
	}

	/// <summary>
	/// 将登录角色加入在线集合。
	/// </summary>
	/// <param name="roleId">角色编号。</param>
	/// <returns>在线集合更新后完成。</returns>
	[Service]
	public virtual ValueTask AddOnlineRole(long roleId)
	{
		OwnerComponent.OnlineSet.Add(roleId);
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 从在线集合中移除离线角色。
	/// </summary>
	/// <param name="roleId">角色编号。</param>
	/// <returns>离线角色移除后完成。</returns>
	[Service]
	public virtual ValueTask RemoveOnlineRole(long roleId)
	{
		OwnerComponent.OnlineSet.Remove(roleId);
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 向每个在线角色的队列投递处理函数。
	/// </summary>
	/// <param name="func">交给各角色执行的操作。</param>
	/// <returns>遍历操作投递给服务器组件后完成。</returns>
	public static async Task OnlineRoleForeach(Action<PlayerComponentAgent> func)
	{
		var serverComp = await ActorManager.GetComponentAgent<ServerComponentAgent>();
		serverComp.Tell(async () =>
		{
			var online = serverComp.OwnerComponent.OnlineSet;
			var count = online.Count;
			if (count == 0) return;

			// 获取角色组件时队列可能重入，按广播开始时的在线名单投递。
			var roleIds = System.Buffers.ArrayPool<long>.Shared.Rent(count);
			try
			{
				online.CopyTo(roleIds);
				for (var i = 0; i < count; i++)
				{
					var roleComp = await ActorManager.GetComponentAgent<PlayerComponentAgent>(roleIds[i]);
					roleComp.Tell(() => func(roleComp));
				}
			}
			finally
			{
				System.Buffers.ArrayPool<long>.Shared.Return(roleIds);
			}
		});
	}

	/// <summary>
	/// 记录一次性定时器回调，用于演示延时调用。
	/// </summary>
	/// <returns>单次回调执行完成。</returns>
	private Task TestDelayTimer()
	{
		LogHelper.Debug("ServerCompAgent.TestDelayTimer.延时3秒执行.执行一次");
		return Task.CompletedTask;
	}

	/// <summary>
	/// 记录周期定时器回调，用于演示重复调用。
	/// </summary>
	/// <returns>本次周期回调执行完成。</returns>
	private Task TestScheduleTimer()
	{
		LogHelper.Debug("ServerCompAgent.TestSchedueTimer.延时1秒执行.每隔10秒执行");
		return Task.CompletedTask;
	}

	/// <summary>
	/// 获取服务器开服启动时间
	/// </summary>
	/// <returns>首次开服的 Unix 秒数。</returns>
	[Service]
	[ThreadSafe]
	public virtual long FirstStartTime()
	{
		return State.FirstStartTime;
	}

	/// <summary>
	/// 读取服务器当前世界等级。
	/// </summary>
	/// <returns>当前世界等级。</returns>
	[Service]
	[ThreadSafe]
	public virtual Task<int> GetWorldLevel()
	{
		return Task.FromResult(State.WorldLevel);
	}

	/// <summary>
	/// 检查指定角色是否仍在在线集合中。
	/// </summary>
	/// <param name="roleId">角色编号。</param>
	/// <returns>角色当前是否在线。</returns>
	[Service]
	public virtual Task<bool> IsOnline(long roleId)
	{
		return Task.FromResult(OwnerComponent.OnlineSet.Contains(roleId));
	}

	/*******************演示代码**************************/

	/// <summary>
	/// 演示线程安全的同步只读服务。
	/// </summary>
	/// <returns>服务器世界等级。</returns>
	[Service]
	[ThreadSafe]
	public virtual int DoSomething0()
	{
		return State.WorldLevel;
	}

	/// <summary>
	/// 演示不等待执行结果的服务声明。
	/// </summary>
	/// <returns>示例操作执行完毕。</returns>
	[Discard]
	[ThreadSafe]
	protected virtual Task DoSomething1()
	{
		return Task.CompletedTask;
	}

	/// <summary>
	/// 演示不需要代理转发的线程安全方法。
	/// </summary>
	[ThreadSafe]
	protected void DoSomething2() { }

	/// <summary>
	/// 演示如何为单向投递指定执行时限。
	/// </summary>
	/// <returns>示例投递执行完毕。</returns>
	[Discard]
	[TimeOut(12000)]
	protected virtual Task DoSomething3()
	{
		return Task.CompletedTask;
	}

	/// <summary>
	/// 将延时任务转交给服务器组件。
	/// </summary>
	private class DelayTimer : TimerHandler<ServerComponentAgent>
	{
		/// <summary>
		/// 触发服务器组件的定时回调。
		/// </summary>
		/// <param name="agent">收到回调的服务器组件。</param>
		/// <param name="gameEventArgs">调度时附带的参数，此回调不使用。</param>
		/// <returns>本次定时回调执行完毕。</returns>
		protected override Task HandleTimer(ServerComponentAgent agent, GameEventArgs gameEventArgs)
		{
			return agent.TestDelayTimer();
		}
	}

	/// <summary>
	/// 将重复任务转交给服务器组件。
	/// </summary>
	private class ScheduleTimer : TimerHandler<ServerComponentAgent>
	{
		/// <summary>
		/// 触发服务器组件的定时回调。
		/// </summary>
		/// <param name="agent">收到回调的服务器组件。</param>
		/// <param name="gameEventArgs">调度时附带的参数，此回调不使用。</param>
		/// <returns>本次定时回调执行完毕。</returns>
		protected override Task HandleTimer(ServerComponentAgent agent, GameEventArgs gameEventArgs)
		{
			return agent.TestScheduleTimer();
		}
	}

	/// <summary>
	/// 跨天定时器调用
	/// </summary>
	private class CrossDayTimeHandler : TimerHandler<ServerComponentAgent>
	{
		/// <summary>
		/// 依次通知玩家和全局组件处理跨天。
		/// </summary>
		/// <param name="agent">收到回调的服务器组件。</param>
		/// <param name="gameEventArgs">调度时附带的参数，此回调不使用。</param>
		/// <returns>本次定时回调执行完毕。</returns>
		protected override async Task HandleTimer(ServerComponentAgent agent, GameEventArgs gameEventArgs)
		{
			LogHelper.Debug($"ServerCompAgent.CrossDayTimeHandler.跨天定时器执行{TimeHelper.CurrentDateTimeWithUtcFullString()}");
			await ActorManager.RoleCrossDay(1);
			await ActorManager.CrossDay(1, GlobalConst.ActorTypeServer);
		}
	}
	/*******************演示代码**************************/
}
