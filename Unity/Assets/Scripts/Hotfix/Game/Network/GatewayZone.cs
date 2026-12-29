namespace Hotfix.Game.Network
{
	/// <summary>
	/// 网关本次下发的区服快照。每次刷新创建新对象，用于识别已过期的登录响应。
	/// </summary>
	internal sealed class GatewayZone
	{
		/// <summary>
		/// 区服编号。
		/// </summary>
		internal int Id { get; }

		/// <summary>
		/// 包含维护或离线提示的区服名。
		/// </summary>
		internal string Name { get; }

		/// <summary>
		/// 通过同源校验的区服接口根地址，未开放时为空。
		/// </summary>
		internal string HttpApiUrl { get; }

		/// <summary>
		/// 是否为网关指定的默认区服。
		/// </summary>
		internal bool IsDefault { get; }

		/// <summary>
		/// 选区列表中的排序权重。
		/// </summary>
		internal int Sort { get; }

		/// <summary>
		/// 创建校验后的区服记录。
		/// </summary>
		/// <param name="id">区服编号。</param>
		/// <param name="name">区服显示名。</param>
		/// <param name="httpApiUrl">网关分区地址。</param>
		/// <param name="isDefault">是否为默认区服。</param>
		/// <param name="sort">排序权重。</param>
		internal GatewayZone(int id, string name, string httpApiUrl, bool isDefault, int sort)
		{
			Id         = id;
			Name       = name;
			HttpApiUrl = httpApiUrl;
			IsDefault  = isDefault;
			Sort       = sort;
		}
	}
}
