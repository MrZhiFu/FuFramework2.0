using System.Threading;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Common.Session;

/// <summary>
/// 保存一个连接的身份、创建时间和成功登录后绑定的角色。
/// </summary>
public sealed class Session
{
	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="sessionId">连接会话ID</param>
	/// <param name="netWorkChannel">网络渠道对象</param>
	public Session(string sessionId, INetWorkChannel netWorkChannel)
	{
		WorkChannel = netWorkChannel;
		Id = sessionId;
		CreateTime = DateTime.Now;
	}

	/// <summary>
	/// 全局会话ID
	/// </summary>
	public string Id { get; }

	/// <summary>
	/// 角色ID
	/// </summary>
	public long RoleId { get; private set; }

	/// <summary>
	/// 连接时间
	/// </summary>
	public DateTime CreateTime { get; }

	/// <summary>
	/// 连接上下文
	/// </summary>
	[JsonIgnore]
	public INetWorkChannel WorkChannel { get; }

	/// <summary>
	/// 保存登录方提交的会话标记，重复登录依据连接实例判断。
	/// </summary>
	public string Sign { get; private set; }

	/// <summary>
	/// 角色加载成功后由会话表写入绑定编号。
	/// </summary>
	/// <param name="roleId">本次登录的角色编号。</param>
	internal void SetRoleId(long roleId)
	{
		RoleId = roleId;
	}

	/// <summary>
	/// 设置签名
	/// </summary>
	/// <param name="sign">签名</param>
	internal void SetSign(string sign)
	{
		Sign = sign;
	}

	/// <summary>
	/// 会话断开时取消关联的业务发送，不参与在线列表序列化。
	/// </summary>
	[JsonIgnore]
	public CancellationToken ClosedToken => WorkChannel.ClosedToken;

	/// <summary>
	/// 使用此会话的连接写入游戏消息。
	/// </summary>
	/// <param name="messageObject">需要发送的消息。</param>
	/// <param name="cancellationToken">触发本次写入的业务令牌。</param>
	/// <param name="errorCode">响应未指定错误码时使用的补充值。</param>
	/// <returns>底层发送结果，失败和取消均传回调用方。</returns>
	public ValueTask WriteAsync(MessageObject messageObject, CancellationToken cancellationToken, int errorCode = 0)
	{
		return WorkChannel.WriteAsync(messageObject, cancellationToken, errorCode);
	}
}
