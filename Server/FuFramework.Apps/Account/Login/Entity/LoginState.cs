// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Account.Login.Entity;

/// <summary>
/// 账号登录信息，凭据不参与接口或日志的 JSON 序列化。
/// </summary>
public class LoginState : CacheState
{
	/// <summary>
	/// 昵称。
	/// </summary>
	public string NickName { get; set; }

	/// <summary>
	/// 唯一登录名。
	/// </summary>
	public string UserName { get; set; }

	/// <summary>
	/// 旧版凭据，仅在首次正确登录时读取，升级后移除字段。
	/// </summary>
	[BsonIgnoreIfNull]
	[JsonIgnore]
	public string Password { get; set; }

	/// <summary>
	/// 由身份验证库生成的带随机盐及版本的口令摘要。
	/// </summary>
	[BsonIgnoreIfNull]
	[JsonIgnore]
	public string PasswordHash { get; set; }

	/// <summary>
	/// 保留旧版本增加的账号字段，口令迁移不能丢失这些数据。
	/// </summary>
	[BsonExtraElements]
	[JsonIgnore]
	public BsonDocument ExtraFields { get; set; }

	/// <summary>
	/// 用户状态。
	/// </summary>
	public int State { get; set; }

	/// <summary>
	/// 用户等级。
	/// </summary>
	public uint Level { get; set; }

	/// <summary>
	/// 旧版重连标记，保留存量文档字段名。
	/// </summary>
	public bool isReconnect { get; set; }

	/// <summary>
	/// 旧版服务器编号。
	/// </summary>
	public int serverId { get; set; }

	/// <summary>
	/// 旧版账号关联编号。
	/// </summary>
	public int uniId { get; set; }

	/// <summary>
	/// 旧版登录平台类型。
	/// </summary>
	public int sdkType { get; set; }

	/// <summary>
	/// 旧版登录渠道。
	/// </summary>
	public string sdkChannel { get; set; }
}
