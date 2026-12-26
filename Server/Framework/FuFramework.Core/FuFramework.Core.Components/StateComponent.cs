using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using FuFramework.Core.Timer;
using FuFramework.Core.Utility;
using FuFramework.DataBase;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Components;

/// <summary>
/// 调度各类组件的定时保存和关服保存。
/// </summary>
public sealed class StateComponent
{
	/// <summary>
	/// 每种状态首次使用时注册一次保存入口。
	/// </summary>
	private static readonly ConcurrentBag<Func<bool, bool, Task>> sr_saveFunctions = new();

	/// <summary>
	/// 统计各类状态已成功保存的数量。
	/// </summary>
	public static readonly StatisticsTool StatisticsTool = new();

	/// <summary>
	/// 注册一类状态的保存入口。
	/// </summary>
	/// <param name="shutdown">依次接收是否关服、是否强制写入两个参数。</param>
	public static void AddShutdownSaveFunc(Func<bool, bool, Task> shutdown)
	{
		sr_saveFunctions.Add(shutdown);
	}

	/// <summary>
	/// 等待所有类型写入结束，任一类型失败时交给关服流程处理。
	/// </summary>
	/// <param name="force">是否连未修改的状态一起写入。</param>
	/// <returns>所有类型的写入确认任务。</returns>
	public static async Task SaveAll(bool force = false)
	{
		var begin = DateTime.UtcNow;
		var jobs = new List<Task>();
		foreach (var save in sr_saveFunctions) jobs.Add(save(true, force));

		await Task.WhenAll(jobs);
		LogHelper.Info($"全部状态保存完成，耗时 {(DateTime.UtcNow - begin).TotalMilliseconds} 毫秒");
	}

	/// <summary>
	/// 按类型保存有修改的状态，失败交给定时器报告并安排重试。
	/// </summary>
	/// <returns>本轮写入确认任务。</returns>
	public static async Task TimerSave()
	{
		List<Exception> errors = null;
		foreach (var save in sr_saveFunctions)
		{
			try
			{
				await save(false, false);
			}
			catch (Exception exception)
			{
				(errors ??= new()).Add(exception);
			}
			if (!GlobalTimer.IsWorking) break;
		}
		if (errors != null) throw new AggregateException(errors);
	}
}

/// <summary>
/// 在所属角色队列内读写同一份状态，禁止队列外回写旧快照。
/// </summary>
/// <typeparam name="TState">当前组件的状态类型。</typeparam>
public abstract class StateComponent<TState> : BaseComponent where TState : BaseCacheState, new()
{
	/// <summary>
	/// 同一编号重新激活后，旧组件不能再清除或保存新组件的状态。
	/// </summary>
	private static readonly ConcurrentDictionary<long, StateComponent<TState>> sr_components = new();

	/// <summary>
	/// 一批最多同时等待的角色数。
	/// </summary>
	private const int ONCE_SAVE_COUNT = 500;

	/// <summary>
	/// 已读取成功的状态。只读查询未命中时为空。
	/// </summary>
	public TState State { get; private set; }

	/// <summary>
	/// 待保存的数据不能随组件一起回收。
	/// </summary>
	internal override bool ReadyToInactive => State == null || !State.IsModify();

	/// <summary>
	/// 查询不到记录时是否允许创建空状态。
	/// </summary>
	protected virtual bool IsCreateDefaultState { get; set; } = true;

	/// <summary>
	/// 同一类型只注册一次保存入口。
	/// </summary>
	static StateComponent()
	{
		StateComponent.AddShutdownSaveFunc(SaveAll);
	}

	/// <summary>
	/// 子类可提供自定义读取方式，读取异常会中止激活。
	/// </summary>
	/// <returns>自定义状态，空值表示继续按角色编号查询。</returns>
	protected virtual Task<TState> ActiveReadStateAsync()
	{
		return Task.FromResult<TState>(null);
	}

	/// <summary>
	/// 读到完整状态后才替换已登记的数据，失败时保留原记录。
	/// </summary>
	/// <returns>读取及登记状态的任务。</returns>
	public override async Task ReadStateAsync()
	{
		var loaded = await ActiveReadStateAsync() ?? await GameDb.FindAsync<TState>(ActorId, null, IsCreateDefaultState);
		if (loaded == null && IsCreateDefaultState)
			throw new InvalidOperationException($"[StateComponent] 无法读取状态，编号 {ActorId}");

		State = loaded;
		if (loaded != null) sr_components[ActorId] = this;
		else Unregister();
	}

	/// <summary>
	/// 读取失败时保持未激活，允许下一次获取重试。
	/// </summary>
	/// <returns>成功读取后的激活任务。</returns>
	public override async Task Active()
	{
		if (State == null) await ReadStateAsync();
		await base.Active();
	}

	/// <summary>
	/// 仅撤销当前实例的登记。
	/// </summary>
	private void Unregister()
	{
		sr_components.TryRemove(new KeyValuePair<long, StateComponent<TState>>(ActorId, this));
	}

	/// <summary>
	/// 退出角色队列时取消后续保存。
	/// </summary>
	/// <returns>组件的停用任务。</returns>
	public override async Task Inactive()
	{
		await base.Inactive();
		Unregister();
		State = null;
	}

	/// <summary>
	/// 保存当前状态，失败时保留待写标记并将失败传给调用方。
	/// </summary>
	/// <returns>写入确认任务。</returns>
	protected async Task SaveState()
	{
		if (State != null) await GameDb.UpdateAsync(State);
	}

	/// <summary>
	/// 等待本次修改写入数据库。
	/// </summary>
	/// <returns>写入确认任务。</returns>
	public override Task WriteStateAsync() => SaveState();

	/// <summary>
	/// 在角色队列内完成检查、写入和确认，避免离队快照覆盖后来的单笔保存。
	/// </summary>
	/// <param name="shutdown">关服时即使定时器停止也要处理剩余批次。</param>
	/// <param name="force">是否也写入尚未修改的状态。</param>
	/// <returns>所有批次的写入确认任务，任何写入失败都会抛出异常。</returns>
	public static async Task SaveAll(bool shutdown, bool force = false)
	{
		var jobs = new List<Task>(ONCE_SAVE_COUNT);
		List<Exception> errors = null;
		var components = sr_components.Values;
		var remaining = components.Count;
		foreach (var component in components)
		{
			jobs.Add(component.Actor.SendAsync(async () =>
			{
				if (!sr_components.TryGetValue(component.ActorId, out var current) || current != component) return;
				if (force) component.State.MarkDirty();
				else if (!component.State.IsModify()) return;

				await component.WriteStateAsync();
				StateComponent.StatisticsTool.Count(typeof(TState).Name);
			}, checkLock: true));

			remaining--;
			if (jobs.Count < ONCE_SAVE_COUNT && remaining > 0) continue;
			try
			{
				await Task.WhenAll(jobs);
			}
			catch (Exception exception)
			{
				(errors ??= new()).Add(exception);
			}
			jobs.Clear();
			if (!shutdown && !GlobalTimer.IsWorking) break;
		}

		if (errors != null) throw new AggregateException(errors);
	}
}
