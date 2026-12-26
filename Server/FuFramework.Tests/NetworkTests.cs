using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps.Common.Session;
using FuFramework.NetWork;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Message;
using FuFramework.NetWork.Messages;
using FuFramework.Proto.Proto;
using FuFramework.SuperSocket.Connection;
using FuFramework.SuperSocket.Server;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.Utility;
using FuFramework.Utility.Setting;
using ICSharpCode.SharpZipLib.Zip.Compression.Streams;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 使用内存中的协议帧和连接验证网络收发、顶号和停止，不需要启动数据库或监听端口。
/// </summary>
public static class NetworkTests
{
	/// <summary>
	/// 注册测试所需的游戏协议，再执行不依赖真实服务的网络检查。
	/// </summary>
	/// <returns>全部断言通过后完成，失败时抛出具体用例说明。</returns>
	public static async ValueTask RunAsync()
	{
		CheckRegistration();
		MessageHelper.SetMessageDecoderHandler(new ClientMessageDecoderHandler(), new DefaultMessageDecompressHandler());
		MessageHelper.SetMessageEncoderHandler(new ClientMessageEncoderHandler(), new DefaultMessageCompressHandler());
		CheckMessageData();
		CheckCompression();
		CheckCompressionLimit();
		CheckUncompressedFallback();
		CheckFraming();
		CheckLengths();
		await CheckRpcAsync();
		await CheckCancellationAsync();
		await CheckSessionsAsync();
	}

	/// <summary>
	/// 验证响应和推送编号重复时能同时指出两种类型，之后恢复正式协议。
	/// </summary>
	private static void CheckRegistration()
	{
		try
		{
			MessageProtoHelper.Init(typeof(NetworkTests).Assembly);
			throw new InvalidOperationException("协议注册未报告重复编号");
		}
		catch (Exception exception) when (exception.Message.Contains(nameof(DuplicateNotice)) && exception.Message.Contains(nameof(DuplicateResponse)))
		{
			// 只允许包含双方类型的重复登记诊断通过。
		}
		finally
		{
			MessageProtoHelper.Init(typeof(ReqHeartBeat).Assembly);
		}
	}

	/// <summary>
	/// 取出附加数据副本后删除原键，副本不受影响，重复删除返回失败。
	/// </summary>
	private static void CheckMessageData()
	{
		const string KEY = "测试来源";
		var request = new ReqHeartBeat { UniqueId = 456, Timestamp = 123456789 };
		var inner = (InnerNetworkMessage)InnerNetworkMessage.Create(request, new MessageObjectHeader());
		var outer = (OuterNetworkMessage)OuterNetworkMessage.Create(request, new MessageObjectHeader());
		inner.SetData(KEY, 1);
		outer.SetData(KEY, 2);
		var innerCopy = inner.GetData();
		var outerCopy = outer.GetData();

		Require(inner.RemoveData(KEY) && !inner.RemoveData(KEY) && (int)innerCopy[KEY] == 1, "内部消息附加数据未独立复制");
		Require(outer.RemoveData(KEY) && !outer.RemoveData(KEY) && (int)outerCopy[KEY] == 2, "外部消息附加数据未独立复制");
		Require(inner.ToFormatMessageString().Contains(nameof(InnerNetworkMessage)), "内部消息日志丢失封装类型");
		Require(outer.ToFormatMessageString().Contains(nameof(ReqHeartBeat)), "外部消息日志丢失业务类型");
	}

	/// <summary>
	/// 使用客户端同款压缩库独立解码服务端输出，再反向写入服务端解码。
	/// </summary>
	private static void CheckCompression()
	{
		foreach (var length in new[] { 512, 513, 65536 })
		{
			var bytes = new byte[length];
			new Random(length).NextBytes(bytes);
			using var source = new MemoryStream(CompressionHelper.Compress(bytes));
			using var decoder = new InflaterInputStream(source);
			using var restored = new MemoryStream();
			decoder.CopyTo(restored);
			Require(bytes.AsSpan().SequenceEqual(restored.ToArray()), $"客户端解压失败，长度 {length}");

			using var destination = new MemoryStream();
			using (var encoder = new DeflaterOutputStream(destination))
			{
				encoder.Write(bytes, 0, length);
			}
			Require(bytes.AsSpan().SequenceEqual(CompressionHelper.Decompress(destination.ToArray())), $"服务端解压失败，长度 {length}");
		}
	}

	/// <summary>
	/// 确认压缩率不会改变原始消息体的大小限制，通用解压工具仍可处理更大的内容。
	/// </summary>
	private static void CheckCompressionLimit()
	{
		var encoder = MessageHelper.EncoderHandler;
		const int LIMIT = MessageObjectPipelineFilter.MAX_BODY_LENGTH;
		// 此处字符串按单字节编码，协议字段标记和长度前缀合计占四字节。
		var request = new ReqUserLogin { UserName = new string('x', LIMIT - 4) };
		var frame = encoder.Handler(request);
		var decoded = (OuterNetworkMessage)MessageHelper.DecoderHandler.Handler(frame);
		Require(frame[5] == 1 && decoded.MessageData.Length == LIMIT, "恰好达到上限的压缩帧未能正常往返");

		request.UserName += "x";
		try
		{
			encoder.Handler(request);
			throw new InvalidOperationException("压缩前超过正文上限一字节的消息仍然发出");
		}
		catch (InvalidDataException)
		{
			// 发送端必须在压缩前拒绝超限的正文。
		}

		var compressed = CompressionHelper.Compress(new byte[LIMIT + 1]);
		Require(CompressionHelper.Decompress(compressed).Length == LIMIT + 1, "通用解压被错误地套用了网络上限");
		try
		{
			new DefaultMessageDecompressHandler().Handler(compressed);
			throw new InvalidOperationException("网络解压接受了超出正文上限一字节的消息");
		}
		catch (InvalidDataException)
		{
			// 接收端遇到第一个超限字节即停止解压。
		}
	}

	/// <summary>
	/// 难以压缩的正文若恰好达到上限，应保留原始数据和未压缩标记。
	/// </summary>
	private static void CheckUncompressedFallback()
	{
		var body = new byte[MessageObjectPipelineFilter.MAX_BODY_LENGTH];
		new Random(42).NextBytes(body);
		Require(CompressionHelper.Compress(body).Length > body.Length, "测试输入未覆盖压缩后变大的情况");

		var header = new MessageObjectHeader { MessageId = MessageProtoHelper.GetMessageIdByType(typeof(ReqBagInfo)) };
		var message = InnerNetworkMessage.Create(header, body, typeof(ReqBagInfo));
		var encoder = new DefaultMessageEncoderHandler();
		encoder.SetCompressionHandler(new DefaultMessageCompressHandler());
		var frame = encoder.Handler((IInnerNetworkMessage)message);
		var decoder = new DefaultMessageDecoderHandler();
		decoder.SetDecompressionHandler(new DefaultMessageDecompressHandler());
		var decoded = (OuterNetworkMessage)decoder.Handler(frame);
		Require(decoded.Header.ZipFlag == 0 && body.AsSpan().SequenceEqual(decoded.MessageData), "压缩变大时未正确回退原始正文");
	}

	/// <summary>
	/// 遍历头、体各拆分点，验证不完整帧不前移，两个粘在一起的包各自只消费一次。
	/// </summary>
	private static void CheckFraming()
	{
		var filter = new MessageObjectPipelineFilter();
		var encoder = MessageHelper.EncoderHandler;
		var first = encoder.Handler(new ReqHeartBeat { UniqueId = 17, Timestamp = 123456 });
		var second = encoder.Handler(new ReqBagInfo { UniqueId = 22 });
		var joined = new byte[first.Length + second.Length];
		first.CopyTo(joined, 0);
		second.CopyTo(joined, first.Length);
		for (var split = 1; split < first.Length; split++)
		{
			var prefix = new SequenceReader<byte>(new ReadOnlySequence<byte>(first, 0, split));
			Require(filter.Filter(ref prefix) == null && prefix.Consumed == 0, $"分片提前消费了 {split} 字节");

			var head = new Segment(joined.AsMemory(0, split));
			var tail = head.Append(joined.AsMemory(split));
			var reader = new SequenceReader<byte>(new ReadOnlySequence<byte>(head, 0, tail, tail.Memory.Length));
			var heartbeat = (OuterNetworkMessage)filter.Filter(ref reader);
			Require(heartbeat.DeserializeMessageObject() is ReqHeartBeat { UniqueId: 17, Timestamp: 123456 }, "分片心跳还原失败");
			var bag = (OuterNetworkMessage)filter.Filter(ref reader);
			Require(reader.End && bag.DeserializeMessageObject() is ReqBagInfo { UniqueId: 22 }, "粘包的空消息丢失");
		}
		foreach (var length in new[] { 0, 13, MessageObjectPipelineFilter.MAX_FRAME_LENGTH + 1 })
			CheckRejectedLength(filter, length);
	}

	/// <summary>
	/// 缺失合法帧头或超过包体上限时，读取器无法从流中确定下一帧，应立即报错。
	/// </summary>
	/// <param name="filter">与正常分片相同的过滤器。</param>
	/// <param name="length">长度字段声明的帧大小。</param>
	private static void CheckRejectedLength(MessageObjectPipelineFilter filter, int length)
	{
		var header = new byte[4];
		BinaryPrimitives.WriteInt32BigEndian(header, length);
		var reader = new SequenceReader<byte>(new ReadOnlySequence<byte>(header));
		try
		{
			filter.Filter(ref reader);
			throw new InvalidOperationException($"未拒绝错误帧长度 {length}");
		}
		catch (InvalidDataException)
		{
			Require(reader.Consumed == 0, "拒绝非法帧时消费了后续数据");
		}
	}

	/// <summary>
	/// 用实际消息验证压缩阈值、原 16 位边界和一兆字节包体的包含关系。
	/// </summary>
	private static void CheckLengths()
	{
		foreach (var size in new[] { 512, 513 })
		{
			var request = new ReqUserLogin { UserName = new string('x', size - 3) };
			var frame = MessageHelper.EncoderHandler.Handler(request);
			var decoded = (OuterNetworkMessage)MessageHelper.DecoderHandler.Handler(frame);
			Require(decoded.MessageData.Length == size && frame[5] == (size > 512 ? 1 : 0), $"压缩阈值不符 {size}");
			Require(decoded.DeserializeMessageObject() is ReqUserLogin login && login.UserName == request.UserName, "登录消息往返失败");
		}

		var encoder = new ClientMessageEncoderHandler();
		foreach (var size in new[] { 65535, 65536, MessageObjectPipelineFilter.MAX_FRAME_LENGTH })
		{
			var request = new ReqUserLogin { UserName = new string('x', size - encoder.PackageHeaderLength - 4) };
			var frame = encoder.Handler(request);
			Require(frame.Length == size && BinaryPrimitives.ReadInt32BigEndian(frame) == size, $"帧长度被截断 {size}");
			var decoded = (OuterNetworkMessage)MessageHelper.DecoderHandler.Handler(frame);
			Require(decoded.DeserializeMessageObject() is ReqUserLogin login && login.UserName == request.UserName, $"大帧还原失败 {size}");

			if (size == MessageObjectPipelineFilter.MAX_FRAME_LENGTH) continue;
			var inner = new DefaultMessageEncoderHandler().Handler(request);
			Require(BinaryPrimitives.ReadInt32BigEndian(inner) == inner.Length, "内部帧总长被截断");
		}

		try
		{
			encoder.Handler(new ReqUserLogin { UserName = new string('x', MessageObjectPipelineFilter.MAX_FRAME_LENGTH) });
			throw new InvalidOperationException("编码端接受了超出上限的帧");
		}
		catch (InvalidDataException)
		{
			// 编码端和解码端对超限帧的处理一致。
		}
	}

	/// <summary>
	/// 保持一个请求在途、另一个排队，验证重复 ID 和停止均不留下等待者。
	/// </summary>
	/// <returns>重复请求的结果已检查，停止后无需等待计时器或垃圾回收。</returns>
	private static async ValueTask CheckRpcAsync()
	{
		using var session = new RpcSession();
		var sent = session.Call(new ReqBagInfo { UniqueId = 1 });
		session.Handler();
		var queued = session.Call(new ReqBagInfo { UniqueId = 2 });
		var duplicate = session.Call(new ReqBagInfo { UniqueId = 1 });
		Require(duplicate.IsCompleted && !(await duplicate).IsSuccess, "重复编号未及时返回失败");
		session.Stop();
		Require(sent.IsCanceled && queued.IsCanceled, "停止后仍有等待中的请求");
		Require(session.Call(new ReqBagInfo()).IsCanceled, "停止后继续接受请求");
	}

	/// <summary>
	/// 以阻塞的发送模拟在途消息，检查业务取消和连接关闭都能打断等待。
	/// </summary>
	/// <returns>两次写入均以取消结束时完成。</returns>
	private static async ValueTask CheckCancellationAsync()
	{
		using var caller = new CancellationTokenSource();
		var transport = new TestTransport("cancel") { Block = true };
		var channel = CreateChannel(transport);
		var pending = channel.WriteAsync(new ReqBagInfo(), caller.Token);
		caller.Cancel();
		await ExpectCanceledAsync(pending);
		pending = channel.WriteAsync(new ReqBagInfo(), channel.ClosedToken);
		await channel.CloseAsync();
		await ExpectCanceledAsync(pending);
		Require(transport.CloseCount == 1, "连接关闭未传递到底层");
	}

	/// <summary>
	/// 校验取消不会被发送层吞为成功。
	/// </summary>
	/// <param name="pending">待观察的发送结果。</param>
	/// <returns>确认收到取消信号后完成。</returns>
	private static async ValueTask ExpectCanceledAsync(ValueTask pending)
	{
		try
		{
			await pending;
			throw new InvalidOperationException("已取消的发送被当作成功");
		}
		catch (OperationCanceledException)
		{
			// 发送的等待者已收到取消信号。
		}
	}

	/// <summary>
	/// 在同一组连接上验证容量、首次登录、同连接重登、换端和旧连接迟到的断开回调。
	/// </summary>
	/// <returns>所有测试连接关闭时完成。</returns>
	private static async ValueTask CheckSessionsAsync()
	{
		var first = new TestTransport("first");
		var second = new TestTransport("second");
		var original = CreateChannel(first);
		var replacement = CreateChannel(second);
		try
		{
			Require(SessionManager.TryAdd(new Session("first", original), 2), "首个连接未登记");
			Require(!SessionManager.TryAdd(new Session("second", replacement), 1), "已达容量仍接受连接");
			Require(SessionManager.TryAdd(new Session("second", replacement), 2), "第二个连接未登记");
			Require(SessionManager.Count() == 0 && SessionManager.GetPageList(10, 0).Count == 0, "未登录连接计入玩家");
			Require(await SessionManager.UpdateSessionAsync(original, 42, "a", original.ClosedToken), "首次登录失败");
			Require(await SessionManager.UpdateSessionAsync(original, 42, "a", original.ClosedToken), "同设备重复登录失败");
			Require(first.CloseCount == 0, "重复登录关闭了自身");
			Require(await SessionManager.UpdateSessionAsync(replacement, 42, "b", replacement.ClosedToken), "换端失败");
			SessionManager.Disconnected(first);
			Require(first.CloseCount == 1 && SessionManager.GetChannel("first") == null, "旧连接仍可处理业务");
			Require(SessionManager.Count() == 1 && SessionManager.GetPageList(1, 0)[0].Id == "second", "在线人数与分页不符");
			Require(SessionManager.GetByRoleId(42)?.WorkChannel == replacement, "旧连接断开清除了新会话");
			await SessionManager.KickOffLineByUserIdAsync(42);
			Require(second.CloseCount == 1 && SessionManager.Count() == 0, "踢下线未关闭连接或未移除角色索引");
		}
		finally
		{
			await SessionManager.RemoveAllAsync();
		}
	}

	/// <summary>
	/// 创建真实发送通道，仅用内存会话代替底层连接。
	/// </summary>
	/// <param name="transport">模拟的游戏会话。</param>
	/// <returns>带独立超时设置的默认通道。</returns>
	private static DefaultNetWorkChannel CreateChannel(TestTransport transport) =>
		new(transport, new AppSetting { NetWorkSendTimeOutSeconds = 5 });

	/// <summary>
	/// 将首个不符合预期的行为报告给测试宿主。
	/// </summary>
	/// <param name="condition">当前用例的通过条件。</param>
	/// <param name="message">断言失败的中文说明。</param>
	private static void Require(bool condition, string message)
	{
		if (!condition) throw new InvalidOperationException(message);
	}

	/// <summary>
	/// 模拟只依赖调用方取消信号的底层发送，不创建真实端口。
	/// </summary>
	private sealed class TestTransport : AppSession, IGameAppSession
	{
		/// <summary>
		/// 供会话表区分不同的模拟连接。
		/// </summary>
		private readonly string m_id;

		/// <summary>
		/// 创建带固定会话号的测试连接。
		/// </summary>
		/// <param name="id">本次测试中的唯一连接名称。</param>
		internal TestTransport(string id) => m_id = id;

		/// <summary>
		/// 启用后模拟仍在发送中的消息。
		/// </summary>
		internal bool Block { get; init; }

		/// <summary>
		/// 记录底层连接实际收到的关闭次数。
		/// </summary>
		internal int CloseCount { get; private set; }

		/// <summary>
		/// 供默认频道识别当前连接。
		/// </summary>
		string IGameAppSession.SessionID => m_id;

		/// <summary>
		/// 执行关闭前处于已连接状态。
		/// </summary>
		bool IGameAppSession.IsConnected => CloseCount == 0;

		/// <summary>
		/// 模拟底层传输等待发送完成或取消。
		/// </summary>
		/// <param name="data">已编码的数据帧。</param>
		/// <param name="cancellationToken">业务、连接、应用停止和超时组合后的令牌。</param>
		/// <returns>立即完成，或等令牌取消后抛出取消异常。</returns>
		public override async ValueTask SendAsync(byte[] data, CancellationToken cancellationToken)
		{
			if (!Block) return;
			using var signal = new SemaphoreSlim(0);
			await signal.WaitAsync(cancellationToken);
		}

		/// <summary>
		/// 在内存里记录物理断开调用。
		/// </summary>
		/// <param name="reason">服务器关闭原因。</param>
		/// <returns>计数完成即返回。</returns>
		public override ValueTask CloseAsync(CloseReason reason)
		{
			CloseCount++;
			return ValueTask.CompletedTask;
		}
	}

	/// <summary>
	/// 让输入缓冲区由多个独立的内存段组成，覆盖跨段读取。
	/// </summary>
	private sealed class Segment : ReadOnlySequenceSegment<byte>
	{
		/// <summary>
		/// 保存当前内存段的数据。
		/// </summary>
		/// <param name="memory">帧的部分内容。</param>
		internal Segment(ReadOnlyMemory<byte> memory) => Memory = memory;

		/// <summary>
		/// 将下一段挂到当前段的末尾。
		/// </summary>
		/// <param name="memory">剩余的帧内容。</param>
		/// <returns>供只读序列构造函数使用的尾段。</returns>
		internal Segment Append(ReadOnlyMemory<byte> memory)
		{
			var tail = new Segment(memory) { RunningIndex = RunningIndex + Memory.Length };
			Next = tail;
			return tail;
		}
	}

	/// <summary>
	/// 使用与响应相同的测试协议号模拟重复推送。
	/// </summary>
	[MessageId(100001)]
	private sealed class DuplicateNotice : FuFramework.NetWork.Messages.MessageObject, INotifyMessage { }

	/// <summary>
	/// 与测试推送共享编号，确保重复检查不依赖请求索引。
	/// </summary>
	[MessageId(100001)]
	private sealed class DuplicateResponse : FuFramework.NetWork.Messages.MessageObject, IResponseMessage
	{
		/// <summary>
		/// 实现测试响应所需的业务错误码。
		/// </summary>
		public int ErrorCode { get; set; }
	}
}
