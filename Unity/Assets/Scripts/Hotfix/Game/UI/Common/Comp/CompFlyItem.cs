using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using Hotfix.Game.Config;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class CompFlyItem
	{
		/// <summary>
		/// 初始化
		/// </summary>
		private void OnInit()
		{
			touchable            = false;
			loaderIcon.touchable = false;
			InitEvent();
		}

		/// <summary>
		/// UI组件事件初始化
		/// </summary>
		private void InitUIEvent() { }

		/// <summary>
		/// 注册相关逻辑事件
		/// </summary>
		private void InitEvent()
		{
			// Example:Subscribe(XxxEventArgs.EventId, OnXxxEventHandler);
		}

		/// <summary>
		/// 销毁。
		/// 注意：UI事件，业务逻辑事件，计时器在 Dispose 中统一释放，无需在这里手动移除。
		/// </summary>
		private void OnDispose() { }

		/// <summary>
		/// 按道具 ID 渲染图标，缺少配置时清空旧图标。
		/// </summary>
		/// <param name="itemId">道具 ID</param>
		public void Render(int itemId)
		{
			var itemConfig = ModuleManager.GetModule<ConfigModule>().GetConfig<TbItem>().Get(itemId);
			RenderByUrl(itemConfig?.IconResource.Url);
		}

		/// <summary>
		/// 按 url 渲染图标
		/// </summary>
		/// <param name="iconUrl">图标 url（ui:// 包资源或 YooAsset 图片路径）</param>
		public void RenderByUrl(string iconUrl)
		{
			if (loaderIcon != null) loaderIcon.url = iconUrl;
		}

		/// <summary>
		/// 清空图标显示（复用前复位，避免上次图标残留）
		/// </summary>
		public void ClearIcon()
		{
			if (loaderIcon != null) loaderIcon.url = string.Empty;
		}
	}
}
