using System;
using Newtonsoft.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 渠道 SDK 注入结果。
	/// </summary>
	public sealed class ChannelSdkInjectResult
	{
		/// <summary>
		/// 配置中的原始包路径（相对仓库根或绝对路径，与哈希同序；manifest 记录用）。
		/// </summary>
		public string[] ConfiguredPackages { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 每个包的 SHA256（与路径同序）。
		/// </summary>
		public string[] Sha256 { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 注入目标资产路径（相对 Unity 工程根）。
		/// </summary>
		public string TargetAssetDir { get; set; } = string.Empty;
	}

	/// <summary>
	/// 注入标记文件内容（仅用于人工排障与启动清理判定）。
	/// </summary>
	public sealed class ChannelSdkMarker
	{
		/// <summary>
		/// 构建编号。
		/// </summary>
		[JsonProperty("buildId")]
		public string BuildId { get; set; } = string.Empty;

		/// <summary>
		/// 注入目标目录（相对 Unity 工程根）。
		/// </summary>
		[JsonProperty("target")]
		public string Target { get; set; } = string.Empty;

		/// <summary>
		/// 包绝对路径。
		/// </summary>
		[JsonProperty("packages")]
		public string[] Packages { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 包 SHA256。
		/// </summary>
		[JsonProperty("sha256")]
		public string[] Sha256 { get; set; } = Array.Empty<string>();

		/// <summary>
		/// 开始注入时间。
		/// </summary>
		[JsonProperty("startedAt")]
		public string StartedAt { get; set; } = string.Empty;

		/// <summary>
		/// 本次注入是否由自己创建了 Assets/Plugins 目录（回滚时据此决定是否删除）。
		/// </summary>
		[JsonProperty("createdPlugins")]
		public bool CreatedPlugins { get; set; }

		/// <summary>
		/// 本次注入是否由自己创建了 Assets/Plugins/Android 目录（回滚时据此决定是否删除）。
		/// </summary>
		[JsonProperty("createdAndroid")]
		public bool CreatedAndroid { get; set; }
	}
}
