using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.Core.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Actors.Impl;

/// <summary>
/// 工作包装器
/// </summary>
public abstract class WorkWrapper
{
	/// <summary>
	/// 工作对象
	/// </summary>
	public WorkerActor Owner { get; set; }

	/// <summary>
	/// 超时时间
	/// </summary>
	public int TimeOut { get; set; }

	/// <summary>
	/// 调用链ID
	/// </summary>
	public long CallChainId { get; set; }

	/// <summary>
	/// 执行
	/// </summary>
	/// <returns>队列实际执行结束后完成，业务失败另由完成源传给调用方。</returns>
	public abstract Task DoTask();

	/// <summary>
	/// 获取调用链
	/// </summary>
	/// <returns>用于定位工作委托的诊断文本。</returns>
	public abstract string GetTrace();

	/// <summary>
	/// 向等待方报告执行超时，仍由执行方清理调用链
	/// </summary>
	public abstract void ForceSetResult();

	/// <summary>
	/// 投递方的取消令牌。
	/// </summary>
	internal CancellationToken Token { get; set; }

	/// <summary>
	/// 单向消息没有等待方，由队列报告异常。
	/// </summary>
	internal bool IsTell { get; set; }

	/// <summary>
	/// 将取消和执行错误交给对应的调用方，单向消息只记录错误。
	/// </summary>
	/// <param name="source">调用方等待的完成源。</param>
	/// <param name="error">失败原因。</param>
	protected void Fail<T>(TaskCompletionSource<T> source, Exception error)
	{
		if (error is OperationCanceledException canceled)
		{
			source.TrySetCanceled(canceled.CancellationToken);
			return;
		}
		if (IsTell)
		{
			source.TrySetCanceled();
			LogHelper.Error(error);
		}
		else if (!source.TrySetException(error))
		{
			// 超时已经交给等待方，仍需报告迟到的业务异常。
			LogHelper.Error(error);
		}
	}

	/// <summary>
	/// 设置上下文
	/// </summary>
	protected void SetContext()
	{
		RuntimeContext.SetContext(CallChainId, Owner.Id);
		Owner.CurrentChainId = CallChainId;
	}

	/// <summary>
	/// 重置上下文
	/// </summary>
	public void ResetContext()
	{
		if (Owner.CurrentChainId == CallChainId)
		{
			Owner.CurrentChainId = 0L;
		}
		RuntimeContext.ResetContext();
	}
}
