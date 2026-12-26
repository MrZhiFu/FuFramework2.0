using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Actors.Impl;
using FuFramework.Core.Components;
using FuFramework.Core.Hotfix;
using FuFramework.Core.Utility;
using FuFramework.Foundation.Logger;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Actors;

/// <summary>
/// Actor管理器
/// </summary>
public static class ActorManager
{
	/// <summary>
	/// 管理 Actor 创建与回收的队列数量。
	/// </summary>
	private const int WORKER_COUNT = 10;

	/// <summary>
	/// 每批等待写入完成的 Actor 数量。
	/// </summary>
	private const int ONCE_SAVE_COUNT = 1000;

	/// <summary>
	/// 无新请求超过该时间后才允许回收角色。
	/// </summary>
	private const int IDLE_MINUTES = 15;

	/// <summary>
	/// 角色与全局组件共享的编号索引。
	/// </summary>
	private static readonly ConcurrentDictionary<long, Actor> sr_actorMap = new();

	/// <summary>
	/// 按编号分组，保证同编号的创建和移除按次序执行。
	/// </summary>
	private static readonly List<WorkerActor> sr_workerActors = new();

	/// <summary>
	/// 创建管理角色生命周期的串行队列。
	/// </summary>
	static ActorManager()
	{
		for (int i = 0; i < WORKER_COUNT; i++)
		{
			sr_workerActors.Add(new WorkerActor(0L));
		}
	}

	/// <summary>
	/// 根据ActorId获取对应的IComponentAgent对象
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <param name="isNew">是否当获取为空的时候默认创建，默认值为true</param>
	/// <typeparam name="T">组件代理类型</typeparam>
	/// <returns>组件代理任务</returns>
	public static async Task<T> GetComponentAgent<T>(long actorId, bool isNew = true) where T : IComponentAgent
	{
		if (isNew)
		{
			return await (await GetOrNew(actorId)).GetComponentAgent<T>();
		}
		Actor actor = Get(actorId);
		if (actor != null)
		{
			return await actor.GetComponentAgent<T>(isNew: false);
		}
		return default;
	}

	/// <summary>
	/// 是否存在指定的Actor
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>是否存在</returns>
	public static bool HasActor(long actorId)
	{
		return sr_actorMap.ContainsKey(actorId);
	}

	/// <summary>
	/// 根据ActorId获取对应的Actor
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>Actor对象</returns>
	internal static Actor GetActor(long actorId)
	{
		sr_actorMap.TryGetValue(actorId, out var value);
		return value;
	}

	/// <summary>
	/// 根据ActorId和组件类型获取对应的IComponentAgent数据
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <param name="agentType">组件类型</param>
	/// <param name="isNew">是否当获取为空的时候默认创建，默认值为true</param>
	/// <returns>组件代理任务</returns>
	internal static async Task<IComponentAgent> GetComponentAgent(long actorId, Type agentType, bool isNew = true)
	{
		if (isNew)
		{
			return await (await GetOrNew(actorId)).GetComponentAgent(agentType);
		}
		Actor actor = Get(actorId);
		if (actor != null)
		{
			return await actor.GetComponentAgent(agentType, isNew: false);
		}
		return null;
	}

	/// <summary>
	/// 在已存在的角色队列内完成业务操作，不创建离线角色。
	/// 目标不存在时返回假，执行异常由调用方处理。
	/// </summary>
	/// <param name="actorId">玩家 Actor 唯一标识</param>
	/// <param name="work">要在玩家 Actor 队列内串行执行的工作</param>
	/// <param name="cancellationToken">取消令牌</param>
	/// <returns>true=已成功投递并等待完成；false=Actor 已不存在（在线竞态，调用方按「跳过」处理）。</returns>
	public static async Task<bool> SendAsync(long actorId, Func<Task> work, CancellationToken cancellationToken = default(CancellationToken))
	{
		var actor = Get(actorId);
		if (actor == null)
		{
			return false;
		}

		await actor.SendAsync(work, Actor.TimeOut, checkLock: false, cancellationToken);
		return true;
	}

	/// <summary>
	/// 加载尚未上线的角色并在同一队列内完成组件激活和业务操作。
	/// </summary>
	/// <typeparam name="T">业务组件代理。</typeparam>
	/// <param name="actorId">角色编号。</param>
	/// <param name="work">组件就绪后要执行的操作。</param>
	/// <param name="cancellationToken">调用方取消令牌。</param>
	/// <returns>操作结束或执行失败时完成。</returns>
	public static async ValueTask ExecuteAsync<T>(long actorId, Func<T, ValueTask> work, CancellationToken cancellationToken) where T : IComponentAgent
	{
		cancellationToken.ThrowIfCancellationRequested();
		var actor = await GetOrNew(actorId);
		await actor.SendAsync(async () =>
		{
			if (GetActor(actorId) != actor) throw new InvalidOperationException("执行前角色已回收");
			var agent = await actor.GetComponentAgent<T>();
			cancellationToken.ThrowIfCancellationRequested();
			await work(agent);
		}, Actor.TimeOut, checkLock: false, cancellationToken);
	}

	/// <summary>
	/// 根据ActorId获取对应Actor中所有激活状态的组件代理对象
	/// </summary>
	/// <param name="actorId">要查询的ActorId</param>
	/// <returns>该Actor下所有处于激活状态的组件代理对象列表,如果Actor不存在则返回空列表</returns>
	/// <remarks>
	/// 该方法会返回指定Actor中所有已经被激活的组件代理对象。
	/// 如果指定的ActorId不存在,将返回一个空列表。
	/// 组件的激活状态由Actor内部维护。
	/// </remarks>
	public static List<IComponentAgent> GetActiveComponentAgents(long actorId)
	{
		List<IComponentAgent> result = new List<IComponentAgent>();
		Actor actor = GetActor(actorId);
		if (actor.IsNull())
		{
			return result;
		}
		return actor.GetActiveComponentAgents();
	}

	/// <summary>
	/// 根据组件类型获取对应的IComponentAgent数据
	/// </summary>
	/// <typeparam name="T">组件代理类型</typeparam>
	/// <param name="isNew">是否当获取为空的时候默认创建，默认值为true</param>
	/// <returns>组件代理任务</returns>
	public static Task<T> GetComponentAgent<T>(bool isNew = true) where T : IComponentAgent
	{
		return GetComponentAgent<T>(ActorIdGenerator.GetActorId(ComponentRegister.GetActorType(HotfixManager.GetComponentType(typeof(T)))), isNew);
	}

	/// <summary>
	/// 根据actorId获取对应的actor实例，不存在则新生成一个Actor对象
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>Actor对象任务</returns>
	internal static async Task<Actor> GetOrNew(long actorId)
	{
		var actor = Get(actorId);
		if (actor != null) return actor;
		return await GetLifeActor(actorId).SendAsync(() =>
			sr_actorMap.GetOrAdd(actorId, static id => new Actor(id, ActorIdGenerator.GetActorType(id))));
	}

	/// <summary>
	/// 根据actorId获取对应的actor实例，不存在则返回空
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>Actor对象任务</returns>
	private static Actor Get(long actorId)
	{
		if (!sr_actorMap.TryGetValue(actorId, out var actor)) return null;
		Interlocked.Exchange(ref actor.m_LastActiveTicks, DateTime.UtcNow.Ticks);
		return actor;
	}

	/// <summary>
	/// 全部完成
	/// </summary>
	/// <returns>任务集合</returns>
	public static Task AllFinish()
	{
		List<Task> list = new List<Task>();
		foreach (Actor value in sr_actorMap.Values)
		{
			list.Add(value.SendAsync(() => true));
		}
		return Task.WhenAll(list);
	}

	/// <summary>
	/// 找到负责创建和回收此 Actor 的工作队列。
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>同一编号始终分配到同一个队列。</returns>
	private static WorkerActor GetLifeActor(long actorId)
	{
		return sr_workerActors[(int)(actorId % WORKER_COUNT)];
	}

	/// <summary>
	/// 检查并回收空闲的Actor
	/// </summary>
	/// <returns>任务</returns>
	public static async Task CheckIdle()
	{
		var threshold = DateTime.UtcNow.AddMinutes(-IDLE_MINUTES).Ticks;
		foreach (var actor in sr_actorMap.Values)
		{
			if (!actor.AutoRecycle || Interlocked.Read(ref actor.m_LastActiveTicks) >= threshold) continue;
			await actor.SendAsync(() => GetLifeActor(actor.Id).SendAsync(async () =>
			{
				if (!actor.AutoRecycle || !actor.ReadyToDeActive || GetActor(actor.Id) != actor) return;
				if (Interlocked.Read(ref actor.m_LastActiveTicks) >= threshold) return;
				await actor.Inactive();
				sr_actorMap.TryRemove(actor.Id, out _);
			}, checkLock: false), checkLock: false);
		}
	}

	/// <summary>
	/// 在每个 Actor 自己的队列中保存全部组件。
	/// </summary>
	/// <returns>最后一个批次完成后的结果，写入失败会向上传递。</returns>
	public static Task SaveAll() => TimerSave();

	/// <summary>
	/// 等待整批写入后复用列表，包含最后不足一批的记录。
	/// </summary>
	/// <returns>所有批次的保存结果。</returns>
	public static async Task TimerSave()
	{
		var batch = new List<Task>(ONCE_SAVE_COUNT);
		foreach (var actor in sr_actorMap.Values)
		{
			batch.Add(actor.SendAsync(actor.SaveAllState, checkLock: false));
			if (batch.Count < ONCE_SAVE_COUNT) continue;
			await Task.WhenAll(batch);
			batch.Clear();
		}
		await Task.WhenAll(batch);
	}

	/// <summary>
	/// 角色跨天
	/// </summary>
	/// <param name="openServerDay">开服天数</param>
	/// <returns>任务</returns>
	public static Task RoleCrossDay(int openServerDay)
	{
		foreach (Actor actor in sr_actorMap.Values)
		{
			if (actor.Type < 128)
			{
				actor.Tell(() => actor.CrossDay(openServerDay));
			}
		}
		return Task.CompletedTask;
	}

	/// <summary>
	/// 跨天
	/// </summary>
	/// <param name="openServerDay">开服天数</param>
	/// <param name="driverActorType">驱动Actor类型</param>
	/// <returns>任务</returns>
	public static async Task CrossDay(int openServerDay, ushort driverActorType)
	{
		var driver = sr_actorMap[ActorIdGenerator.GetActorId(driverActorType)];
		await driver.SendAsync(() => driver.CrossDay(openServerDay), checkLock: false);
		foreach (var actor in sr_actorMap.Values)
		{
			if (actor.Type <= 128 || actor == driver) continue;
			await actor.SendAsync(() => actor.CrossDay(openServerDay), checkLock: false);
		}
	}

	/// <summary>
	/// 删除所有actor
	/// </summary>
	/// <returns>任务</returns>
	public static async Task RemoveAll()
	{
		List<Task> list = new List<Task>();
		foreach (Actor value in sr_actorMap.Values)
		{
			list.Add(Remove(value.Id));
		}
		await Task.WhenAll(list);
	}

	/// <summary>
	/// 删除actor
	/// </summary>
	/// <param name="actorId">目标 Actor 的唯一编号。</param>
	/// <returns>任务</returns>
	public static Task Remove(long actorId)
	{
		var actor = GetActor(actorId);
		if (actor == null) return Task.CompletedTask;
		return actor.SendAsync(() => GetLifeActor(actorId).SendAsync(async () =>
		{
			if (GetActor(actorId) != actor) return;
			await actor.Inactive();
			sr_actorMap.TryRemove(actorId, out _);
		}, checkLock: false), checkLock: false);
	}

	/// <summary>
	/// 遍历所有actor
	/// </summary>
	/// <param name="action">遍历回调</param>
	public static void ActorForEach(Action<IActor> action)
	{
		foreach (Actor value in sr_actorMap.Values)
		{
			try
			{
				action(value);
			}
			catch (Exception exception)
			{
				LogHelper.Error(exception);
			}
		}
	}

	/// <summary>
	/// 遍历所有actor
	/// </summary>
	/// <param name="func">遍历actor回调</param>
	/// <typeparam name="T">组件代理类型</typeparam>
	public static void ActorForEach<T>(Func<T, Task> func) where T : IComponentAgent
	{
		ushort actorType = ComponentRegister.GetActorType(HotfixManager.GetComponentType(typeof(T)));
		foreach (Actor value in sr_actorMap.Values)
		{
			Actor actor = value;
			if (actor.Type == actorType)
			{
				actor.Tell((Func<Task>)Work, int.MaxValue, default(CancellationToken));
			}
			async Task Work()
			{
				T arg = await actor.GetComponentAgent<T>();
				await func(arg);
			}
		}
	}

	/// <summary>
	/// 遍历所有actor
	/// </summary>
	/// <param name="action">遍历actor回调</param>
	/// <typeparam name="T">组件代理类型</typeparam>
	public static void ActorForEach<T>(Action<T> action) where T : IComponentAgent
	{
		ushort actorType = ComponentRegister.GetActorType(HotfixManager.GetComponentType(typeof(T)));
		foreach (Actor value in sr_actorMap.Values)
		{
			Actor actor = value;
			if (actor.Type == actorType)
			{
				actor.Tell((Func<Task>)Work, int.MaxValue, default(CancellationToken));
			}
			async Task Work()
			{
				T obj = await actor.GetComponentAgent<T>();
				action(obj);
			}
		}
	}

	/// <summary>
	/// 清除所有agent
	/// </summary>
	public static void ClearAgent()
	{
		foreach (Actor value in sr_actorMap.Values)
		{
			value.Tell((Action)value.ClearAgent, int.MaxValue, default(CancellationToken));
		}
	}
}
