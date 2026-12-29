using System.Security.Cryptography;

namespace FuFramework.Gateway;

/// <summary>
/// 将凭证绑定到签发时的完整路由。变更区服目标后不能复用。
/// </summary>
internal sealed record Grant(Zone Zone, long Subject, long Expires);

/// <summary>
/// 有界短期会话和一次性票据，分别用于账号与角色，不能交换使用。
/// </summary>
internal sealed class Credentials
{
	/// <summary>
	/// 每种凭证的登记、过期和兑换必须原子进行。
	/// </summary>
	private readonly object m_gate = new();

	/// <summary>
	/// 按令牌索引账号凭证。
	/// </summary>
	private readonly Dictionary<string, Grant> m_sessions = new(StringComparer.Ordinal);

	/// <summary>
	/// 按令牌索引一次性角色票据。
	/// </summary>
	private readonly Dictionary<string, Grant> m_tickets = new(StringComparer.Ordinal);

	/// <summary>
	/// 登录会话用于列表、建角和申请新票据。
	/// </summary>
	/// <param name="zone">区服快照。</param>
	/// <param name="account">已验证的账号。</param>
	/// <returns>短期会话凭证。</returns>
	internal string Login(Zone zone, long account) =>
		Issue(m_sessions, zone, account, TimeSpan.FromMinutes(Limits.ACCESS_MINUTES));

	/// <summary>
	/// 通过 Game 核验角色归属后调用。
	/// </summary>
	/// <param name="zone">区服快照。</param>
	/// <param name="role">已核验的角色。</param>
	/// <returns>一次性入场票据。</returns>
	internal string Ticket(Zone zone, long role) =>
		Issue(m_tickets, zone, role, TimeSpan.FromSeconds(Limits.TICKET_SECONDS));

	/// <summary>
	/// 设置明确上限，避免登录风暴产生无界状态。
	/// </summary>
	/// <param name="entries">指定类型的凭证集。</param>
	/// <param name="zone">区服快照。</param>
	/// <param name="id">账号或角色编号。</param>
	/// <param name="ttl">有效期。</param>
	/// <returns>新凭证。</returns>
	private string Issue(Dictionary<string, Grant> entries, Zone zone, long id, TimeSpan ttl)
	{
		var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(Limits.KEY_BYTES));
		lock (m_gate)
		{
			if (entries.Count >= Limits.MAX_KEYS) throw new BadHttpRequestException("凭证已达容量", 503);
			entries.Add(key, new Grant(zone, id, Environment.TickCount64 + (long)ttl.TotalMilliseconds));
		}
		return key;
	}

	/// <summary>
	/// HTTP 请求必须使用经过口令验证的账号，不能仅凭客户端上传的账号。
	/// </summary>
	/// <param name="zone">预期区服。</param>
	/// <param name="key">会话凭证。</param>
	/// <returns>已认证的账号编号。</returns>
	internal long Account(Zone zone, string? key)
	{
		lock (m_gate)
		{
			if (string.IsNullOrEmpty(key) || !m_sessions.TryGetValue(key, out var grant) ||
			    !SameRoute(grant.Zone, zone) || grant.Expires <= Environment.TickCount64)
				throw new BadHttpRequestException("登录会话无效", 401);
			return grant.Subject;
		}
	}

	/// <summary>
	/// 同一票据即使并发连接，也至多建立一条游戏连接。
	/// </summary>
	/// <param name="role">当前请求的角色。</param>
	/// <param name="key">一次性票据。</param>
	/// <param name="current">最新目录快照。</param>
	/// <returns>票据绑定的游戏服。</returns>
	internal Zone Redeem(long role, string key, Snapshot current)
	{
		lock (m_gate)
		{
			if (!m_tickets.Remove(key, out var grant) || grant.Subject != role ||
			    grant.Expires <= Environment.TickCount64 ||
			    !current.Active.TryGetValue(grant.Zone.Id, out var zone) || !SameRoute(grant.Zone, zone))
				throw new InvalidDataException();
			return zone;
		}
	}

	/// <summary>
	/// 周期性回收过期凭证。
	/// </summary>
	internal void Sweep()
	{
		lock (m_gate)
		{
			RemoveExpired(m_sessions);
			RemoveExpired(m_tickets);
		}
	}

	/// <summary>换表不会改变连接目标，允许在线玩家用原会话重新领票。</summary>
	/// <param name="issued">签发时的区服。</param>
	/// <param name="current">当前路由。</param>
	/// <returns>除客户端配置外的路由字段是否一致。</returns>
	private static bool SameRoute(Zone issued, Zone current) =>
		issued == current || issued with { ClientConfig = current.ClientConfig } == current;

	/// <summary>
	/// .NET 8 的字典允许在枚举期间移除当前项，避免建立中间列表。
	/// </summary>
	/// <param name="entries">待清理的凭证集。</param>
	private static void RemoveExpired(Dictionary<string, Grant> entries)
	{
		long now = Environment.TickCount64;
		foreach (var (key, grant) in entries)
		{
			if (grant.Expires <= now) entries.Remove(key);
		}
	}
}
