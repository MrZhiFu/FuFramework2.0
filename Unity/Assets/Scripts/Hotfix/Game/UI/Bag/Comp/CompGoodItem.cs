using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class CompGoodItem
	{
		/// <summary>
		/// 初始化组件。
		/// </summary>
		private void OnInit() { }

		/// <summary>
		/// 注册界面事件。
		/// </summary>
		private void InitUIEvent() { }

		/// <summary>
		/// 销毁组件。
		/// </summary>
		private void OnDispose() { }

		/// <summary>
		/// 刷新图标、底图和数量，复用时不保留上一个道具的内容。
		/// </summary>
		/// <param name="item">道具配置，空格传空。</param>
		/// <param name="count">当前库存。</param>
		public void SetData(Item item, long count)
		{
			loaderGift.icon = item?.IconResource.Url;
			loaderBg.icon   = item?.BgResource.Url;
			txtNum.text     = item == null ? string.Empty : count.ToString();
		}
	}
}
