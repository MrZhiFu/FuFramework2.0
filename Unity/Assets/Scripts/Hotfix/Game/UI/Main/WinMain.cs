using System.Threading;
using Hotfix.Game.Network;
using Hotfix.Game.Events;
using Hotfix.Framework.Event;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Manager_ToDelete;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	public partial class WinMain : WinBase
	{
		/// <summary>
		/// 当前打开背包的请求，防止连续点击重复提交。
		/// </summary>
		private CancellationTokenSource m_openBagCts;

		/// <summary>
		/// 初始化
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// 界面可交互组件事件初始化
		/// </summary>
		private void InitUIEvent()
		{
			AddUIListener(btnBag.onClick, OnBtnBagClickAsync);
		}

		/// <summary>
		/// 注册相关逻辑事件
		/// </summary>
		private void InitEvent()
		{
			Subscribe<PlayerProfileChangedEventArgs>(OnPlayerProfileChanged);
		}

		/// <summary>
		/// 角色在线时同步主界面上的资料。
		/// </summary>
		/// <param name="args">当前角色的资料变更通知。</param>
		private void OnPlayerProfileChanged(GameEventArgs args) => Refresh();

		/// <summary>
		/// 界面打开
		/// </summary>
		protected override void OnOpen()
		{
			Refresh();
			// 重连成功等路径经 CloseAll 关过常驻飞道具层，打开主界面时确保补回
			UIHelper.EnsureFlyItemLayer();
		}

		/// <summary>
		/// 界面关闭
		/// </summary>
		protected override void OnClose() { }

		/// <summary>
		/// 界面销毁
		/// </summary>
		protected override void OnDispose() { }

		/// <summary>
		/// 刷新界面
		/// </summary>
		private void Refresh()
		{
			var player = PlayerManager.Instance.PlayerInfo;
			if (player == null) return;
			txtPlayerName.text  = player.Name;
			txtPlayerLevel.text = "当前等级:" + player.Level;
		}

		#region 交互事件与ListItem渲染回调处理

		/// <summary>
		/// 背包按钮点击：请求背包信息 → 打开背包界面。生命周期取消与异常由 UI 事件适配层统一处理。
		/// </summary>
		/// <param name="ctx">点击事件。</param>
		/// <returns>等待打开背包完成。</returns>
		private async UniTask OnBtnBagClickAsync(EventContext ctx)
		{
			if (m_openBagCts != null && !m_openBagCts.IsCancellationRequested) return;

			using var linked = CancellationTokenSource.CreateLinkedTokenSource(Token, GameSessionFlow.TransactionToken);
			linked.Token.ThrowIfCancellationRequested();

			m_openBagCts = linked;

			try
			{
				if (!await BagManager.Instance.RequestGetBagInfoAsync(linked.Token)) return;
				linked.Token.ThrowIfCancellationRequested();

				await ModuleManager.GetModule<UIModule>().OpenAsync<WinBag>();
			}
			finally
			{
				if (m_openBagCts == linked) m_openBagCts = null;
			}
		}

		#endregion
	}
}
