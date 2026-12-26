using System;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Actors.Impl;

/// <summary>
/// 有返回值的泛型包装器
/// </summary>
/// <typeparam name="T">委托的结果类型。</typeparam>
public class FuncWrapper<T> : WorkWrapper
{
	/// <summary>
	/// 工作对象
	/// </summary>
	public Func<T> Work { get; }

	/// <summary>
	/// 工作等待
	/// </summary>
	public TaskCompletionSource<T> Tcs { get; }

	/// <summary>
	/// 构建有返回值的泛型包装器
	/// </summary>
	/// <param name="work">工作单元</param>
	public FuncWrapper(Func<T> work)
	{
		Work = work;
		Tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	/// <summary>
	/// 执行
	/// </summary>
	/// <returns>队列实际执行结束后完成，业务失败另由完成源传给调用方。</returns>
	public override Task DoTask()
	{
		try
		{
			SetContext();
			Token.ThrowIfCancellationRequested();
			var result = Work();
			Tcs.TrySetResult(result);
		}
		catch (Exception ex)
		{
			Fail(Tcs, ex);
		}
		finally
		{
			ResetContext();
		}
		return Task.CompletedTask;
	}

	/// <summary>
	/// 获取调用链
	/// </summary>
	/// <returns>用于定位工作委托的诊断文本。</returns>
	public override string GetTrace()
	{
		return Work.Target?.ToString() + "|" + Work.Method.Name;
	}

	/// <summary>
	/// 通知等待方执行超时
	/// </summary>
	public override void ForceSetResult()
	{
		Fail(Tcs, new TimeoutException($"Actor {Owner.Id} 的任务执行超过 {TimeOut} 毫秒"));
	}
}
