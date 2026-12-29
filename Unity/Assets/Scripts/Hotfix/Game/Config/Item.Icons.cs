using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;

namespace Hotfix.Game.Config
{
	/// <summary>
	/// 缓存道具图标和底图，避免背包滚动和飞行残影反复拼接地址。
	/// </summary>
	public sealed partial class Item
	{
		/// <summary>
		/// 道具图标的包名和 FairyGUI 地址。
		/// </summary>
		internal (string Package, string Url) IconResource { get; private set; }

		/// <summary>
		/// 道具底图的包名和 FairyGUI 地址。
		/// </summary>
		internal (string Package, string Url) BgResource { get; private set; }

		/// <summary>
		/// 读表时缓存地址，保留原始字段供排查配置。
		/// </summary>
		partial void OnInit()
		{
			IconResource = Utility.Fui.ParseIcon(Icon);
			BgResource   = Utility.Fui.ParseIcon(Bg);

			if ((IconResource.Url == null && !string.IsNullOrWhiteSpace(Icon)) ||
			    (BgResource.Url == null && !string.IsNullOrWhiteSpace(Bg)))
			{
				FuLogger.LogWarning($"道具 {Id} 的图片配置无效（Icon={Icon}，Bg={Bg}），请填写资源名或包名|资源名。");
			}
		}
	}
}
