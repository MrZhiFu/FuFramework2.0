using System.Text.Json;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 追加式审计，网页只展示对该用户可见的最近操作。
/// </summary>
internal sealed class Audit
{
	/// <summary>
	/// 审计日志文件。
	/// </summary>
	private readonly string m_file;

	/// <summary>
	/// 内存展示窗口。
	/// </summary>
	private readonly LinkedList<JsonObject> m_recent = new();

	/// <summary>
	/// 从上一次运行恢复审计视图。
	/// </summary>
	/// <param name="root">私有数据目录。</param>
	internal Audit(string root)
	{
		m_file = Path.Combine(root, "audit.jsonl");
		if (!File.Exists(m_file)) return;
		// 断电可截断最后一行。保留原始字节并补分隔符，避免下一次提交继续拼到损坏记录。
		using (var file = File.Open(m_file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
		{
			if (file.Length == 0) return;
			file.Seek(-1, SeekOrigin.End);
			if (file.ReadByte() != '\n') file.WriteByte((byte)'\n');
		}
		foreach (var line in File.ReadLines(m_file))
		{
			try
			{
				if (JsonNode.Parse(line) is not JsonObject row) throw new JsonException();
				Remember(row);
			}
			catch (JsonException)
			{
				Remember(new JsonObject
				{
					["at"] = DateTimeOffset.UtcNow.ToString("O"), ["user"] = "", ["envId"] = "",
					["action"] = "审计记录不完整", ["result"] = "failed"
				});
			}
		}
	}

	/// <summary>
	/// 只保留有界的一页记录。
	/// </summary>
	/// <param name="entry">新记录。</param>
	private void Remember(JsonObject entry)
	{
		m_recent.AddFirst(entry);
		if (m_recent.Count > Limits.HISTORY_COUNT) m_recent.RemoveLast();
	}

	/// <summary>
	/// 审计只写固定字段，禁止原始请求、凭证和敏感数据进入记录。
	/// </summary>
	/// <param name="user">认证账户。</param>
	/// <param name="id">环境编号。</param>
	/// <param name="action">动作名。</param>
	/// <param name="result">处理结果。</param>
	/// <param name="body">提取合法工单号和角色编号。</param>
	internal void Add(Account user, string id, string action, string result, JsonObject body)
	{
		var entry = new JsonObject
		{
			["at"] = DateTimeOffset.UtcNow.ToString("O"), ["user"] = user.Name, ["envId"] = id,
			["action"] = action, ["result"] = result
		};
		if (action.StartsWith("account.", StringComparison.Ordinal)) entry["account"] = body["account"]?.ToString();
		if (action is "prepare" or "build" && body["commit"]?.ToString() is { Length: 40 } sha &&
		    sha.AsSpan().IndexOfAnyExcept("0123456789abcdef") < 0) entry["commit"] = sha;
		if (action is "config" && Guid.TryParseExact(body["id"]?.ToString(), "N", out var configId))
			entry["config"] = configId.ToString("N");
		if (action is "player" or "kick")
		{
			if (long.TryParse(body["roleId"]?.ToString(), out var role)) entry["roleId"] = role.ToString();
			var ticket = body["operationId"]?.ToString();
			if (ticket is { Length: > 0 and <= Limits.NAME_LIMIT } && ticket.AsSpan().IndexOfAnyExcept("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_-") < 0)
				entry["operationId"] = ticket;
		}
		File.AppendAllText(m_file, entry.ToJsonString() + Environment.NewLine);
		Remember(entry);
	}

	/// <summary>
	/// 共享环境中的审计记录仅向当事人及环境负责人展示。
	/// </summary>
	/// <param name="user">访问身份。</param>
	/// <param name="registry">当前环境权限。</param>
	/// <returns>按时间倒序的审计。</returns>
	internal JsonArray List(Account user, Registry registry)
	{
		var list = new JsonArray();
		foreach (var row in m_recent)
		{
			if (user.Admin || row["user"]?.ToString() == user.Name ||
			    (registry.Games.TryGetValue(row["envId"]?.ToString() ?? "", out var game) && game.Owns(user)))
				list.Add(row.DeepClone());
		}
		return list;
	}
}
