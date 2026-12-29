using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FuFramework.Admin;

/// <summary>
/// 密码使用框架自带的带盐散列，动态码兼容验证器的六位数字模式。
/// </summary>
internal static class AdminCredentials
{
	/// <summary>
	/// 验证器手工录入密钥时使用的字符表。
	/// </summary>
	private const string ALPHABET = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

	/// <summary>
	/// 每个密钥有 160 位随机数据。
	/// </summary>
	private const int KEY_LENGTH = 32;

	/// <summary>
	/// 与验证器的默认周期一致。
	/// </summary>
	private const int STEP_SECONDS = 30;

	/// <summary>
	/// 六位动态码的取值范围。
	/// </summary>
	private const int MODULUS = 1000000;

	/// <summary>
	/// 使用框架保存算法版本、迭代次数和随机盐。
	/// </summary>
	private static readonly PasswordHasher<string> sr_hasher = new(Options.Create(new PasswordHasherOptions
	{
		IterationCount = 220000
	}));

	/// <summary>
	/// 对未开通密码的账号也执行相同的密码校验。
	/// </summary>
	private static readonly string sr_dummy = sr_hasher.HashPassword("", Secret());

	/// <summary>
	/// 生成不含分隔符的随机凭证。
	/// </summary>
	/// <returns>仅交给持有者的原文。</returns>
	internal static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(Limits.SECRET_BYTES));

	/// <summary>
	/// 将会话凭证或本机登录凭证转换成固定长度索引。
	/// </summary>
	/// <param name="value">浏览器提交的凭证。</param>
	/// <returns>十六进制摘要。</returns>
	internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

	/// <summary>
	/// 校验新密码并生成独立的带盐散列。
	/// </summary>
	/// <param name="name">账号。</param>
	/// <param name="password">用户输入的密码，保留空格。</param>
	/// <param name="minimum">当前部署环境要求的最短密码长度。</param>
	/// <returns>可持久化的密码散列。</returns>
	internal static string Hash(string name, string password, int minimum)
	{
		Validate(name, password, minimum);
		return sr_hasher.HashPassword(name, password);
	}

	/// <summary>
	/// 在查询外部密码库前先拦截超长或无效输入。
	/// </summary>
	/// <param name="name">目标账号。</param>
	/// <param name="password">完整密码。</param>
	/// <param name="minimum">当前环境要求的最小长度。</param>
	internal static void Validate(string name, string password, int minimum)
	{
		if (password.Length < minimum || password.Length > Limits.PASSWORD_MAX || string.IsNullOrWhiteSpace(password) ||
		    password.Equals(name, StringComparison.OrdinalIgnoreCase))
			throw new ApiError(400, $"请设置 {minimum} 至 {Limits.PASSWORD_MAX} 位密码，不能全为空白或与账号相同。");
	}

	/// <summary>
	/// 无密码的本机身份不能用于远程登录。
	/// </summary>
	/// <param name="name">账号。</param>
	/// <param name="hash">已存储的散列。</param>
	/// <param name="password">待核对密码。</param>
	/// <returns>凭证是否有效。</returns>
	internal static bool Match(string name, string? hash, string password) =>
		password.Length <= Limits.PASSWORD_MAX &&
		sr_hasher.VerifyHashedPassword(name, hash ?? sr_dummy, password) != PasswordVerificationResult.Failed && hash != null;

	/// <summary>
	/// 创建验证器可直接录入的随机密钥。
	/// </summary>
	/// <returns>无填充的标准 Base32 密钥。</returns>
	internal static string NewKey() => RandomNumberGenerator.GetString(ALPHABET, KEY_LENGTH);

	/// <summary>
	/// 按 RFC 6238 校验当前及相邻时间步，拒绝重复使用已成功的时间步。
	/// </summary>
	/// <param name="secret">验证器密钥。</param>
	/// <param name="code">六位动态码。</param>
	/// <param name="last">上次成功的时间步。</param>
	/// <returns>匹配的时间步，失败返回零。</returns>
	internal static long VerifyCode(string secret, string code, long last)
	{
		if (code.Length != 6 || secret.Length != KEY_LENGTH) return 0;

		Span<byte> key = stackalloc byte[KEY_LENGTH * 5 / 8];
		var buffer = 0;
		var bits = 0;
		var count = 0;
		foreach (var letter in secret)
		{
			var index = ALPHABET.IndexOf(letter);
			if (index < 0) return 0;
			buffer = (buffer << 5) | index;
			bits += 5;
			if (bits < 8) continue;
			bits -= 8;
			key[count++] = (byte)(buffer >> bits);
		}

		var current = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / STEP_SECONDS;
		Span<byte> counter = stackalloc byte[sizeof(long)];
		Span<byte> digest = stackalloc byte[HMACSHA1.HashSizeInBytes];
		var supplied = Encoding.ASCII.GetBytes(code);
		for (var step = current - 1; step <= current + 1; step++)
		{
			if (step <= last) continue;
			BinaryPrimitives.WriteInt64BigEndian(counter, step);
			HMACSHA1.HashData(key, counter, digest);
			var offset = digest[^1] & 15;
			var number = (BinaryPrimitives.ReadInt32BigEndian(digest[offset..]) & int.MaxValue) % MODULUS;
			if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(number.ToString("D6")), supplied)) return step;
		}
		return 0;
	}
}
