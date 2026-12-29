using System.Buffers;
using System.Buffers.Binary;
using System.Net.WebSockets;

namespace FuFramework.Gateway;

/// <summary>
/// 同一消息完整发送后才读下一条，每个方向至多持有一帧，慢端自然反压快端。
/// </summary>
internal sealed class Transport(Stream? input, Stream? output, WebSocket? socket)
{
	/// <summary>
	/// 按头部声明的长度逐段读取，连接关闭或 WS 跨消息拼接立即终止。
	/// </summary>
	/// <param name="bytes">需要填满的区域。</param>
	/// <param name="token">本次读取的取消信号。</param>
	/// <returns>是否恰好到达 WebSocket 消息边界。</returns>
	private async ValueTask<bool> FillAsync(Memory<byte> bytes, CancellationToken token)
	{
		if (socket == null)
		{
			await input!.ReadExactlyAsync(bytes, token);
			return false;
		}

		while (true)
		{
			var result = await socket.ReceiveAsync(bytes, token);
			if (result.MessageType != WebSocketMessageType.Binary || result.Count == 0)
				throw new EndOfStreamException();
			bytes = bytes[result.Count..];
			if (bytes.IsEmpty) return result.EndOfMessage;
			if (result.EndOfMessage) throw new InvalidDataException();
		}
	}

	/// <summary>
	/// 先读长度头再租消息体，空闲连接无需保持最大帧的缓冲区。
	/// </summary>
	/// <param name="buffer">接收帧头的缓冲区。</param>
	/// <param name="capacity">当前阶段最大帧长度。</param>
	/// <param name="token">本次读取的取消信号。</param>
	/// <returns>含头的帧长度。</returns>
	private async ValueTask<int> HeaderAsync(Memory<byte> buffer, int capacity, CancellationToken token)
	{
		bool end = await FillAsync(buffer[..Limits.HEADER], token);
		int size = BinaryPrimitives.ReadInt32BigEndian(buffer.Span);
		if (size < Limits.HEADER || size > capacity) throw new InvalidDataException();
		if (socket != null && end != (size == Limits.HEADER)) throw new InvalidDataException();
		return size;
	}

	/// <summary>
	/// 一条 WS 消息只允许包含一个业务帧。
	/// </summary>
	/// <param name="buffer">当前帧剩余字节。</param>
	/// <param name="token">本次读取的取消信号。</param>
	/// <returns>帧体已读完。</returns>
	private async ValueTask BodyAsync(Memory<byte> buffer, CancellationToken token)
	{
		if (buffer.IsEmpty) return;
		bool end = await FillAsync(buffer, token);
		if (socket != null && !end) throw new InvalidDataException();
	}

	/// <summary>
	/// 认证期间固定使用小缓冲，不能通过长度头申请更大内存。
	/// </summary>
	/// <param name="buffer">首包接收缓冲。</param>
	/// <param name="token">首包截止信号。</param>
	/// <returns>接收的完整帧长度。</returns>
	internal async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token)
	{
		int size = await HeaderAsync(buffer, buffer.Length, token);
		await BodyAsync(buffer[Limits.HEADER..size], token);
		return size;
	}

	/// <summary>
	/// WebSocket 每帧对应一条二进制消息，TCP 写入保留原长度头。
	/// </summary>
	/// <param name="bytes">待发送的完整帧。</param>
	/// <param name="token">发送取消信号。</param>
	/// <returns>发送完成。</returns>
	internal ValueTask SendAsync(ReadOnlyMemory<byte> bytes, CancellationToken token)
	{
		return socket == null
			? output!.WriteAsync(bytes, token)
			: socket.SendAsync(bytes, WebSocketMessageType.Binary, true, token);
	}

	/// <summary>
	/// 客户端只允许发送已具备业务授权的请求。禁止再次选角、直接添加物品及未知内部指令。
	/// </summary>
	/// <param name="frame">上行消息头。</param>
	/// <returns>该协议是否允许继续转发。</returns>
	private static bool Allowed(byte[] frame)
	{
		var id = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(Limits.MESSAGE_OFFSET));
		return id is Limits.HEARTBEAT or Limits.BAG_INFO or Limits.BAG_USE or Limits.BAG_REMOVE;
	}

	/// <summary>
	/// 每次传输均有总时限，任一方向失败后同时关闭另一方向。
	/// </summary>
	/// <param name="target">下行目标。</param>
	/// <param name="fromPlayer">是否执行玩家入口检查。</param>
	/// <param name="lifetime">当前会话双向共享的生命周期。</param>
	/// <returns>转发循环退出。</returns>
	internal async ValueTask CopyAsync(Transport target, bool fromPlayer, CancellationTokenSource lifetime)
	{
		int size = (fromPlayer ? Limits.CLIENT_LIMIT : Limits.BODY_LIMIT) + Limits.HEADER;
		var header = new byte[Limits.HEADER];
		long second = 0;
		int count = 0;
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
		try
		{
			while (!lifetime.IsCancellationRequested)
			{
				timeout.CancelAfter(TimeSpan.FromSeconds(Limits.IDLE_SECONDS));
				int length = await HeaderAsync(header, size, timeout.Token);
				if (fromPlayer)
				{
					var now = Environment.TickCount64 / 1000;
					if (now != second)
					{
						count  = 0;
						second = now;
					}
					if (++count > Limits.FRAMES_PER_SECOND || !Allowed(header))
						throw new InvalidDataException();
				}
				if (length == Limits.HEADER)
				{
					await target.SendAsync(header, timeout.Token);
					continue;
				}

				var frame = ArrayPool<byte>.Shared.Rent(length);
				try
				{
					header.CopyTo(frame, 0);
					await BodyAsync(frame.AsMemory(Limits.HEADER, length - Limits.HEADER), timeout.Token);
					await target.SendAsync(frame.AsMemory(0, length), timeout.Token);
				}
				finally
				{
					ArrayPool<byte>.Shared.Return(frame);
				}
			}
		}
		finally
		{
			lifetime.Cancel();
		}
	}
}
