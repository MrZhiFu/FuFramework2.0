using System.Collections.Generic;
using System.Threading;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Network;
using Hotfix.Game.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Proto;
using Hotfix.Framework.Config;
using Hotfix.Framework.Event;
using Hotfix.Game.Events;

namespace Hotfix.Game.Manager_ToDelete
{
	/// <summary>
	/// 背包 管理器
	/// </summary>
	public sealed class BagManager : Singleton<BagManager>
	{
		private readonly Dictionary<int, BagItem> m_itemDic = new Dictionary<int, BagItem>();

		public List<BagItem> GetItems()
		{
			return new List<BagItem>(m_itemDic.Values);
		}

		/// <summary>
		/// 监听道具变化通知
		/// </summary>
		/// <param name="msg"></param>
		/// <remarks>
		/// 可见性契约：生成物 Register/AutoGen/MessageRegistry.gen.cs 会为 [NotifyMessageHandler] 方法生成
		/// 直接委托（<c>((BagManager)handler).OnNotifyBagInfoChanged((NotifyBagInfoChanged)message)</c>），
		/// 因此本方法必须是 internal 或 public（不能是 private / protected），否则生成脚本会报错。
		/// 详见 Framework/Network/README.md「消息注册」章节。
		/// </remarks>
		[NotifyMessageHandler(typeof(NotifyBagInfoChanged), nameof(OnNotifyBagInfoChanged))]
		internal void OnNotifyBagInfoChanged(NotifyBagInfoChanged msg)
		{
			foreach (var pair in msg.ItemDic)
			{
				var count = pair.Value.Count;

				if (count <= 0)
					m_itemDic.Remove(pair.Key);
				else if (m_itemDic.TryGetValue(pair.Key, out var item))
					item.Count = count;
				else
					m_itemDic[pair.Key] = new BagItem { ItemId = pair.Key, Count = count };
			}

			ModuleManager.GetModule<EventModule>().Broadcast(BagChangedEventArgs.Create());
		}

		/// <summary>
		/// 清空当前玩家的背包缓存。
		/// </summary>
		public void Clear() => m_itemDic.Clear();

		/// <summary>
		/// 用服务器返回的完整背包替换本地缓存。
		/// </summary>
		/// <param name="token">窗口或会话结束时取消。</param>
		/// <returns>是否成功更新背包。</returns>
		public async UniTask<bool> RequestGetBagInfoAsync(CancellationToken token)
		{
			var rspBagInfo = await ModuleManager.GetModule<NetworkModule>().CallAsync(new ReqBagInfo(), token);
			token.ThrowIfCancellationRequested();

			if (rspBagInfo.ErrorCode != default) return false;

			Clear();
			foreach (var item in rspBagInfo.ItemDic)
			{
				if (item.Value > 0)
					m_itemDic[item.Key] = new BagItem { ItemId = item.Key, Count = item.Value };
			}

			return true;
		}

		/// <summary>
		/// 请求使用道具
		/// </summary>
		/// <param name="itemId">道具ID</param>
		/// <param name="count">道具数量</param>
		/// <param name="token">组件或会话结束时取消。</param>
		/// <returns>等待使用请求完成。</returns>
		public async UniTask RequestUseItemAsync(int itemId, long count, CancellationToken token)
		{
			var req        = new ReqUseItem { ItemId = itemId, Count = count };
			var rspUseItem = await ModuleManager.GetModule<NetworkModule>().CallAsync(req, token);
			token.ThrowIfCancellationRequested();

			// 库存由推送更新，使用回包中的剩余量可能已过期。
			if (rspUseItem.ErrorCode != default)
				FuLogger.LogWarning($"使用道具失败，错误码：{rspUseItem.ErrorCode}");
		}

		/// <summary>
		/// 获取指定类型的道具
		/// </summary>
		/// <param name="bagType">背包类型</param>
		/// <returns></returns>
		public List<BagItem> GetBagItemsByType(EItemType bagType)
		{
			var result = new List<BagItem>(m_itemDic.Count);
			var tbItemConfig = ModuleManager.GetModule<ConfigModule>().GetConfig<TbItem>();
			var itemType = bagType;
			foreach (var bagItem in m_itemDic)
			{
				var itemConfig = tbItemConfig.Get(bagItem.Key);
				if (itemConfig.IsNotNull() && itemConfig.Type == itemType)
				{
					result.Add(bagItem.Value);
				}
			}

			return result;
		}
	}
}
