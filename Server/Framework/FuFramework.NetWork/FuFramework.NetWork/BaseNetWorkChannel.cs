using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.SuperSocket.Connection;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// 基础网络通道
/// </summary>
public class BaseNetWorkChannel : INetWorkChannel
{
	/// <summary>
	/// 确保本地取消和底层关闭只由第一个请求执行。
	/// </summary>
	private int m_closed;

	/// <summary>
	/// 连接关闭后取消当前频道上尚未完成的业务写入。
	/// </summary>
	public CancellationToken ClosedToken => m_closedIssuer.Token;

	/// <summary>
	/// 关闭源
	/// </summary>
	private readonly CancellationTokenSource m_closedIssuer = new();

	/// <summary>
	/// 网络发送超时时间,单位秒
	/// </summary>
	private readonly TimeSpan m_sendTimeout;

	/// <summary>
	/// 保存当前连接绑定的会话号、角色号等信息。
	/// </summary>
	private readonly ConcurrentDictionary<string, object> m_userData = new ConcurrentDictionary<string, object>();

	/// <summary>
	/// 最近一次收到消息的 UTC 时间刻度。
	/// </summary>
	private long m_lastReceiveMessageTime;

	/// <summary>
	/// 是否是WebSocket
	/// </summary>
	public bool IsWebSocket { get; }

	/// <summary>
	/// 设置
	/// </summary>
	public AppSetting Setting { get; }

	/// <summary>
	/// 会话
	/// </summary>
	public IGameAppSession GameAppSession { get; }

	/// <summary>
	/// Rpc会话
	/// </summary>
	public IRpcSession RpcSession { get; }

	/// <summary>
	/// 记录连接、协议种类与当前应用的发送超时设置。
	/// </summary>
	/// <param name="session">负责实际收发的会话。</param>
	/// <param name="setting">启动配置及停服令牌来源。</param>
	/// <param name="rpcSession">可选的请求等待队列。</param>
	/// <param name="isWebSocket">当前连接是否使用 WebSocket。</param>
	public BaseNetWorkChannel(IGameAppSession session, AppSetting setting, IRpcSession rpcSession, bool isWebSocket)
	{
		setting.CheckNotNull("setting");
		GameAppSession = session;
		IsWebSocket = isWebSocket;
		Setting = setting;
		RpcSession = rpcSession;
		m_sendTimeout = TimeSpan.FromSeconds(Setting.NetWorkSendTimeOutSeconds);
	}

	/// <summary>
	/// 编码并写入消息，调用方取消、频道断开、停服或超时都会结束等待。
	/// </summary>
	/// <param name="messageObject">要发送的协议消息。</param>
	/// <param name="cancellationToken">业务调用方的取消令牌。</param>
	/// <param name="errorCode">只补充尚未指定错误码的响应消息。</param>
	/// <returns>写入结束时完成，取消或传输失败时向调用方抛出异常。</returns>
	public virtual async ValueTask WriteAsync(INetworkMessage messageObject, CancellationToken cancellationToken, int errorCode = 0)
	{
		messageObject.CheckNotNull("messageObject");
		cancellationToken.ThrowIfCancellationRequested();
		ClosedToken.ThrowIfCancellationRequested();
		if (!GameAppSession.IsConnected)
			throw new InvalidOperationException("连接已断开");

		Setting.ShutdownToken.ThrowIfCancellationRequested();
		if (messageObject is IResponseMessage { ErrorCode: 0 } responseMessage && errorCode != 0)
		{
			responseMessage.ErrorCode = errorCode;
		}
		var data = MessageHelper.EncoderHandler.Handler(messageObject);
		if (Setting.IsDebug && Setting.IsDebugSend)
		{
			if (messageObject is IHeartBeatMessage)
			{
				if (Setting.IsDebugSendHeartBeat)
				{
					LogHelper.Debug("---发送" + messageObject.ToFormatMessageString());
				}
			}
			else
			{
				LogHelper.Debug("---发送" + messageObject.ToFormatMessageString());
			}
		}
		using var lifetime = cancellationToken == ClosedToken
			? CancellationTokenSource.CreateLinkedTokenSource(ClosedToken, Setting.ShutdownToken)
			: CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ClosedToken, Setting.ShutdownToken);
		lifetime.CancelAfter(m_sendTimeout);
		lifetime.Token.ThrowIfCancellationRequested();
		await GameAppSession.SendAsync(data, lifetime.Token);
	}

	/// <summary>
	/// 原子标记连接已关闭，清空附加信息并取消在途发送。
	/// </summary>
	/// <returns>本次调用首次关闭连接时返回真。</returns>
	private bool MarkClosed()
	{
		if (Interlocked.Exchange(ref m_closed, 1) != 0)
			return false;
		ClearData();
		m_closedIssuer.Cancel();
		return true;
	}

	/// <summary>
	/// 由断开回调通知通道。
	/// </summary>
	public virtual void Close() => MarkClosed();

	/// <summary>
	/// 取消本地写入后请求底层连接断开。
	/// </summary>
	/// <returns>底层关闭请求处理完成时返回，重复关闭直接返回。</returns>
	public virtual async ValueTask CloseAsync()
	{
		if (MarkClosed() && GameAppSession is IAppSession { IsConnected: true } session)
			await session.CloseAsync(CloseReason.LocalClosing);
	}

	/// <summary>
	/// 检查此频道是否已收到关闭通知。
	/// </summary>
	/// <returns>已停止发送时返回真。</returns>
	public virtual bool IsClosed()
	{
		return m_closedIssuer.IsCancellationRequested;
	}

	/// <summary>
	/// 获取用户数据对象.
	/// 可能会发生转换失败的异常。
	/// 如果数据不存在则返回null
	/// </summary>
	/// <param name="key">数据Key</param>
	/// <typeparam name="T">将要获取的数据类型。</typeparam>
	/// <returns>用户数据对象</returns>
	public T GetData<T>(string key)
	{
		if (m_userData.TryGetValue(key, out var value))
		{
			return (T)value;
		}
		return default(T);
	}

	/// <summary>
	/// 清除自定义数据
	/// </summary>
	public void ClearData()
	{
		m_userData.Clear();
	}

	/// <summary>
	/// 清除当前连接的一项附加信息。
	/// </summary>
	/// <param name="key">要移除的字段名。</param>
	public void RemoveData(string key)
	{
		m_userData.TryRemove(key, out _);
	}

	/// <summary>
	/// 保存当前连接的附加信息。
	/// </summary>
	/// <param name="key">字段名。</param>
	/// <param name="value">会话、角色等关联值。</param>
	public void SetData(string key, object value)
	{
		m_userData[key] = value;
	}

	/// <summary>
	/// 记录本次收到有效消息的时间。
	/// </summary>
	/// <param name="offsetTicks">需要叠加的时间刻度。</param>
	public void UpdateReceiveMessageTime(long offsetTicks = 0L)
	{
		m_lastReceiveMessageTime = DateTime.UtcNow.Ticks + offsetTicks;
	}

	/// <summary>
	/// 计算距上次收到消息的时长。
	/// </summary>
	/// <param name="utcTime">检查时的 UTC 时间。</param>
	/// <returns>当前连接未收到新消息的秒数。</returns>
	public long GetLastMessageTimeSecond(in DateTime utcTime)
	{
		return (utcTime.Ticks - m_lastReceiveMessageTime) / TimeSpan.TicksPerSecond;
	}
}
