using System.Text;

// ReSharper disable once CheckNamespace
namespace AOT.Launch.UpdateConfig
{
	/// <summary>
	/// 灰度分流器：白名单优先，其次按稳定 Hash 落桶。
	/// 同一 salt + 稳定身份在同一个灰度周期内结果固定，避免玩家反复切换版本。
	/// 白名单在比例 0（急停）时仍然生效，供测试设备继续验证灰度版本。
	/// </summary>
	public static class GrayReleaseSelector
	{
		/// <summary>
		/// 分桶总数（比例 10% 对应前 1000 个桶）。
		/// </summary>
		private const int BUCKET_COUNT = 10000;

		/// <summary>
		/// 未配置 salt 时的兜底盐值；灰度周期内不要改。
		/// </summary>
		private const string DEFAULT_SALT = "fu-gray";

		/// <summary>
		/// 选择本次启动使用的资源版本。
		/// </summary>
		/// <param name="config">远端更新配置。</param>
		/// <param name="stableId">稳定身份。</param>
		/// <param name="reason">选择依据，便于日志排查。</param>
		/// <returns>灰度版本号；不命中时返回 null。</returns>
		public static string Select(RemoteUpdateConfig config, string stableId, out string reason)
		{
			reason = "release";
			if (config == null) return null;
			if (string.IsNullOrEmpty(config.GrayResVersion))
			{
				reason = "no-gray-version";
				return null;
			}

			// 白名单优先：即使比例是 0（对普通玩家急停），测试设备仍可进入灰度。
			if (IsWhitelisted(config.GrayWhitelist, stableId))
			{
				reason = "whitelist";
				return config.GrayResVersion;
			}

			if (config.GrayRatio <= 0)
			{
				reason = "ratio=0";
				return null;
			}

			var ratio = config.GrayRatio > 100 ? 100 : config.GrayRatio;
			var salt  = string.IsNullOrEmpty(config.GraySalt) ? DEFAULT_SALT : config.GraySalt;
			var bucket = (int)(Fnv1a64(salt + stableId) % BUCKET_COUNT);
			if (bucket < ratio * (BUCKET_COUNT / 100))
			{
				reason = $"bucket={bucket},ratio={ratio}";
				return config.GrayResVersion;
			}

			reason = $"bucket={bucket},ratio={ratio}";
			return null;
		}

		/// <summary>
		/// 判断稳定身份是否在灰度白名单中。
		/// </summary>
		/// <param name="whitelist">白名单。</param>
		/// <param name="stableId">稳定身份。</param>
		/// <returns>是否命中。</returns>
		private static bool IsWhitelisted(string[] whitelist, string stableId)
		{
			if (whitelist == null || whitelist.Length == 0) return false;
			if (string.IsNullOrEmpty(stableId)) return false;
			for (var i = 0; i < whitelist.Length; i++)
			{
				if (string.Equals(whitelist[i], stableId, System.StringComparison.Ordinal)) return true;
			}

			return false;
		}

		/// <summary>
		/// FNV-1a 64 位哈希。
		/// </summary>
		/// <param name="value">输入字符串。</param>
		/// <returns>64 位哈希。</returns>
		private static ulong Fnv1a64(string value)
		{
			var bytes = Encoding.UTF8.GetBytes(value);
			var hash  = 14695981039346656037UL;
			for (var i = 0; i < bytes.Length; i++)
			{
				hash ^= bytes[i];
				hash *= 1099511628211UL;
			}

			return hash;
		}
	}
}
