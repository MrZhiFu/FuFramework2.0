// ReSharper disable once CheckNamespace
// ReSharper disable UnusedAutoPropertyAccessor.Global

namespace AOT.Launch.UpdateConfig
{
	/// <summary>
	/// 远端资源更新配置：映射远程资源更新配置数据。
	/// 通过 Newtonsoft 反序列化创建；属性 setter 无直接调用点，必须由 Assets/link.xml
	/// 对该类型 preserve="all" 保住（类级 [Preserve] 实测保不住成员，setter 会被裁剪）。
	/// </summary>
	public sealed class RemoteUpdateConfig
	{
		/// <summary>
		/// 无参构造：Newtonsoft 反序列化使用。
		/// </summary>
		public RemoteUpdateConfig() { }

		/// <summary>
		/// 是否强更
		/// </summary>
		public bool ForceUpdate { get; set; }

		/// <summary>
		/// 是否显示更新提示
		/// </summary>
		public bool ShowUpdateTips { get; set; }

		/// <summary>
		/// 更新公告
		/// </summary>
		public string UpdateAnnouncement { get; set; }

		/// <summary>
		/// App下载地址
		/// </summary>
		public string AppDownloadUrl { get; set; }

		/// <summary>
		/// 资源下载地址
		/// </summary>
		public string ResDownloadUrl { get; set; }

		/// <summary>
		/// 资源下载备用地址
		/// </summary>
		public string ResDownloadBackupUrl { get; set; }

		/// <summary>
		/// 灰度资源版本号；为空表示不开启灰度。
		/// </summary>
		public string GrayResVersion { get; set; }

		/// <summary>
		/// 灰度比例（0-100）；0 表示对非白名单设备停止灰度，白名单设备仍可进入灰度。
		/// </summary>
		public int GrayRatio { get; set; }

		/// <summary>
		/// 灰度分桶盐值；灰度周期内必须保持不变。
		/// </summary>
		public string GraySalt { get; set; }

		/// <summary>
		/// 灰度白名单（设备 ID）；命中后无视比例直接走灰度。
		/// </summary>
		public string[] GrayWhitelist { get; set; }
	}
}