using System;
using System.Threading.Tasks;
using FuFramework.NetWork.Abstractions;
using FuFramework.Utility;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// RPC 数据
/// </summary>
public sealed class RpcData : IDisposable
{
	/// <summary>
	/// 即使在锁内收到响应或停止请求，等待者也在锁外恢复执行。
	/// </summary>
	private readonly TaskCompletionSource<IRpcResult> m_completion;

	/// <summary>
	/// 消息的唯一ID
	/// 从RequestMessage中获得
	/// </summary>
	public long UniqueId { get; }

	/// <summary>
	/// 是否需要回复
	/// </summary>
	public bool IsReply { get; }

	/// <summary>
	/// 创建时间
	/// </summary>
	public long CreatedTime { get; }

	/// <summary>
	/// 计时器消耗的时间
	/// </summary>
	private long ElapseTime { get; set; }

	/// <summary>
	/// 超时时间。单位毫秒
	/// </summary>
	public int Timeout { get; }

	/// <summary>
	/// 请求消息
	/// </summary>
	public IRequestMessage RequestMessage { get; private set; }

	/// <summary>
	/// 响应消息
	/// </summary>
	public IResponseMessage ResponseMessage { get; private set; }

	/// <summary>
	/// RPC 耗时时间.单位毫秒
	/// 从创建到回复的时间差
	/// </summary>
	public long Time { get; private set; }

	/// <summary>
	/// RPC 回复任务
	/// </summary>
	public Task<IRpcResult> Task => m_completion.Task;

	/// <summary>
	/// 创建
	/// </summary>
	/// <param name="requestMessage">请求消息</param>
	/// <param name="isReply">是否需要回复</param>
	/// <param name="timeout">超时时间,单位毫秒,默认10秒</param>
	private RpcData(IRequestMessage requestMessage, bool isReply = true, int timeout = 10000)
	{
		CreatedTime = TimeHelper.UnixTimeMilliseconds();
		RequestMessage = requestMessage;
		UniqueId = requestMessage.UniqueId;
		IsReply = isReply;
		Timeout = timeout;
		m_completion = new TaskCompletionSource<IRpcResult>(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	/// <summary>
	/// 会话停止时，取消这个请求尚未完成的等待。
	/// </summary>
	public void Dispose()
	{
		m_completion.TrySetCanceled();
	}

	/// <summary>
	/// 告知重复请求的调用方已有相同编号在等待，不影响原请求。
	/// </summary>
	internal void RejectDuplicate()
	{
		m_completion.TrySetResult(new RpcResult($"RPC 请求 ID 重复: {UniqueId}"));
	}

	/// <summary>
	/// 保存响应及耗时并唤醒请求方。
	/// </summary>
	/// <param name="responseMessage">编号匹配的响应消息。</param>
	public void Reply(IResponseMessage responseMessage)
	{
		ResponseMessage = responseMessage;
		Time = TimeHelper.UnixTimeMilliseconds() - CreatedTime;
		RpcResult result = new RpcResult(responseMessage);
		m_completion.TrySetResult(result);
	}

	/// <summary>
	/// 记录请求开始时间和等待上限。
	/// </summary>
	/// <param name="requestMessage">待发送的协议请求。</param>
	/// <param name="isReply">是否需要等待回复。</param>
	/// <param name="timeout">请求发出后的最长等待毫秒数。</param>
	/// <returns>尚未进入发送队列的请求记录。</returns>
	public static RpcData Create(IRequestMessage requestMessage, bool isReply = true, int timeout = 10000)
	{
		return new RpcData(requestMessage, isReply, timeout);
	}

	/// <summary>
	/// 累计等待时长，达到上限后以超时结果结束请求。
	/// </summary>
	/// <param name="millisecondsTime">距上一次检查经过的毫秒数。</param>
	/// <returns>需要移出在途表时返回真。</returns>
	internal bool IncrementalElapseTime(long millisecondsTime)
	{
		ElapseTime += millisecondsTime;
		if (ElapseTime >= Timeout)
		{
			var error = $"RPC 请求超时，编号 {UniqueId}";
			m_completion.TrySetResult(new RpcResult(error));
			return true;
		}
		return false;
	}
}
