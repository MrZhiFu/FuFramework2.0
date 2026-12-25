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
		/// 设置数据
		/// </summary>
		/// <param name="selectBagItem">当前道具，无选择时传空。</param>
		public void SetData(BagItem selectBagItem)
		{
			m_selectBagItem = selectBagItem;

			if (selectBagItem.IsNull())
			{
				SetIsCanUseCtrl(EIsCanUse.No);
				return;
			}

			var itemConfig = ModuleManager.GetModule<ConfigModule>().GetConfig<TbItem>().Get(selectBagItem.ItemId);
			txtName.text = itemConfig.Name;
			txtDesc.text = itemConfig.Desc;
			var eIsCanUse = itemConfig.CanUse == EItemUseType.CanNot ? EIsCanUse.No : EIsCanUse.Yes;
			SetIsCanUseCtrl(eIsCanUse);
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

		private void OnBtnGetClick(EventContext ctx)
		{
			// todo
			FuLogger.LogInfo("获取道具 TODO");
		}

		#endregion
	}
}
