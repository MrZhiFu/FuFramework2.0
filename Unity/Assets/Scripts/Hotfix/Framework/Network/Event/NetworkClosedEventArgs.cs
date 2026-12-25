using Hotfix.Framework.Event;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络连接关闭事件。
	/// </summary>
	public sealed class NetworkClosedEventArgs : GameEventArgs
	{
		/// <summary>
		/// 关闭事件入队时的连接代次。事件送达前，同一频道可能已重新连接。
		/// </summary>
		private int m_connectionVersion;

		/// <summary>
		/// 获取网络频道。
		/// </summary>
		public INetworkChannel NetworkChannel { get; private set; }

		/// <summary>
		/// 关闭原因（主动关闭 / 异常断线；业务据此决定是否自动重连）
		/// </summary>
		public ENetworkCloseReason CloseReason { get; private set; }

		/// <summary>
		/// 判断频道是否仍处于关闭时的连接代次。自定义频道未提供代次时，由订阅者按频道引用判断。
		/// </summary>
		public bool IsCurrentConnection => NetworkChannel != null && (NetworkChannel is not NetworkChannelBase channel || channel.ConnectionVersion == m_connectionVersion);

		/// <summary>
		/// 创建网络连接关闭事件。
		/// </summary>
		/// <param name="networkChannel">网络频道。</param>
		/// <param name="closeReason">关闭原因。</param>
		/// <returns>创建的网络连接关闭事件。</returns>
		public static NetworkClosedEventArgs Create(INetworkChannel networkChannel, ENetworkCloseReason closeReason)
		{
			return Create(networkChannel, closeReason, networkChannel is NetworkChannelBase channel ? channel.ConnectionVersion : 0);
		}

		/// <summary>
		/// 广播关闭事件时保留入队时的连接代次。
		/// </summary>
		/// <param name="networkChannel">网络频道。</param>
		/// <param name="closeReason">关闭原因。</param>
		/// <param name="connectionVersion">关闭事件入队时的连接代次。</param>
		/// <returns>创建的网络连接关闭事件。</returns>
		internal static NetworkClosedEventArgs Create(INetworkChannel networkChannel, ENetworkCloseReason closeReason, int connectionVersion)
		{
			var networkClosedEventArgs = ReferencePool.Acquire<NetworkClosedEventArgs>();
			networkClosedEventArgs.NetworkChannel      = networkChannel;
			networkClosedEventArgs.CloseReason         = closeReason;
			networkClosedEventArgs.m_connectionVersion = connectionVersion;
			return networkClosedEventArgs;
		}

		/// <summary>
		/// 清理网络连接关闭事件。
		/// </summary>
		public override void Clear()
		{
			NetworkChannel      = null;
			CloseReason         = ENetworkCloseReason.Active;
			m_connectionVersion = 0;
		}
	}
}