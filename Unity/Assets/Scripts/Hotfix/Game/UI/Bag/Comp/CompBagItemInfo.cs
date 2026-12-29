using System.Threading;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Game.Network;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using Hotfix.Framework.Config;
using Hotfix.Game.Manager_ToDelete;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class CompBagItemInfo
	{
		/// <summary>
		/// 按下使用按钮时要提交的道具。
		/// </summary>
		private BagItem m_selectBagItem;

		/// <summary>
		/// 当前使用道具的请求，防止连续点击重复提交。
		/// </summary>
		private CancellationTokenSource m_useItemCts;

		/// <summary>
		/// 初始化
		/// </summary>
		private void OnInit()
		{
			InitEvent();
		}

		/// <summary>
		/// UI组件事件初始化
		/// </summary>
		private void InitUIEvent()
		{
			AddUIListener(btnUse.onClick, OnBtnUseClickAsync);
			AddUIListener(btnGet.onClick, OnBtnGetClick);
		}

		/// <summary>
		/// 注册相关逻辑事件
		/// </summary>
		private void InitEvent()
		{
			// Example:Subscribe(XxxEventArgs.EventId, XxxEventArgs.Create(xxx));
		}


		/// <summary>
		/// 销毁。
		/// 注意：UI事件，业务逻辑事件，计时器会自动从所属的View中移除，无需在这里手动移除。
		/// </summary>
		private void OnDispose() { }

		/// <summary>
		/// 同步详情和使用按钮，切换到空页签时清空详情。
		/// </summary>
		/// <param name="selectBagItem">当前道具，无选择时传空。</param>
		public void SetData(BagItem selectBagItem)
		{
			var item = selectBagItem == null ? null : ModuleManager.GetModule<ConfigModule>().GetConfig<TbItem>().Get(selectBagItem.ItemId);
			m_selectBagItem = item == null ? null : selectBagItem;
			txtName.text    = item?.Name ?? string.Empty;
			txtDesc.text    = item?.Desc ?? string.Empty;
			compBagItem.SetData(item, selectBagItem?.Count ?? 0);
			SetIsCanUseCtrl(item == null || item.CanUse == EItemUseType.CanNot ? EIsCanUse.No : EIsCanUse.Yes);
		}

		#region 交互事件以及ListItem渲染回调处理

		/// <summary>
		/// 使用道具按钮点击：发起使用请求。生命周期取消与异常由组件异步事件适配层统一处理。
		/// </summary>
		/// <param name="ctx">点击事件。</param>
		/// <returns>等待使用道具完成。</returns>
		private async UniTask OnBtnUseClickAsync(EventContext ctx)
		{
			if (m_selectBagItem.IsNull() || m_selectBagItem.Count <= 0) return;
			if (m_useItemCts != null && !m_useItemCts.IsCancellationRequested) return;

			using var linked = CancellationTokenSource.CreateLinkedTokenSource(Token, GameSessionFlow.TransactionToken);
			linked.Token.ThrowIfCancellationRequested();

			m_useItemCts = linked;

			try
			{
				await BagManager.Instance.RequestUseItemAsync(m_selectBagItem.ItemId, m_selectBagItem.Count, linked.Token);
			}
			finally
			{
				if (m_useItemCts == linked) m_useItemCts = null;
			}
		}

		/// <summary>
		/// 记录获取来源按钮的点击，当前尚未接入跳转。
		/// </summary>
		/// <param name="ctx">按钮点击事件。</param>
		private void OnBtnGetClick(EventContext ctx)
		{
			// todo
			FuLogger.LogInfo("获取道具 TODO");
		}

		#endregion
	}
}
