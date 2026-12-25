using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// RPC 配对状态：按 UniqueId 登记等待中的请求，TryReply 配对回包唤醒 await，Update 超时清理，Dispose 终结全部挂起。
	/// </summary>
	internal sealed class RpcState : IDisposable
	{
		/// <summary>
		/// 等待回复的请求字典（UniqueId → 等待载体 RpcMessageData）
		/// </summary>
		private readonly ConcurrentDictionary<long, RpcMessageData> m_waitingReplyDict = new();

		/// <summary>
		/// RPC 超时时间。单位毫秒
		/// </summary>
		private readonly int m_rpcTimeout;

		/// <summary>
		/// 自上次消费以来是否发生过 RPC 超时（供频道联动立即探活；读取即清零）
		/// </summary>
		private bool m_hasTimeout;

		/// <summary>
		/// 读取并清零"发生过 RPC 超时"标志（频道据此立即拉满心跳流逝，下一帧补发心跳体检链路，不等下一个心跳周期）
		/// </summary>
		/// <returns>是否存在尚未消费的超时。</returns>
		public bool ConsumeTimeoutFlag()
		{
			var has = m_hasTimeout;
			m_hasTimeout = false;
			return has;
		}

		/// <summary>
		/// 创建 RPC 状态（超时取 <see cref="NetworkModule.RPC_TIMEOUT_DEFAULT"/>）
		/// </summary>
		public RpcState()
		{
			m_rpcTimeout = NetworkModule.RPC_TIMEOUT_DEFAULT;
			if (m_rpcTimeout < NetworkModule.RPC_TIMEOUT_MIN)
			{
				throw new InvalidOperationException("RPC 超时配置低于下限（NetworkModule.RPC_TIMEOUT_MIN）");
			}
		}

		/// <summary>
		/// 终结所有挂起的 RPC 请求。
		/// 注意：本方法可重复调用（断线后重连会再次触发）。
		/// 断线/销毁时必须让所有挂起的请求以异常结束，否则 await 会永久悬挂（原实现只做了字典 Clear）。
		/// </summary>
		public void Dispose()
		{
			CancelPending(DetachPending());
		}

		/// <summary>
		/// 仅摘出当前连接的等待，避免同步取消续体重入后误清新请求。
		/// </summary>
		/// <returns>待取消的请求，空表返回 null。</returns>
		internal List<RpcMessageData> DetachPending()
		{
			List<RpcMessageData> pending = null;
			foreach (var (id, data) in m_waitingReplyDict)
			{
				if (!TryTake(id, data)) continue;

				pending ??= new List<RpcMessageData>();
				pending.Add(data);
#if UNITY_EDITOR
				NetworkDebug.OnRpcSettled((int)id, ENetworkMessageStatus.Canceled, data.ElapseTime);
#endif
			}

			return pending;
		}

		/// <summary>
		/// 在频道锁外取消已摘出的等待。
		/// </summary>
		/// <param name="pending">旧连接的在途请求。</param>
		internal static void CancelPending(List<RpcMessageData> pending)
		{
			if (pending == null) return;

			foreach (var data in pending)
			{
				data.Cancel();
			}
		}

		/// <summary>
		/// 处理 RPC 回复消息：按 UniqueId 配对等待中的请求并唤醒其 await。
		/// </summary>
		/// <param name="msgObj">要处理的消息对象，必须实现IResponseMessage接口。</param>
		/// <returns>如果成功处理回复消息，则返回true；否则返回false。</returns>
		public bool TryReply(MessageObject msgObj)
		{
			if (msgObj is not IResponseMessage responseMessage) return false;
			if (!m_waitingReplyDict.TryRemove(msgObj.UniqueId, out var rpcMessageData)) return false;

#if UNITY_EDITOR
			// 网络调试面板终点回写：请求记录状态置为已回并记录耗时
			rpcMessageData.UpdateElapsed(Time.realtimeSinceStartupAsDouble);
			NetworkDebug.OnRpcSettled(msgObj.UniqueId, ENetworkMessageStatus.Replied, rpcMessageData.ElapseTime);
#endif

			rpcMessageData.Reply(responseMessage);
			return true;
		}

		/// <summary>
		/// 登记请求，拒绝共享同一在途编号的第二次调用。
		/// </summary>
		/// <param name="id">登记时的请求编号。</param>
		/// <param name="request">请求消息。</param>
		/// <returns>本次调用独有的等待载体。</returns>
		internal RpcMessageData Register(int id, IRequestMessage request)
		{
			var data = RpcMessageData.Create(request);
			if (!m_waitingReplyDict.TryAdd(id, data))
			{
				throw new InvalidOperationException($"[Network] RPC 请求编号重复：{id}");
			}

			return data;
		}

		/// <summary>
		/// 原子匹配编号与等待实例，防止旧回调移除已复用编号的新请求。
		/// </summary>
		/// <param name="id">登记时的请求编号。</param>
		/// <param name="data">本次调用的等待载体。</param>
		/// <returns>是否取得本次等待的完成权。</returns>
		internal bool TryTake(long id, RpcMessageData data)
		{
			ICollection<KeyValuePair<long, RpcMessageData>> entries = m_waitingReplyDict;
			return entries.Remove(new KeyValuePair<long, RpcMessageData>(id, data));
		}

		/// <summary>
		/// 等待已登记请求的结果，等待结束时注销取消回调。
		/// </summary>
		/// <param name="id">登记时的请求编号。</param>
		/// <param name="data">本次调用的等待载体。</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <returns>服务器响应消息。</returns>
		internal async UniTask<IResponseMessage> WaitAsync(int id, RpcMessageData data, CancellationToken token)
		{
			using var registration = token.Register(() =>
			{
				if (TryTake(id, data)) data.Cancel();
			});

			return await data.Task;
		}

		/// <summary>
		/// 推进在途请求的超时计时。
		/// </summary>
		public void Update()
		{
			if (m_waitingReplyDict.IsEmpty) return;

			var now = Time.realtimeSinceStartupAsDouble;
			foreach (var (id, data) in m_waitingReplyDict)
			{
				// 超时会同步唤醒调用方，必须先摘出本次等待。
				if (!data.UpdateElapsed(now) || !TryTake(id, data)) continue;

				data.Timeout();
				m_hasTimeout = true;
#if UNITY_EDITOR
				NetworkDebug.OnRpcSettled((int)id, ENetworkMessageStatus.Timeout, data.ElapseTime);
#endif
			}
		}
	}
}
