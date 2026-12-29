using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 生产密码先在本地筛掉常见弱口令，再用 Pwned Passwords 的匿名范围接口核对泄露记录。
/// </summary>
internal static class ProductionPasswords
{
	/// <summary>
	/// 接口只接受摘要的前五个十六进制字符。
	/// </summary>
	private const int PREFIX_LENGTH = 5;

	/// <summary>
	/// 开启响应填充后的最小记录数，避免把空响应或截断的错误页当成安全结果。
	/// </summary>
	private const int MIN_PADDED_ROWS = 800;

	/// <summary>
	/// 在泄露库更新之前也要拦截常见连续字符与项目名组合。
	/// </summary>
	private static readonly string[] sr_sequences =
	{
		"12345678901234567890", "abcdefghijklmnopqrstuvwxyz", "qwertyuiopasdfghjklzxcvbnm",
		"FuFramework123", "FuFramework2.0"
	};

	/// <summary>
	/// 限制外部服务的等待时间与响应大小，禁止跳转到其他站点。
	/// </summary>
	private static readonly HttpClient sr_client = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
	{
		BaseAddress = new Uri("https://api.pwnedpasswords.com/range/"),
		Timeout = TimeSpan.FromSeconds(8),
		MaxResponseContentBufferSize = Limits.RESPONSE_LIMIT
	};

	/// <summary>
	/// 本地直接拒绝重复片段、常见连续字符和容易猜到的项目默认口令。
	/// </summary>
	/// <param name="name">设置密码的账号。</param>
	/// <param name="password">完整输入。</param>
	/// <returns>命中本地规则时无需联网。</returns>
	private static bool Weak(string name, string password)
	{
		var value = password.Trim();
		if (password.Length < Limits.PRODUCTION_PASSWORD_MIN || value.Equals(name, StringComparison.OrdinalIgnoreCase)) return true;
		foreach (var sequence in sr_sequences)
			if (sequence.Contains(value, StringComparison.OrdinalIgnoreCase)) return true;

		for (var size = 1; size <= value.Length / 2; size++)
		{
			if (value.Length % size == 0 && value.AsSpan(size).Equals(value.AsSpan(0, value.Length - size), StringComparison.OrdinalIgnoreCase))
				return true;
		}
		return false;
	}

	/// <summary>
	/// 比较完整后缀，忽略填充行。格式异常时停止校验，禁止以解析失败放行密码。
	/// </summary>
	/// <param name="text">匿名范围接口的响应。</param>
	/// <param name="suffix">只留在本机的摘要后缀。</param>
	/// <returns>完整摘要是否出现在泄露记录中。</returns>
	private static bool Listed(string text, ReadOnlySpan<char> suffix)
	{
		var rows = 0;
		var populated = false;
		using var reader = new StringReader(text);
		while (reader.ReadLine() is { } line)
		{
			if (line.Length <= suffix.Length || line[suffix.Length] != ':' ||
			    line.AsSpan(0, suffix.Length).IndexOfAnyExcept("0123456789ABCDEFabcdef") >= 0 ||
			    !long.TryParse(line.AsSpan(suffix.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
				throw Unavailable();
			rows++;
			if (count == 0) continue;
			populated = true;
			if (line.AsSpan(0, suffix.Length).Equals(suffix, StringComparison.OrdinalIgnoreCase)) return true;
		}
		if (!populated || rows < MIN_PADDED_ROWS) throw Unavailable();
		return false;
	}

	/// <summary>
	/// 对外不返回查询地址、摘要前缀或原始响应。
	/// </summary>
	/// <returns>可安全显示在登录页的错误。</returns>
	private static ApiError Unavailable() => new(503, "暂时无法核对泄露密码库，请稍后使用新的动态码重试。");

	/// <summary>
	/// 首次设置、建号、改密和重置统一检查。等待期间其他请求可以撤销当前许可，调用方须重新确认。
	/// </summary>
	/// <param name="name">目标账号。</param>
	/// <param name="body">认证表单。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>通过后才可保存新密码。</returns>
	internal static async ValueTask CheckNewAsync(string name, JsonObject body, SemaphoreSlim gate, CancellationToken token)
	{
		var password = body["password"]?.GetValue<string>() ?? "";
		AdminCredentials.Validate(name, password, Limits.PRODUCTION_PASSWORD_MIN);
		if (await BlockedAsync(name, password, gate, token))
			throw new ApiError(400, "该密码过于常见或已出现在泄露记录中，请换用独立的新密码。");
		token.ThrowIfCancellationRequested();
	}

	/// <summary>
	/// 仅对已授权提交的完整生产密码发起查询。等待外部服务时释放管理锁，返回后调用方必须复核身份。
	/// </summary>
	/// <param name="name">目标账号。</param>
	/// <param name="password">完整密码，仅在当前请求内使用。</param>
	/// <param name="gate">当前请求已持有的管理锁。</param>
	/// <param name="token">请求断开或服务关闭信号。</param>
	/// <returns>命中本地规则或已泄露。</returns>
	internal static async ValueTask<bool> BlockedAsync(string name, string password, SemaphoreSlim gate, CancellationToken token)
	{
		if (Weak(name, password)) return true;
		// SHA-1 仅用于兼容查询接口，账号密码仍由 Identity 独立加盐保存。
		var digest = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
		using var request = new HttpRequestMessage(HttpMethod.Get, digest[..PREFIX_LENGTH]);
		request.Headers.Add("Add-Padding", "true");
		gate.Release();
		try
		{
			using var response = await sr_client.SendAsync(request, token);
			if (response.StatusCode != HttpStatusCode.OK) throw Unavailable();
			var text = await response.Content.ReadAsStringAsync(token);
			return Listed(text, digest.AsSpan(PREFIX_LENGTH));
		}
		catch (HttpRequestException)
		{
			throw Unavailable();
		}
		catch (OperationCanceledException) when (!token.IsCancellationRequested)
		{
			throw Unavailable();
		}
		finally
		{
			// 外层始终释放一次管理锁，即使调用方已经断开也要先恢复持锁状态。
			await gate.WaitAsync(CancellationToken.None);
		}
	}
}
