using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// RPC会话
/// </summary>
public sealed class RpcSession : IRpcSession, IDisposable
{
	/// <summary>
	/// 出入队与停止共用一把锁，避免请求从待发转为已发时被遗漏。
	/// </summary>
	private readonly object m_gate = new();

	/// <summary>
	/// 等待网络层按顺序取出的消息。
	/// </summary>
	private readonly Queue<RpcData> m_waiting = new();

	/// <summary>
	/// 尚未结算的请求编号，包含待发和已发的请求。
	/// </summary>
	private readonly HashSet<long> m_pendingIds = new();

	/// <summary>
	/// 已交给网络层发送，正在等回复的请求。
	/// </summary>
	private readonly Dictionary<long, RpcData> m_sent = new();

	/// <summary>
	/// 停止后不再接受新请求。
	/// </summary>
	private bool m_stopped;

	/// <summary>
	/// 释放会话时取消剩余等待。
	/// </summary>
	public void Dispose() => Stop();

	/// <summary>
	/// 登记一个需要回复的请求，重复编号立即返回失败。
	/// </summary>
	/// <param name="message">待发送的请求。</param>
	/// <param name="timeOutMillisecond">交给网络层后等待回复的最长毫秒数。</param>
	/// <returns>响应或失败结果，停止时任务被取消。</returns>
	public Task<IRpcResult> Call(IRequestMessage message, int timeOutMillisecond = 10000)
	{
		var request = RpcData.Create(message, isReply: true, timeOutMillisecond);
		lock (m_gate)
		{
			if (m_stopped)
				request.Dispose();
			else if (!m_pendingIds.Add(request.UniqueId))
				request.RejectDuplicate();
			else
				m_waiting.Enqueue(request);
		}
		return request.Task;
	}

	/// <summary>
	/// 加入无需等待回复的消息，停止后拒绝入队。
	/// </summary>
	/// <param name="message">只需发送一次的请求。</param>
	public void Send(IRequestMessage message)
	{
		lock (m_gate)
		{
			ObjectDisposedException.ThrowIf(m_stopped, this);
			m_waiting.Enqueue(RpcData.Create(message, isReply: false));
		}
	}

	/// <summary>
	/// 查看下一条待发消息但不改变队列。
	/// </summary>
	/// <returns>队头消息，没有消息时返回空。</returns>
	public RpcData TryPeek()
	{
		lock (m_gate)
			return m_waiting.TryPeek(out var request) ? request : null;
	}

	/// <summary>
	/// 按提交顺序取出一条消息，同时登记需要等待的回复。
	/// </summary>
	/// <returns>本次应发送的消息，没有消息时返回空。</returns>
	public RpcData Handler()
	{
		lock (m_gate)
		{
			if (!m_waiting.TryDequeue(out var request))
				return null;
			if (request.IsReply)
				m_sent.Add(request.UniqueId, request);
			return request;
		}
	}

	/// <summary>
	/// 将网络响应交给编号匹配的等待者。
	/// </summary>
	/// <param name="message">网络返回的响应。</param>
	/// <returns>找到对应请求时返回真，重复或过期回复返回假。</returns>
	public bool Reply(IResponseMessage message)
	{
		lock (m_gate)
		{
			if (!m_sent.Remove(message.UniqueId, out var request))
				return false;
			m_pendingIds.Remove(message.UniqueId);
			request.Reply(message);
			return true;
		}
	}

	/// <summary>
	/// 推进已发请求的等待时间，完成并移除超时项。
	/// </summary>
	/// <param name="elapseMillisecondsTime">距离上一次检查经过的毫秒数。</param>
	public void Tick(int elapseMillisecondsTime)
	{
		lock (m_gate)
		{
			foreach (var pair in m_sent)
			{
				if (!pair.Value.IncrementalElapseTime(elapseMillisecondsTime))
					continue;
				m_pendingIds.Remove(pair.Key);
				m_sent.Remove(pair.Key);
			}
		}
	}

	/// <summary>
	/// 停止入队，立即取消待发和已发的请求。
	/// </summary>
	public void Stop()
	{
		lock (m_gate)
		{
			m_stopped = true;
			while (m_waiting.TryDequeue(out var request))
				request.Dispose();
			foreach (var sent in m_sent.Values)
				sent.Dispose();
			m_sent.Clear();
			m_pendingIds.Clear();
		}
	}
}
