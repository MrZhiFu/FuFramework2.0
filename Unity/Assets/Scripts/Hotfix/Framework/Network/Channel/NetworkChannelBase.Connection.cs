using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络频道基类——连接分部：连接流程、域名解析与地址族校验。
	/// </summary>
	internal abstract partial class NetworkChannelBase : INetworkChannel, IDisposable
	{
		/// <summary>
		/// 是否验证地址
		/// </summary>
		protected bool m_IsVerifyAddress = true;

		/// <summary>
		/// 是否需要由本类解析主机名。默认需要；子类若自行处理主机名（如 WebSocket）可覆写为 false。
		/// </summary>
		protected virtual bool NeedResolveHost => true;

		/// <summary>
		/// 链接目标地址
		/// </summary>
		protected IPEndPoint m_ConnectEndPoint;

		/// <summary>
		/// 是否正在连接中
		/// </summary>
		protected bool m_IsConnecting = false;

		/// <summary>
		/// 是否已释放（供子类在建 Socket 前判断）。
		/// </summary>
		protected bool IsDisposed => m_disposed;

		/// <summary>
		/// 当前域名解析的取消令牌源，同时充当「连接代次」身份：
		/// 每次解析重建，关闭时取消释放，旧代次的解析结果据此作废。
		/// </summary>
		private CancellationTokenSource m_resolveHostCts;

		/// <summary>
		/// 连接到远程主机。
		/// </summary>
		/// <param name="address">远程主机的地址。</param>
		public virtual void Connect(Uri address)
		{
			if (m_Socket != null)
			{
				Close();
				m_Socket = null;
			}

			m_IsVerifyAddress = true;
			m_ConnectEndPoint = null;

			if (IPAddress.TryParse(address.Host, out var ipAddress))
			{
				m_ConnectEndPoint = new IPEndPoint(ipAddress, address.Port);
				CompleteConnectAddress();
				return;
			}

			if (!NeedResolveHost)
			{
				// 子类自行处理主机名（例如 WebSocket 的 URL 由底层客户端解析）。
				CompleteConnectAddress();
				return;
			}

			// 域名解析（Dns.GetHostEntry）是同步阻塞调用，放在主线程会卡帧，
			// 因此丢到线程池执行，解析完成后再回到主线程继续连接流程。
			// 解析期间没有 Socket，Close 会因 m_Socket == null 早退拦不住，
			// 所以此处先置 m_IsConnecting（挡住并发重复建连），并挂上可取消的令牌源（Close/Destroy 时取消）。
			m_IsConnecting = true;
			var resolveHostCts = PrepareResolveHostToken();
			ResolveHostAsync(address, resolveHostCts, resolveHostCts.Token).Forget();
		}

		/// <summary>
		/// 在线程池解析域名，随后在主线程完成连接流程。
		/// 解析期间没有 Socket，只能靠取消令牌拦住「已关闭/已被新一轮连接取代」的旧解析。
		/// </summary>
		/// <param name="uri">远程主机地址</param>
		/// <param name="source">本次解析专属的取消令牌源（同时作为连接代次身份）</param>
		/// <param name="token">取消令牌，来自 source；关闭频道或发起新一轮连接时取消</param>
		private async UniTaskVoid ResolveHostAsync(Uri uri, CancellationTokenSource source, CancellationToken token)
		{
			var host      = uri.Host;
			var port      = uri.Port;
			var succeeded = false;
			try
			{
				// await 前检查：已释放或已取消，则不再发起解析
				if (m_disposed || token.IsCancellationRequested)
				{
					if (!HasNewerResolveAttempt(source)) m_IsConnecting = false;
					return;
				}

				var ipHost = await UniTask.RunOnThreadPool(() => Utility.Net.GetHostIPv4(host), cancellationToken: token);

				// await 后检查：解析期间可能已关闭、销毁，或被新一轮连接取代
				if (m_disposed)
				{
					m_IsConnecting = false;
					return;
				}
				if (token.IsCancellationRequested)
				{
					// 被新一轮连接取代时，m_IsConnecting 归新一轮所有，不能复位
					if (!HasNewerResolveAttempt(source)) m_IsConnecting = false;
					return;
				}
				if (HasNewerResolveAttempt(source)) return;

				if (IPAddress.TryParse(ipHost, out var ipAddress))
				{
					m_ConnectEndPoint = new IPEndPoint(ipAddress, port);
					succeeded        = true;
				}
				else
				{
					// 获取IP失败
					FuLogger.LogError($"IP 地址无效。{host}");
					m_IsVerifyAddress = false;
					Close(ENetworkCloseReason.Lost);
					m_Socket = null;
				}
			}
			catch (OperationCanceledException)
			{
				// 解析被取消属预期路径（关闭/销毁/新一轮连接）；被新一轮取代时不自作主张复位
				if (!m_disposed && !HasNewerResolveAttempt(source)) m_IsConnecting = false;
				return;
			}
			catch (Exception e)
			{
				if (HasNewerResolveAttempt(source)) return;
				FuLogger.LogError($"IP 地址无效。{host} {e.Message}");
				m_IsVerifyAddress = false;
				Close(ENetworkCloseReason.Lost);
				m_Socket = null;
			}

			// 解析失败：先复位连接标记，再沿用原有失败上报路径（无 Socket 时会上报错误事件）
			if (!succeeded) m_IsConnecting = false;

			CompleteConnectAddress();
		}

		/// <summary>
		/// 为本次域名解析准备取消令牌源：取消并释放上一轮解析的令牌源，再新建一个。
		/// </summary>
		/// <returns>本次解析专用的令牌源</returns>
		private CancellationTokenSource PrepareResolveHostToken()
		{
			var old     = m_resolveHostCts;
			var current = new CancellationTokenSource();
			m_resolveHostCts = current;
			if (old != null)
			{
				old.Cancel();
				old.Dispose();
			}

			return current;
		}

		/// <summary>
		/// 取消并释放进行中的域名解析（关闭/销毁时调用）。
		/// 先置空字段再取消，使解析回填结果时通过身份校验判定为过期。
		/// </summary>
		protected void CancelResolveHost()
		{
			var current = m_resolveHostCts;
			if (current == null) return;
			m_resolveHostCts = null;
			current.Cancel();
			current.Dispose();
		}

		/// <summary>
		/// 判断本次解析是否已被新一轮连接取代（旧结果应作废）。
		/// </summary>
		/// <param name="source">发起解析时持有的令牌源</param>
		/// <returns>已被新一轮连接取代返回 true</returns>
		private bool HasNewerResolveAttempt(CancellationTokenSource source)
		{
			var current = m_resolveHostCts;
			return current != null && !ReferenceEquals(current, source);
		}

		/// <summary>
		/// 地址解析完成后校验地址族并通知子类创建 Socket 发起连接。
		/// </summary>
		private void CompleteConnectAddress()
		{
			// 频道已销毁则不再建连（解析/关闭竞态下的兜底）。
			if (m_disposed) return;

			if (m_IsVerifyAddress && m_ConnectEndPoint != null)
			{
				switch (m_ConnectEndPoint.AddressFamily)
				{
					// 地址族校验：仅允许 IPv4/IPv6，其他地址族视为不支持
					case AddressFamily.InterNetwork:
					case AddressFamily.InterNetworkV6:
						break;

					default:
						var errorMessage = $"不支持的地址族 '{m_ConnectEndPoint.AddressFamily}'。";
						if (m_NetworkChannelError == null) throw new InvalidOperationException(errorMessage);
						EnqueueLifecycleEvent(EChannelLifecycleEventType.Error,
						                      errorCode: ENetworkErrorCode.AddressFamilyError,
						                      socketError: SocketError.Success,
						                      errorMessage: errorMessage);
						// 不会发起连接，复位标记，避免解析阶段置位的 m_IsConnecting 卡住后续重连
						m_IsConnecting = false;
						return;
				}
			}

			m_SendState.Reset();
			m_ReceiveState.PrepareForPacketHeader();

			OnConnectEndPointReady();
		}

		/// <summary>
		/// 连接目标地址已解析完成（或已确认解析失败）时由子类实现：创建 Socket 并发起连接。
		/// </summary>
		protected abstract void OnConnectEndPointReady();
	}
}