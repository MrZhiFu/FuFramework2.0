using System;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using FuFramework.Core.Abstractions;
using FuFramework.Core.Utility;
using FuFramework.Utility.Setting;
using Serilog;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Actors.Impl;

/// <summary>
/// 工作Actor类,用于处理异步任务队列
/// </summary>
public class WorkerActor : IWorkerActor, IWorker
{
	/// <summary>
	/// 默认超时时间,单位毫秒
	/// </summary>
	private const int DEFAULT_TIMEOUT_MS = 13000;

	/// <summary>
	/// 日志记录器实例
	/// </summary>
	private static readonly ILogger sr_log = Serilog.Log.ForContext<WorkWrapper>();

	/// <summary>
	/// 调用链ID,初始值为当前时间刻度
	/// </summary>
	private static long s_chainId = DateTime.Now.Ticks;

	/// <summary>
	/// 当前调用链ID
	/// </summary>
	internal long CurrentChainId { get; set; }

	/// <summary>
	/// Actor的唯一标识
	/// </summary>
	internal long Id { get; init; }

	/// <summary>
	/// 任务执行块,用于串行处理异步任务
	/// </summary>
	private ActionBlock<WorkWrapper> ActionBlock { get; }

	/// <summary>
	/// 构造函数
	/// </summary>
	/// <param name="id">Actor的唯一标识,如果为0则自动生成</param>
	public WorkerActor(long id = 0L)
	{
		if (id == 0L)
		{
			id = ActorIdGenerator.GetUniqueId(EIdModule.WorkerActor);
		}
		Id = id;
		ActionBlock = new ActionBlock<WorkWrapper>((Func<WorkWrapper, Task>)InnerRun, new ExecutionDataflowBlockOptions
		{
			MaxDegreeOfParallelism = 1
		});
	}

	/// <summary>
	/// 判断是否需要将任务加入队列
	/// chainId == 0说明是新的异步环境
	/// chainId相等说明是一直await下去的（一种特殊情况是自己入自己的队）
	/// </summary>
	/// <returns>返回一个元组(是否需要入队,调用链ID)</returns>
	public (bool needEnqueue, long chainId) IsNeedEnqueue()
	{
		var chainId = RuntimeContext.CurrentChainId;
		return chainId == 0 ? (true, NextChainId()) : (chainId != CurrentChainId, chainId);
	}

	/// <summary>
	/// 内部执行方法,处理工作包装器
	/// </summary>
	/// <param name="wrapper">工作包装器</param>
	/// <returns>委托退出并释放调用链后完成。</returns>
	private static async Task InnerRun(WorkWrapper wrapper)
	{
		try
		{
			var task = wrapper.DoTask();
			try
			{
				await task.WaitAsync(TimeSpan.FromMilliseconds(wrapper.TimeOut));
			}
			catch (TimeoutException)
			{
				// 没有取消参数的旧委托仍可能修改 Actor，只有它退出后才能执行下一项。
				try
				{
					wrapper.ForceSetResult();
				}
				finally
				{
					await task;
				}
			}
		}
		catch (Exception error)
		{
			sr_log.Error(error, "Actor 队列处理失败，调用链 {ChainId}", wrapper.CallChainId);
		}
	}

	/// <summary>
	/// 无界串行队列会立即接收或拒收，取消及拒收都必须结算调用方的完成源。
	/// </summary>
	/// <param name="item">待执行工作。</param>
	/// <param name="token">调用方令牌。</param>
	/// <param name="checkLock">是否检查跨队列循环调用。</param>
	/// <param name="source">调用方等待的完成源。</param>
	private void Post<T>(WorkWrapper item, CancellationToken token, bool checkLock, TaskCompletionSource<T> source)
	{
		item.Token = token;
		if (token.IsCancellationRequested)
		{
			source.TrySetCanceled(token);
		}
		else if (item.TimeOut < Timeout.Infinite)
		{
			var error = new ArgumentOutOfRangeException(nameof(item.TimeOut));
			if (item.IsTell) throw error;
			source.TrySetException(error);
		}
		else if ((checkLock && GlobalSettings.CurrentSetting?.IsDebug == true && !ActorLimit.AllowCall(Id)) || !ActionBlock.Post(item))
		{
			var error = new InvalidOperationException($"Actor {Id} 拒绝接收工作");
			if (item.IsTell) throw error;
			source.TrySetException(error);
		}
	}

	/// <summary>
	/// 生成新的调用链ID
	/// </summary>
	/// <returns>返回新生成的调用链ID</returns>
	public static long NextChainId()
	{
		long num = Interlocked.Increment(ref s_chainId);
		if (num == 0L)
		{
			num = Interlocked.Increment(ref s_chainId);
		}
		return num;
	}

	/// <summary>
	/// 将一个同步Action任务压入Actor的任务队列中执行
	/// </summary>
	/// <param name="work">要执行的同步Action工作单元</param>
	/// <param name="callChainId">用于追踪任务调用链的唯一标识符</param>
	/// <param name="discard">是否忽略调试模式下的调用限制检查，true表示强制执行</param>
	/// <param name="timeOut">任务执行的超时时间(毫秒)，默认使用 DEFAULT_TIMEOUT_MS</param>
	/// <param name="cancellationToken">用于取消任务的令牌</param>
	/// <returns>返回一个Task对象，表示异步操作的完成状态</returns>
	public Task Enqueue(Action work, long callChainId, bool discard = false, int timeOut = DEFAULT_TIMEOUT_MS, CancellationToken cancellationToken = default(CancellationToken))
	{
		ActionWrapper actionWrapper = new ActionWrapper(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = callChainId
		};
		Post(actionWrapper, cancellationToken, !discard, actionWrapper.Tcs);
		return actionWrapper.Tcs.Task;
	}

	/// <summary>
	/// 将一个有返回值的同步Func任务压入Actor的任务队列中执行
	/// </summary>
	/// <typeparam name="T">函数返回值的类型</typeparam>
	/// <param name="work">要执行的同步Func工作单元</param>
	/// <param name="callChainId">用于追踪任务调用链的唯一标识符</param>
	/// <param name="discard">是否忽略调试模式下的调用限制检查，true表示强制执行</param>
	/// <param name="timeOut">任务执行的超时时间(毫秒)，默认使用 DEFAULT_TIMEOUT_MS</param>
	/// <param name="cancellationToken">用于取消任务的令牌</param>
	/// <returns>返回一个Task<T />对象，表示异步操作的完成状态和结果</returns>
	public Task<T> Enqueue<T>(Func<T> work, long callChainId, bool discard = false, int timeOut = DEFAULT_TIMEOUT_MS, CancellationToken cancellationToken = default(CancellationToken))
	{
		FuncWrapper<T> funcWrapper = new FuncWrapper<T>(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = callChainId
		};
		Post(funcWrapper, cancellationToken, !discard, funcWrapper.Tcs);
		return funcWrapper.Tcs.Task;
	}

	/// <summary>
	/// 将一个异步Task任务压入Actor的任务队列中执行
	/// </summary>
	/// <param name="work">要执行的异步Task工作单元</param>
	/// <param name="callChainId">用于追踪任务调用链的唯一标识符</param>
	/// <param name="discard">是否忽略调试模式下的调用限制检查，true表示强制执行</param>
	/// <param name="timeOut">任务执行的超时时间(毫秒)，默认使用 DEFAULT_TIMEOUT_MS</param>
	/// <param name="cancellationToken">用于取消任务的令牌</param>
	/// <returns>返回一个Task对象，表示异步操作的完成状态</returns>
	public Task Enqueue(Func<Task> work, long callChainId, bool discard = false, int timeOut = DEFAULT_TIMEOUT_MS, CancellationToken cancellationToken = default(CancellationToken))
	{
		ActionAsyncWrapper actionAsyncWrapper = new ActionAsyncWrapper(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = callChainId
		};
		Post(actionAsyncWrapper, cancellationToken, !discard, actionAsyncWrapper.Tcs);
		return actionAsyncWrapper.Tcs.Task;
	}

	/// <summary>
	/// 将一个有返回值的异步Task任务压入Actor的任务队列中执行
	/// </summary>
	/// <typeparam name="T">异步任务返回值的类型</typeparam>
	/// <param name="work">要执行的异步Task工作单元</param>
	/// <param name="callChainId">用于追踪任务调用链的唯一标识符</param>
	/// <param name="discard">是否忽略调试模式下的调用限制检查，true表示强制执行</param>
	/// <param name="timeOut">任务执行的超时时间(毫秒)，默认使用 DEFAULT_TIMEOUT_MS</param>
	/// <param name="cancellationToken">用于取消任务的令牌</param>
	/// <returns>返回一个Task<T />对象，表示异步操作的完成状态和结果</returns>
	public Task<T> Enqueue<T>(Func<Task<T>> work, long callChainId, bool discard = false, int timeOut = DEFAULT_TIMEOUT_MS, CancellationToken cancellationToken = default(CancellationToken))
	{
		FuncAsyncWrapper<T> funcAsyncWrapper = new FuncAsyncWrapper<T>(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = callChainId
		};
		Post(funcAsyncWrapper, cancellationToken, !discard, funcAsyncWrapper.Tcs);
		return funcAsyncWrapper.Tcs.Task;
	}

	/// <summary>
	/// 发送无返回值的工作指令到Actor的任务队列中
	/// </summary>
	/// <param name="work">要执行的工作内容，以Action委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认使用Actor.TimeOut的值</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	public void Tell(Action work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		ActionWrapper item = new ActionWrapper(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = NextChainId()
		};
		item.IsTell = true;
		Post(item, cancellationToken, false, item.Tcs);
	}

	/// <summary>
	/// 发送异步工作指令到Actor的任务队列中，不等待其完成
	/// </summary>
	/// <param name="work">要执行的异步工作内容，以Func<Task />委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认使用Actor.TimeOut的值</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	public void Tell(Func<Task> work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		ActionAsyncWrapper item = new ActionAsyncWrapper(work)
		{
			Owner       = this,
			TimeOut     = timeOut,
			CallChainId = NextChainId()
		};
		item.IsTell = true;
		Post(item, cancellationToken, false, item.Tcs);
	}

	/// <summary>
	/// 发送同步工作指令到Actor的任务队列中并等待其完成
	/// 注意：调用该方法禁止丢弃Task，如需丢弃Task请使用Tell方法
	/// </summary>
	/// <param name="work">要执行的同步工作内容，以Action委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认使用Actor.TimeOut的值</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	/// <returns>返回表示异步操作的Task对象</returns>
	public Task SendAsync(Action work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		var (flag, callChainId) = IsNeedEnqueue();
		if (flag)
		{
			return Enqueue(work, callChainId, false, timeOut, cancellationToken);
		}
		cancellationToken.ThrowIfCancellationRequested();
		work();
		return Task.CompletedTask;
	}

	/// <summary>
	/// 发送有返回值的同步工作指令到Actor的任务队列中并等待其完成
	/// </summary>
	/// <typeparam name="T">返回值的类型</typeparam>
	/// <param name="work">要执行的同步工作内容，以Func<T />委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认使用Actor.TimeOut的值</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	/// <returns>返回包含执行结果的Task<T />对象</returns>
	public Task<T> SendAsync<T>(Func<T> work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		var (flag, callChainId) = IsNeedEnqueue();
		if (flag)
		{
			return Enqueue(work, callChainId, false, timeOut, cancellationToken);
		}
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(work());
	}

	/// <summary>
	/// 发送异步工作指令到Actor的任务队列中并等待其完成
	/// </summary>
	/// <param name="work">要执行的异步工作内容，以Func<Task />委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认为int.MaxValue</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	/// <returns>返回表示异步操作的Task对象</returns>
	public Task SendAsync(Func<Task> work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		return SendAsync(work, timeOut, checkLock: true, cancellationToken);
	}

	/// <summary>
	/// 发送异步工作指令到Actor的任务队列中并等待其完成，支持配置是否检查锁
	/// </summary>
	/// <param name="work">要执行的异步工作内容，以Func<Task />委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认为int.MaxValue</param>
	/// <param name="checkLock">是否检查Actor调用限制锁，true表示检查，false表示不检查</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	/// <returns>返回表示异步操作的Task对象</returns>
	public Task SendAsync(Func<Task> work, int timeOut = int.MaxValue, bool checkLock = true, CancellationToken cancellationToken = default(CancellationToken))
	{
		var (flag, callChainId) = IsNeedEnqueue();
		if (flag)
		{
			return Enqueue(work, callChainId, !checkLock, timeOut, cancellationToken);
		}
		cancellationToken.ThrowIfCancellationRequested();
		return work();
	}

	/// <summary>
	/// 发送有返回值的异步工作指令到Actor的任务队列中并等待其完成
	/// </summary>
	/// <typeparam name="T">返回值的类型</typeparam>
	/// <param name="work">要执行的异步工作内容，以Func<Task /><T />&gt;委托的形式传入</param>
	/// <param name="timeOut">任务执行的超时时间（毫秒），默认为int.MaxValue</param>
	/// <param name="cancellationToken">用于取消任务执行的令牌</param>
	/// <returns>返回包含执行结果的Task<T />对象</returns>
	public Task<T> SendAsync<T>(Func<Task<T>> work, int timeOut = int.MaxValue, CancellationToken cancellationToken = default(CancellationToken))
	{
		var (flag, callChainId) = IsNeedEnqueue();
		if (flag)
		{
			return Enqueue(work, callChainId, false, timeOut, cancellationToken);
		}
		cancellationToken.ThrowIfCancellationRequested();
		return work();
	}
}
