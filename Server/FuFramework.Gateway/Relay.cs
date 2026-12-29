using System.Buffers.Binary;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace FuFramework.Gateway;

/// <summary>
/// 每个玩家单独占用一条内部连接，保留原 Game 的连接归属、推送和断线取消语义。
/// </summary>
internal sealed class Relay(DirectoryState directory, Credentials credentials)
{
	/// <summary>
	/// 活跃和累计统计不含尚未认证的连接。
	/// </summary>
	private int m_active;

	/// <summary>
	/// 累计通过入场校验的连接数。
	/// </summary>
	private long m_admitted;

	/// <summary>
	/// 在握手阶段关闭的连接数。
	/// </summary>
	private long m_denied;

	/// <summary>
	/// 只暴露汇总指标，不记录账号、角色或票据。
	/// </summary>
	/// <returns>监控系统文本格式的指标行。</returns>
	internal string Metrics() =>
		$"fu_gateway_active {Volatile.Read(ref m_active)}\n" +
		$"fu_gateway_admitted_total {Interlocked.Read(ref m_admitted)}\n" +
		$"fu_gateway_rejected_total {Interlocked.Read(ref m_denied)}\n" +
		$"fu_gateway_open_zones {directory.Current.Active.Count}\n";

	/// <summary>
	/// 进入 Game 前只允许心跳与一次绑定角色的请求。票据不在内网中转发。
	/// </summary>
	/// <param name="player">玩家连接。</param>
	/// <param name="token">首包截止或连接关闭时取消。</param>
	/// <returns>目标游戏服与已去除票据的登录帧。</returns>
	private async ValueTask<(Zone Zone, byte[] Login)> AuthenticateAsync(Transport player, CancellationToken token)
	{
		var frame = new byte[Limits.HEADER + Limits.ADMISSION_LIMIT];
		for (int attempt = 0; attempt < Limits.AUTH_SECONDS; attempt++)
		{
			int size = await player.ReadAsync(frame, token);
			if (frame[Limits.ZIP_OFFSET] != 0) throw new InvalidDataException();
			int id = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(Limits.MESSAGE_OFFSET));
			if (id == Limits.HEARTBEAT)
			{
				var response = Wire.Rewrite(frame, id + 1, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
				await player.SendAsync(response, token);
				continue;
			}
			if (id != Limits.ENTER) throw new InvalidDataException();
			long role = Wire.Number(frame.AsSpan(Limits.HEADER, size - Limits.HEADER), 1);
			var ticket = Wire.Credential(frame.AsSpan(Limits.HEADER, size - Limits.HEADER));
			var zone = credentials.Redeem(role, ticket, directory.Current);
			return (zone, Wire.Rewrite(frame, id, role));
		}
		throw new InvalidDataException();
	}

	/// <summary>
	/// TCP 和 WS 共用握手及收发循环。认证超时或下游异常只关闭当前玩家。
	/// </summary>
	/// <param name="player">客户端传输。</param>
	/// <param name="disconnected">连接关闭信号。</param>
	/// <param name="shutdown">宿主停止信号。</param>
	/// <returns>当前会话全部转发结束。</returns>
	internal async ValueTask AcceptAsync(Transport player, CancellationToken disconnected, CancellationToken shutdown)
	{
		using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(disconnected, shutdown);
		using var backend = new TcpClient { NoDelay = true };
		bool admitted = false;
		try
		{
			lifetime.CancelAfter(TimeSpan.FromSeconds(Limits.AUTH_SECONDS));
			var (zone, login) = await AuthenticateAsync(player, lifetime.Token);
			var destination = new Uri(zone.SocketUrl);
			await backend.ConnectAsync(destination.Host, destination.Port, lifetime.Token);
			var stream = backend.GetStream();
			await stream.WriteAsync(login, lifetime.Token);
			lifetime.CancelAfter(Timeout.InfiniteTimeSpan);
			var game = new Transport(stream, stream, null);

			admitted = true;
			Interlocked.Increment(ref m_active);
			Interlocked.Increment(ref m_admitted);
			var down = game.CopyAsync(player, false, lifetime);
			try
			{
				await player.CopyAsync(game, true, lifetime);
			}
			finally
			{
				lifetime.Cancel();
				await down;
			}
		}
		catch (Exception e) when (e is IOException or SocketException or WebSocketException or OperationCanceledException
		                          or InvalidDataException or ObjectDisposedException)
		{
			if (!admitted) Interlocked.Increment(ref m_denied);
		}
		finally
		{
			if (admitted) Interlocked.Decrement(ref m_active);
		}
	}
}
