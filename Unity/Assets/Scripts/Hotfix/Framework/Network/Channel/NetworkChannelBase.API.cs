using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络频道基类——对外 API 分部：心跳提供者注册、RPC 调用。
	/// </summary>
	internal abstract partial class NetworkChannelBase : INetworkChannel, IDisposable
	{
		/// <summary>
		/// RPC 状态
		/// </summary>
		private readonly RpcState m_rpcState;

		/// <summary>
		/// 心跳提供者（游戏侧派生实现，经生成物注册）
		/// </summary>
		public IHeartBeatReqCreator HeartBeatReqCreator { get; private set; }

		/// <summary>
		/// 注册心跳提供者（覆盖频道默认的心跳间隔与判死阈值）
		/// </summary>
		/// <param name="handler">心跳提供者对象</param>
		public void RegisterHeartBeatReqCreator(IHeartBeatReqCreator handler)
		{
			handler.NotNull(nameof(handler));
			HeartBeatReqCreator = handler;
		}

		/// <summary>
		/// 向远程主机发起 RPC 调用：发送请求并挂起等待服务器响应。
		/// 登记等待与请求入队同时完成，未连接时立即失败。
		/// 详细说明与示例见 <see cref="INetworkChannel.CallAsync{TResponse}"/>。
		/// </summary>
		/// <typeparam name="TResponse">响应消息类型，从请求实现的 IRequestMessage&lt;TResponse&gt; 自动推断。</typeparam>
		/// <param name="msgObj">请求消息对象（须为生成器产出的、实现映射接口的 Req 消息）。</param>
		/// <param name="cancellationToken">取消令牌；取消时从在途表移除本请求并以取消结束等待。</param>
		/// <returns>服务器响应消息；响应类型与 TResponse 不符时抛出异常（而非返回 null）。</returns>
		public async UniTask<TResponse> CallAsync<TResponse>(IRequestMessage<TResponse> msgObj, CancellationToken cancellationToken)
			where TResponse : MessageObject, IResponseMessage
		{
			msgObj.NotNull(nameof(msgObj));

			var result = await CallRpcAsync((MessageObject)msgObj, cancellationToken);
			if (result is TResponse response) return response;

			// 编译期已锁定 Req→Resp 配对，此处只可能因服务器回包类型异常触发——显式失败优于原 as 的静默 null。
			throw new InvalidOperationException($"RPC 响应类型不匹配。请求:{msgObj.GetType().Name}, 期望响应:{typeof(TResponse).Name}, 实际:{result?.GetType().Name ?? "null"}");
		}

		/// <summary>
		/// 登记时需要读取 Unity 实时时钟，后台调用先切回主线程。
		/// </summary>
		/// <param name="msg">请求消息。</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <returns>等待配对回包的任务。</returns>
		private UniTask<IResponseMessage> CallRpcAsync(MessageObject msg, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();

			var id = msg.UniqueId;
			if (PlayerLoopHelper.IsMainThread) return EnqueueRpcAsync(msg, id, null, token);

			return CallRpcFromWorkerAsync(msg, id, token);
		}

		/// <summary>
		/// 切换线程前记住连接，避免重连后将旧请求发给新连接。
		/// </summary>
		/// <param name="msg">请求消息。</param>
		/// <param name="id">调用时的请求编号。</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <returns>服务器响应消息。</returns>
		private async UniTask<IResponseMessage> CallRpcFromWorkerAsync(MessageObject msg, int id, CancellationToken token)
		{
			INetworkSocket socket;
			lock (m_closeLock) socket = GetRpcSocket(null);

			await UniTask.SwitchToMainThread(token);
			return await EnqueueRpcAsync(msg, id, socket, token);
		}

		/// <summary>
		/// 持有关闭锁时检查频道可用性与连接归属。
		/// </summary>
		/// <param name="expected">切换线程前的连接，未切换时传空。</param>
		/// <returns>当前可用的连接。</returns>
		private INetworkSocket GetRpcSocket(INetworkSocket expected)
		{
			if (m_disposed || m_Socket == null || !IsOpen || (expected != null && !ReferenceEquals(m_Socket, expected)))
			{
				throw new InvalidOperationException("[Network] 网络频道未连接，无法发起 RPC。");
			}

			return m_Socket;
		}

		/// <summary>
		/// 在关闭前完成登记和入队，避免断线清理遗漏已受理的请求。
		/// </summary>
		/// <param name="msg">请求消息。</param>
		/// <param name="id">调用时的请求编号。</param>
		/// <param name="socket">切换线程前的连接，未切换时传空。</param>
		/// <param name="token">调用方的取消令牌。</param>
		/// <returns>等待配对回包的任务。</returns>
		private UniTask<IResponseMessage> EnqueueRpcAsync(MessageObject msg, int id, INetworkSocket socket, CancellationToken token)
		{
			RpcMessageData pending;
			lock (m_SendPacketPool)
			{
				lock (m_closeLock)
				{
					token.ThrowIfCancellationRequested();
					GetRpcSocket(socket);

					pending = m_rpcState.Register(id, (IRequestMessage)msg);
					try
					{
						m_SendPacketPool.AddLast(msg);
					}
					catch
					{
						m_rpcState.TryTake(id, pending);
						throw;
					}
				}
			}

			// 令牌可能在排队期间取消，注册回调时就会同步执行。
			return m_rpcState.WaitAsync(id, pending, token);
		}

		/// <summary>
		/// 设置忽略的消息打印列表（用于过滤高频消息——如心跳、移动同步——的调试日志，
		/// 需开启 ENABLE_NETWORK_REQ_LOG / ENABLE_NETWORK_RSP_LOG 宏后生效）。
		/// </summary>
		/// <param name="sendIds">发送消息ID忽略列表。传 null 清空。</param>
		/// <param name="receiveIds">接收消息ID忽略列表。传 null 清空。</param>
		public void SetIgnoreLogNetworkIds(List<int> sendIds, List<int> receiveIds)
		{
			m_IgnoreSendIds    = sendIds    ?? new List<int>();
			m_IgnoreReceiveIds = receiveIds ?? new List<int>();
		}

#if UNITY_EDITOR
		/// <summary>
		/// 网络调试面板重发专用的非泛型 RPC 调用（仅供 NetworkDebug.Resend 编排使用）。
		/// 说明：运行时 Type 无法调泛型 <see cref="CallAsync{TResponse}"/>（TResponse 编译期推断），
		/// 非泛型路径与业务调用共用同一套登记和入队逻辑。
		/// UniqueId 沿用消息对象新分配值（重发编排不重置），响应/超时/取消经既有 RpcState 终点自然入调试面板记录列表。
		/// </summary>
		/// <param name="msgObj">请求消息对象</param>
		/// <param name="token">网络模块的调试重发取消令牌。</param>
		/// <returns>服务器响应消息</returns>
		internal async UniTask<IResponseMessage> CallForDebugAsync(MessageObject msgObj, CancellationToken token)
		{
			msgObj.NotNull(nameof(msgObj));
			try
			{
				return await CallRpcAsync(msgObj, token);
			}
			catch (Exception)
			{
				// 重发异步失败（未连接/发送异常）：把本次重发请求记录回写为错误态——列表可见痕迹；
				// 入队前失败则无记录产生，OnRpcSettled 按 UniqueId 查不到即静默忽略。
				// 同时复位一次性重发标记（失败路径没有发送埋点去消费它，会泄漏到下一条真实请求）（审查 M-2）。
				// 异常原样上抛，交 Forget 的未观察异常日志（保持既有行为）
				NetworkDebug.ResetResendMark();
				NetworkDebug.OnRpcSettled(msgObj.UniqueId, ENetworkMessageStatus.Error, 0);
				throw;
			}
		}
#endif
	}
}
