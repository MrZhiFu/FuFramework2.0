using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Abstractions.Attribute;
using FuFramework.Core.Actors.Impl;
using FuFramework.Core.Utility;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 服务端队列与编号回归测试。不启动网络监听或连接数据库。
/// </summary>
public static class RuntimeTests
{
	/// <summary>
	/// 同时进入同一模块的分配次数，覆盖 12 位序号的进位边界。
	/// </summary>
	private const int ALLOCATIONS = 16384;

	/// <summary>
	/// 限定测试最多等待五秒，避免队列回归时卡住整个测试进程。
	/// </summary>
	private static readonly TimeSpan sr_deadline = TimeSpan.FromSeconds(5);

	/// <summary>
	/// 依次验证编号、配置输出、预取消、异常和串行超时。
	/// </summary>
	/// <returns>全部断言通过时完成。</returns>
	public static async ValueTask RunAsync()
	{
		CheckIds();
		CheckSettings();
		var actor = new WorkerActor();
		CheckCanceled(actor);
		await CheckFailuresAsync(actor);
		await CheckTimeoutAsync(actor);
	}

	/// <summary>
	/// 在服号上界和类型位宽边界检查往返，交错分配验证锁内快照。
	/// </summary>
	private static void CheckIds()
	{
		foreach (var server in new[] { 9998, 9999 })
		{
			foreach (var type in new ushort[] { 15, 16, 127, 129 })
			{
				var id = ActorIdGenerator.GetActorId(type, server);
				Check(ActorIdGenerator.GetServerId(id) == server, "服号解码错误");
				Check(ActorIdGenerator.GetActorType(id) == type, "类型解码错误");
			}
		}

		var ids = new ConcurrentDictionary<long, byte>();
		Parallel.For(0, ALLOCATIONS, _ =>
		{
			Check(ids.TryAdd(ActorIdGenerator.GetActorId(16, 9999), 0), "并发角色编号重复");
			Check(ids.TryAdd(ActorIdGenerator.GetUniqueId(EIdModule.Account), 0), "并发账号编号重复");
			Check(ids.TryAdd(ActorIdGenerator.GetUniqueIdByModule((ushort)EIdModule.Account), 0), "同模块入口编号重复");
		});
	}

	/// <summary>
	/// 验证超时时间使用完整毫秒，启停摘要不含数据库与标签原文。
	/// </summary>
	private static void CheckSettings()
	{
		foreach (var ms in new[] { 999, 2000, 60200 })
		{
			Check(new TimeOutAttribute(TimeSpan.FromMilliseconds(ms)).TimeOut == ms, "超时只取了毫秒分量");
		}
		const string MARKER = "RUNTIME_SECRET_MARKER";
		var setting = new AppSetting { DataBaseUrl = MARKER, DataBaseName = MARKER, TagName = MARKER };
		Check(!setting.ToString().Contains(MARKER) && !setting.ToFormatString().Contains(MARKER), "配置输出泄漏");
		setting.AppRunning = false;
		Check(setting.ShutdownToken.IsCancellationRequested, "停止未通知请求");
	}

	/// <summary>
	/// 预取消的八种调用都应立即完成，委托不得执行。
	/// </summary>
	/// <param name="actor">待测队列。</param>
	private static void CheckCanceled(WorkerActor actor)
	{
		using var gate = new SemaphoreSlim(0);
		var token = new CancellationToken(true);
		var chain = WorkerActor.NextChainId();
		Action action = () => throw new InvalidOperationException("已取消的工作被执行");
		Check(actor.Enqueue(action, chain, cancellationToken: token).IsCanceled, "同步入队未取消");
		Check(actor.Enqueue(() => true, chain, cancellationToken: token).IsCanceled, "同步结果入队未取消");
		Check(actor.Enqueue(gate.WaitAsync, chain, cancellationToken: token).IsCanceled, "异步入队未取消");
		Check(actor.Enqueue(() => gate.WaitAsync(0), chain, cancellationToken: token).IsCanceled, "异步结果入队未取消");
		Check(actor.SendAsync(action, cancellationToken: token).IsCanceled, "同步调用未取消");
		Check(actor.SendAsync(() => true, cancellationToken: token).IsCanceled, "同步结果调用未取消");
		Check(actor.SendAsync(gate.WaitAsync, checkLock: false, cancellationToken: token).IsCanceled, "异步调用未取消");
		Check(actor.SendAsync(() => gate.WaitAsync(0), cancellationToken: token).IsCanceled, "异步结果调用未取消");
	}

	/// <summary>
	/// 直接重入与排队执行应传回同一异常对象，失败后还能继续工作。
	/// </summary>
	/// <param name="actor">待测队列。</param>
	/// <returns>异常传递和后续工作均已核对。</returns>
	private static async ValueTask CheckFailuresAsync(WorkerActor actor)
	{
		var expected = new InvalidOperationException("测试异常");
		Action fail = () => throw expected;
		for (var i = 0; i < 2; i++)
		{
			try
			{
				if (i == 0) await actor.SendAsync(fail).WaitAsync(sr_deadline);
				else await actor.SendAsync(() => actor.SendAsync(fail), checkLock: false).WaitAsync(sr_deadline);
				throw new InvalidOperationException("队列吞掉了异常");
			}
			catch (InvalidOperationException error) when (ReferenceEquals(error, expected))
			{
				continue;
			}
		}
		Check(await actor.SendAsync(() => true).WaitAsync(sr_deadline), "异常后队列不可用");
	}

	/// <summary>
	/// 旧任务超时后仍持有队列，放行前后分别核对写入顺序和调用链。
	/// </summary>
	/// <param name="actor">待测队列。</param>
	/// <returns>第二项在第一项实际退出后完成。</returns>
	private static async ValueTask CheckTimeoutAsync(WorkerActor actor)
	{
		using var gate = new SemaphoreSlim(0);
		var state = 0;
		var firstChain = WorkerActor.NextChainId();
		var first = actor.Enqueue(async () =>
		{
			await gate.WaitAsync();
			Check(!actor.IsNeedEnqueue().needEnqueue && RuntimeContext.CurrentChainId == firstChain, "超时提前清除了调用链");
			state = 1;
		}, firstChain, timeOut: 10);
		try
		{
			await first.WaitAsync(sr_deadline);
			throw new InvalidOperationException("执行超时被视为成功");
		}
		catch (TimeoutException) when (first.IsFaulted)
		{
			var second = actor.SendAsync(() => state == 1 && !actor.IsNeedEnqueue().needEnqueue && RuntimeContext.CurrentChainId != firstChain);
			try
			{
				await second.WaitAsync(TimeSpan.FromMilliseconds(30));
				throw new InvalidOperationException("超时后下一项提前进入队列");
			}
			catch (TimeoutException) when (!second.IsCompleted)
			{
				gate.Release();
			}
			Check(await second.WaitAsync(sr_deadline), "超时任务与后续工作交叠");
		}
	}

	/// <summary>
	/// 保留失败用例的说明供测试宿主报告。
	/// </summary>
	/// <param name="condition">必须成立的条件。</param>
	/// <param name="message">条件不成立时的错误说明。</param>
	private static void Check(bool condition, string message)
	{
		if (!condition) throw new InvalidOperationException(message);
	}
}
