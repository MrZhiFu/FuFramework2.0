using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 单次 RPC 调用的等待载体：以 UniTaskCompletionSource 承载 await，由 Reply（回包配对）、Cancel（断线/销毁）、超时三条路径终结等待。
	/// </summary>
	internal sealed class RpcMessageData
	{
		/// <summary>
		/// 超时时间。单位毫秒
		/// </summary>
		public int TimeoutTime { get; }

		/// <summary>
		/// 登记请求时的实时秒数。
		/// </summary>
		private readonly double m_startTime;

		/// <summary>
		/// 最近一次主线程采样的耗时，供后台断线回调读取。
		/// </summary>
		private long m_elapseTime;

		/// <summary>
		/// 请求已等待的毫秒数。
		/// </summary>
		public long ElapseTime
		{
			get => Volatile.Read(ref m_elapseTime);
			private set => Volatile.Write(ref m_elapseTime, value);
		}

		/// <summary>
		/// 请求消息
		/// </summary>
		public IRequestMessage RequestMessage { get; }

		/// <summary>
		/// 底层任务完成源
		/// </summary>
		private readonly UniTaskCompletionSource<IResponseMessage> m_tcs;

		/// <summary>
		/// 等待的返回结果。UniTaskCompletionSource.Task 支持被多个调用方重复 await。
		/// </summary>
		public UniTask<IResponseMessage> Task => m_tcs.Task;

		/// <summary>
		/// 创建 RPC 消息数据对象
		/// </summary>
		/// <param name="requestMessage">请求消息</param>
		private RpcMessageData(IRequestMessage requestMessage)
		{
			RequestMessage = requestMessage;
			TimeoutTime    = NetworkModule.RPC_TIMEOUT_DEFAULT;
			m_startTime    = Time.realtimeSinceStartupAsDouble;
			m_tcs          = new UniTaskCompletionSource<IResponseMessage>();
		}

		/// <summary>
		/// 创建RPC 消息数据对象
		/// </summary>
		/// <param name="actorRequestMessage">请求消息</param>
		internal static RpcMessageData Create(IRequestMessage actorRequestMessage)
		{
			return new RpcMessageData(actorRequestMessage);
		}

		/// <summary>
		/// 设置等待的返回结果
		/// </summary>
		/// <param name="responseMessage"></param>
		public void Reply(IResponseMessage responseMessage)
		{
			m_tcs.TrySetResult(responseMessage);
		}

		/// <summary>
		/// 以取消异常终结本次等待（断线/销毁时由 RpcState.Dispose 调用），
		/// 避免调用方 await 永久悬挂。
		/// </summary>
		public void Cancel()
		{
			m_tcs.TrySetException(new OperationCanceledException("RPC 调用已取消。消息为：" + RequestMessage));
		}

		/// <summary>
		/// 按登记起点判断超时，仅调试读数取整。
		/// </summary>
		/// <param name="now">主线程本轮采样的实时秒数。</param>
		/// <returns>是否已到超时期限。</returns>
		internal bool UpdateElapsed(double now)
		{
			// 同步续体可能在本轮采样后登记新请求。
			var elapsedMs = Math.Max(0d, now - m_startTime) * 1000d;
			ElapseTime    = (long)elapsedMs;
			return elapsedMs >= TimeoutTime;
		}

		/// <summary>
		/// 以超时异常终结已摘出的等待。
		/// </summary>
		internal void Timeout()
		{
			m_tcs.TrySetException(new TimeoutException("RPC 调用超时。消息为：" + RequestMessage));
		}
	}
}
