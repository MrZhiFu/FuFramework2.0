using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class CompBagItem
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
		/// 按道具编号刷新背包格子。
		/// </summary>
		/// <param name="itemId">道具表中的编号。</param>
		/// <param name="count">当前库存。</param>
		public void SetData(int itemId, long count)
		{
			var item = ModuleManager.GetModule<ConfigModule>().GetConfig<TbItem>().Get(itemId);
			compGoodItem.SetData(item, count);
		}
	}
}
