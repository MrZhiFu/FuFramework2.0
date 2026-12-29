using System.Net.Http.Headers;
using System.Text.Json;

namespace FuFramework.Gateway;

/// <summary>
/// 配置与健康检查结果同批发布，单个请求只读取一个版本。
/// </summary>
internal sealed record Snapshot(Settings Config, Dictionary<int, Zone> Active)
{
	/// <summary>
	/// 按排序值和区号返回全部区服，探活失败的开放区标记为离线。
	/// </summary>
	/// <returns>客户端可用的网关地址列表。</returns>
	internal DirectoryReply PublicDirectory()
	{
		var zones = new List<PublicZone>(Config.Zones.Length);
		foreach (var z in Config.Zones)
		{
			var status = z.Status == Limits.OPEN && !Active.ContainsKey(z.Id) ? Limits.OFFLINE : z.Status;
			zones.Add(new PublicZone(z.Id, z.Name, status, $"{Config.HttpUrl.TrimEnd('/')}/zones/{z.Id}",
				Config.SocketUrl, Config.WsUrl, z.IsDefault, z.Sort, z.ClientConfig));
		}
		zones.Sort(static (a, b) => a.Sort == b.Sort ? a.Id.CompareTo(b.Id) : a.Sort.CompareTo(b.Sort));
		return new DirectoryReply(zones);
	}

	/// <summary>
	/// 单个入口配置只接受唯一目标，避免将两个区的玩家混入同一进程。
	/// </summary>
	/// <param name="path">配置绝对路径。</param>
	/// <returns>通过完整校验的配置。</returns>
	internal static Settings Load(string path)
	{
		// Windows 上读取旧快照期间也允许管理端原子替换配置文件。
		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
		var settings = JsonSerializer.Deserialize(stream, GatewayJson.Default.Settings)
			?? throw new InvalidDataException();
		Validate(settings.HttpUrl, "http", "https");
		Validate(settings.SocketUrl, "tcp");
		Validate(settings.WsUrl, "ws", "wss");

		if (settings.Zones == null) throw new InvalidDataException();
		var ids = new HashSet<int>();
		var api = new HashSet<string>();
		var tcp = new HashSet<string>();
		foreach (var z in settings.Zones)
		{
			if (z?.ClientConfig is { } hash && (hash.Length != 64 || hash.AsSpan().IndexOfAnyExcept("0123456789abcdef") >= 0))
				throw new InvalidDataException("客户端配置摘要无效。");
			if (z == null || z.Id <= 0 || string.IsNullOrWhiteSpace(z.Name) ||
			    z.Status is not (Limits.OPEN or Limits.MAINTENANCE or Limits.OFFLINE) ||
			    !ids.Add(z.Id) || !api.Add(Validate(z.HttpUrl, "http", "https").Authority) ||
			    !tcp.Add(Validate(z.SocketUrl, "tcp").Authority))
				throw new InvalidDataException("区服状态或路由无效，ID、Game HTTP 与 TCP 端点必须唯一。");
		}
		return settings;
	}

	/// <summary>
	/// 地址必须为绝对 URI，禁止嵌入用户信息或查询参数。
	/// </summary>
	/// <param name="url">目标地址。</param>
	/// <param name="scheme">允许的主协议。</param>
	/// <param name="alternate">可选的其他协议。</param>
	/// <returns>解析后的地址。</returns>
	private static Uri Validate(string url, string scheme, string? alternate = null)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Port <= 0 ||
		    uri.Scheme != scheme && uri.Scheme != alternate || uri.UserInfo.Length > 0 ||
		    uri.Query.Length > 0 || uri.Fragment.Length > 0)
			throw new InvalidDataException("网关配置包含无效端点。");
		return uri;
	}
}

/// <summary>
/// 每个 Game 由网关定期探活，离线节点停止接收新连接。
/// </summary>
internal sealed class DirectoryState(string path, HttpClient http)
{
	/// <summary>
	/// 已经验证过的最近一次快照。启动后探活前按离线处理。
	/// </summary>
	private volatile Snapshot m_current = new(Snapshot.Load(path), new());

	/// <summary>
	/// 读取期间保持不变。
	/// </summary>
	internal Snapshot Current => m_current;

	/// <summary>
	/// 每轮只发布完整配置，损坏的文件不会局部替换上次的有效路由。
	/// </summary>
	/// <param name="credentials">需要同步清理的会话。</param>
	/// <param name="logger">宿主日志服务。</param>
	/// <param name="token">宿主停止信号。</param>
	/// <returns>后台轮询退出。</returns>
	internal async ValueTask PollAsync(Credentials credentials, ILogger logger, CancellationToken token)
	{
		using var clock = new PeriodicTimer(TimeSpan.FromSeconds(Limits.PROBE_SECONDS));
		try
		{
			do
			{
				try
				{
					var settings = Snapshot.Load(path);
					var pending = new List<ValueTask<Zone?>>();
					foreach (var z in settings.Zones)
					{
						if (z.Status == Limits.OPEN) pending.Add(ProbeAsync(z, token));
					}
					var active = new Dictionary<int, Zone>();
					foreach (var probe in pending)
					{
						if (await probe is { } z) active.Add(z.Id, z);
					}
					m_current = new Snapshot(settings, active);
				}
				catch (Exception e) when (e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
				{
					logger.LogWarning("网关路由重载异常，暂停新入场，错误类型 {Type}", e.GetType().Name);
					m_current = new Snapshot(m_current.Config, new());
				}
				credentials.Sweep();
			} while (await clock.WaitForNextTickAsync(token));
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			// 宿主正在关闭。
		}
	}

	/// <summary>
	/// 账号 0 的列表查询由 Game 直接返回空列表，不创建账号或访问管理接口。
	/// </summary>
	/// <param name="zone">待探活的目标。</param>
	/// <param name="token">宿主停止信号。</param>
	/// <returns>在线时返回区服，否则为空。</returns>
	private async ValueTask<Zone?> ProbeAsync(Zone zone, CancellationToken token)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(TimeSpan.FromSeconds(Limits.PROBE_SECONDS));
		try
		{
			await RequestAsync(zone, Limits.LIST_ENDPOINT, Wire.Envelope(Limits.LIST, 1, Wire.Identity(0)), Limits.LIST, timeout.Token);
			return zone;
		}
		catch (Exception e) when (e is HttpRequestException or OperationCanceledException or InvalidDataException or IOException)
		{
			return null;
		}
	}

	/// <summary>
	/// 转发原协议，绝不复制玩家的请求头、Cookie 或任意 URL。
	/// </summary>
	/// <param name="zone">已授权的游戏服。</param>
	/// <param name="endpoint">固定接口名。</param>
	/// <param name="bytes">原请求信封。</param>
	/// <param name="requestId">请求协议号。</param>
	/// <param name="token">请求取消信号。</param>
	/// <returns>已核对序号的响应体。</returns>
	internal async ValueTask<byte[]> RequestAsync(Zone zone, string endpoint, byte[] bytes, int requestId, CancellationToken token)
	{
		using var content = new ByteArrayContent(bytes);
		content.Headers.ContentType = new MediaTypeHeaderValue(Limits.PROTO_TYPE);
		using var response = await http.PostAsync($"{zone.HttpUrl.TrimEnd('/')}/game/api/{endpoint}", content, token);
		response.EnsureSuccessStatusCode();
		var envelope = await response.Content.ReadAsByteArrayAsync(token);
		if (Wire.Number(envelope, 1) != requestId + 1 || Wire.Number(envelope, 2) != Wire.Number(bytes, 2))
			throw new InvalidDataException("Game 返回的信封不匹配。");
		return Wire.Bytes(envelope, 3);
	}
}
