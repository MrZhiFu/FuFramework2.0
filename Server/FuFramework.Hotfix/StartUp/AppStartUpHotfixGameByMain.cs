using FuFramework.Apps.Common.Session;
using FuFramework.SuperSocket.Connection;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.SuperSocket.WebSocket.Server;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.StartUp;

/// <summary>
/// 游戏服务器的网络入口及停止流程。
/// </summary>
internal partial class AppStartUpHotfixGame
{
	/// <summary>
	/// 以客户端帧格式和压缩器启动游戏服网络服务。
	/// </summary>
	/// <returns>启动完成时返回，启动错误传给宿主。</returns>
	public override async Task StartAsync()
	{
		await StartServerAsync<ClientMessageDecoderHandler, ClientMessageEncoderHandler>(new DefaultMessageCompressHandler(), new DefaultMessageDecompressHandler(), HotfixManager.GetListHttpHandler(), HotfixManager.GetHttpHandler);
	}

	/// <summary>
	/// 重新加载游戏配置，首次启动时再创建监听服务。
	/// </summary>
	/// <param name="reload">是否仅刷新已有服务的配置和代理。</param>
	/// <returns>配置及本次启动所需的服务准备完成时返回。</returns>
	public async Task RunServer(bool reload = false)
	{
		var dataDirectory = ConfigComponent.DataDirectory(Environment.GetEnvironmentVariable("FU_CONFIG_VERSION"));
		await ConfigComponent.Instance.LoadConfigAsync(dataDirectory, Setting.ShutdownToken, reload);
		if (reload)
		{
			ActorManager.ClearAgent();
			return;
		}

		await StartAsync();
	}

	/// <summary>
	/// 通过底层连接实例确认身份，避免迟到的断开事件清除新连接。
	/// </summary>
	/// <param name="appSession">已断开的底层会话。</param>
	/// <param name="disconnectEventArgs">底层报告的关闭原因。</param>
	/// <returns>会话表更新和退出通知派发完成时返回。</returns>
	protected override ValueTask OnDisconnected(IAppSession appSession, CloseEventArgs disconnectEventArgs)
	{
		LogHelper.Info("客户端连接已断开，原因及连接编号：" + appSession.SessionID + "  " + disconnectEventArgs.Reason);
		SessionManager.Disconnected(appSession);
		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// 登记新连接，达到容量上限时先告知客户端再关闭连接。
	/// </summary>
	/// <param name="appSession">刚连入的游戏会话。</param>
	/// <returns>连接已登记或满员处理完成时返回。</returns>
	protected override async ValueTask OnConnected(IAppSession appSession)
	{
		LogHelper.Info("客户端连接成功，连接编号：" + appSession.SessionID + " RemoteEndPoint:" + appSession.RemoteEndPoint);
		var netChannel = new DefaultNetWorkChannel(appSession, Setting, null, appSession is WebSocketSession);
		var session = new Session(appSession.SessionID, netChannel);
		if (SessionManager.TryAdd(session, Setting.MaxClientCount))
			return;

		try
		{
			await netChannel.WriteAsync(new NotifyServerFullyLoaded(), netChannel.ClosedToken);
		}
		finally
		{
			await netChannel.CloseAsync();
		}
	}

	/// <summary>
	/// 仅处理当前仍登记的会话消息，心跳原路回复，其他消息交给对应的业务处理器。
	/// </summary>
	/// <param name="appSession">接收消息的底层会话。</param>
	/// <param name="message">协议过滤器返回的完整消息。</param>
	/// <returns>本次心跳回复或业务处理结束时完成。</returns>
	protected override async ValueTask PackageHandler(IAppSession appSession, IMessage message)
	{
		if (message is OuterNetworkMessage outerNetworkMessage)
		{
			var netWorkChannel = SessionManager.GetChannel(appSession.SessionID);
			if (netWorkChannel == null || netWorkChannel.GameAppSession != appSession || netWorkChannel.IsClosed())
				return;

			if (outerNetworkMessage.Header.OperationType == EMessageOperationType.HeartBeat)
			{
				if (Setting.IsDebug && Setting.IsDebugReceive && Setting.IsDebugReceiveHeartBeat)
				{
					LogHelper.Debug($"---收到{outerNetworkMessage.ToFormatMessageString()}");
				}

				// 心跳消息回复
				await ReplyHeartBeatAsync(netWorkChannel, (MessageObject)outerNetworkMessage.DeserializeMessageObject(), netWorkChannel.ClosedToken);
				return;
			}

			if (Setting.IsDebug && Setting.IsDebugReceive)
			{
				LogHelper.Debug($"---收到{outerNetworkMessage.ToFormatMessageString()}");
			}

			var handler = HotfixManager.GetTcpHandler(outerNetworkMessage.Header.MessageId);
			if (handler == null)
			{
				LogHelper.Error($"找不到[{outerNetworkMessage.Header.MessageId}][{message.GetType()}]对应的handler");
				return;
			}

			// 执行消息分发处理
			await InvokeMessageHandler(handler, outerNetworkMessage.DeserializeMessageObject(), netWorkChannel, netWorkChannel.ClosedToken);
		}
	}

	/// <summary>
	/// 按网络、会话、定时器、角色队列、保存和释放的顺序停服。
	/// </summary>
	/// <param name="message">宿主传入的停服原因。</param>
	/// <returns>所有清理环节结束时完成，任一环节失败则汇总抛出。</returns>
	public override async Task StopAsync(string message = "")
	{
		var failures = new List<Exception>();
		try
		{
			await base.StopAsync(message);
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}

		try
		{
			await SessionManager.RemoveAllAsync();
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}

		await StopActorsAsync(failures);
		if (failures.Count > 0)
			throw new AggregateException("停服期间部分清理未成功", failures);
	}

	/// <summary>
	/// 先停止新调度，排空角色队列后保存并释放实例。单步失败时继续尝试其他清理。
	/// </summary>
	/// <param name="failures">记录尚未向宿主报告的停服异常。</param>
	/// <returns>所有与角色有关的停服步骤已执行时完成。</returns>
	private static async ValueTask StopActorsAsync(List<Exception> failures)
	{
		try
		{
			await QuartzTimer.Stop();
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}

		try
		{
			await ActorManager.AllFinish();
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}

		try
		{
			await GlobalTimer.Stop();
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}

		try
		{
			await ActorManager.RemoveAll();
		}
		catch (Exception exception)
		{
			failures.Add(exception);
		}
	}
}
