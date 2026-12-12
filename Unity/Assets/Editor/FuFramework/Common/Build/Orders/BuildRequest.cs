using System.IO;
using Newtonsoft.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 一份构建请求：描述本次要出什么包。菜单和命令行都应先拼成这份请求，再交给统一的构建管线。
	/// </summary>
	public sealed class BuildRequest
	{
		/// <summary>
		/// 只出安装包（APK/AAB），不出 CDN 资源目录。
		/// </summary>
		public const string SCOPE_PKG_ONLY = "PkgOnly";

		/// <summary>
		/// 出安装包，并保留 CDN 资源目录。
		/// </summary>
		public const string SCOPE_PKG_AND_RES = "PkgAndRes";

		/// <summary>
		/// 出空包：安装包内置资源目录不含 bundle，资源全部从 CDN 下载；构建时强制 HostPlay。
		/// </summary>
		public const string SCOPE_EMPTY_PKG = "EmptyPkg";

		/// <summary>
		/// 只出 CDN 资源目录，不出安装包。
		/// </summary>
		public const string SCOPE_RES_ONLY = "ResOnly";

		/// <summary>
		/// 目标平台编号（对应 BuildBaseConfig 中的平台）。
		/// </summary>
		[JsonProperty("platform")]
		public string Platform { get; set; } = "Android";

		/// <summary>
		/// 构建范围（PkgOnly / PkgAndRes / EmptyPkg / ResOnly）。
		/// </summary>
		[JsonProperty("scope")]
		public string Scope { get; set; } = SCOPE_PKG_ONLY;

		/// <summary>
		/// 首包是否只内置部分资源：仅 PkgAndRes 生效。
		/// false = 全量首包（默认）；true = 按 <see cref="FirstPackageTags"/> 只内置命中标签的 bundle，其余资源运行时从 CDN 热更。
		/// </summary>
		[JsonProperty("firstPackagePartial")]
		public bool FirstPackagePartial { get; set; }

		/// <summary>
		/// 首包标签（分号分隔的 YooAsset 收集组 tag，如 core）：仅 PkgAndRes 且 <see cref="FirstPackagePartial"/> = true 时生效。
		/// 部分首包必须至少填一个标签，否则构建失败。
		/// </summary>
		[JsonProperty("firstPackageTags")]
		public string FirstPackageTags { get; set; } = string.Empty;

		/// <summary>
		/// 构建模式 ID（内置 dev / release；可在构建模式配置窗口添加自定义模式）。
		/// </summary>
		[JsonProperty("variant")]
		public string Variant { get; set; } = "release";

		/// <summary>
		/// 渠道编号（0 表示默认渠道）。
		/// </summary>
		[JsonProperty("channelId")]
		public int ChannelId { get; set; }

		/// <summary>
		/// 环境编号（test / pre / production）。
		/// </summary>
		[JsonProperty("environmentId")]
		public string EnvironmentId { get; set; } = "production";

		/// <summary>
		/// 应用版本号；为空时使用 PlayerSettings 当前值。
		/// </summary>
		[JsonProperty("version")]
		public string Version { get; set; } = string.Empty;

		/// <summary>
		/// 构建号；大于 0 时锁定本次构建的 versionCode（Android）/ buildNumber（iOS）。
		/// 为 0 时不自增，沿用构建前的值（默认锁定策略；发版/CI 应显式给号）。
		/// </summary>
		[JsonProperty("buildNumber")]
		public int BuildNumber { get; set; }

		/// <summary>
		/// 产物形态（Android：Apk / Aab；Windows：Exe；其他：Directory）。
		/// 为空时用平台定义中的默认产物形态（当前 Android 默认 APK）。
		/// </summary>
		[JsonProperty("outputKind")]
		public string OutputKind { get; set; } = string.Empty;

		/// <summary>
		/// 产物根目录；相对路径按 Unity 工程根目录解析。
		/// </summary>
		[JsonProperty("outputRoot")]
		public string OutputRoot { get; set; } = "Builds";

		/// <summary>
		/// 构建后上传资源目录（bundle 与清单，不含 DefaultPackage.version 版本指针（线上版本号））。
		/// </summary>
		[JsonProperty("upload")]
		public bool Upload { get; set; }

		/// <summary>
		/// 上传后发布：更新版本指针（线上版本号，即 DefaultPackage.version），把本次资源版本切为线上生效版本。
		/// </summary>
		[JsonProperty("publish")]
		public bool Publish { get; set; }

		/// <summary>
		/// 发布状态（release / gray / disabled）；默认 release。
		/// release 切主指针；gray 只写灰度配置、不动主指针；disabled 只记录。
		/// </summary>
		[JsonProperty("publishStatus")]
		public string PublishStatus { get; set; } = "release";

		/// <summary>
		/// 灰度比例（0-100）；仅 publishStatus=gray 生效，0 表示对非白名单设备停止灰度（白名单仍生效）。
		/// </summary>
		[JsonProperty("grayRatio")]
		public int GrayRatio { get; set; }

		/// <summary>
		/// 灰度分桶盐值；灰度比例大于 0 时必填，灰度周期内不变。
		/// </summary>
		[JsonProperty("graySalt")]
		public string GraySalt { get; set; } = string.Empty;

		/// <summary>
		/// 灰度白名单（设备 ID，分号/逗号分隔）；命中后无视比例直接走灰度。
		/// </summary>
		[JsonProperty("grayWhitelist")]
		public string GrayWhitelist { get; set; } = string.Empty;

		/// <summary>
		/// 从 JSON 文件读取构建请求。
		/// </summary>
		/// <param name="path">JSON 文件路径。</param>
		/// <returns>构建请求。</returns>
		public static BuildRequest Load(string path)
		{
			var json = File.ReadAllText(path);
			return JsonConvert.DeserializeObject<BuildRequest>(json)
			       ?? throw new InvalidDataException($"构建请求反序列化为空：{path}");
		}

		/// <summary>
		/// 序列化为 JSON，便于写入 state.json 或日志。
		/// </summary>
		/// <returns>JSON 文本。</returns>
		public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);
	}
}
