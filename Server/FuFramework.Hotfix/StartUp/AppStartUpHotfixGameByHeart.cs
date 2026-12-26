// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.StartUp;

/// <summary>
/// 为当前连接单独构造心跳回包，防止并发连接互相覆盖消息编号。
/// </summary>
internal partial class AppStartUpHotfixGame
{
	/// <summary>
	/// 收到心跳后更新活跃时间，原样回传请求编号和当前服务器时间。
	/// </summary>
	/// <param name="channel">收到心跳的连接。</param>
	/// <param name="message">已解码的心跳请求。</param>
	/// <param name="cancellationToken">本次连接关闭时取消发送。</param>
	/// <returns>回包写入完成的任务，非心跳消息直接返回。</returns>
	private static ValueTask ReplyHeartBeatAsync(INetWorkChannel channel, MessageObject message, CancellationToken cancellationToken)
	{
		if (message is not ReqHeartBeat request)
			return ValueTask.CompletedTask;

		channel.UpdateReceiveMessageTime();
		var response = new NotifyHeartBeat
		{
			Timestamp = TimeHelper.UnixTimeMilliseconds(),
			UniqueId = request.UniqueId
		};
		return channel.WriteAsync(response, cancellationToken);
	}
}
