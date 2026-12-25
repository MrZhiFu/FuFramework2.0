using FairyGUI;
using UnityEngine;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 飞道具常驻层：图标对象池的创建、预热、租用与归还。
	/// </summary>
	public partial class WinFlyItem
	{
		#region 图标对象池

		/// <summary>
		/// 确保图标对象池已创建
		/// </summary>
		private void EnsurePool()
		{
			if (m_flyItemPool != null) return;

			var cachePoolRoot = ModuleManager.GetModule<UIModule>()?.CachePoolRoot;
			if (cachePoolRoot == null) return;

			// 只在 UIModule 持有的失活 CachePool 下创建本池的回收节点（GRoot/CachePool/FlyItemPool）
			var flyItemPool = new GameObject(FLY_ITEM_POOL_NODE_NAME);
			flyItemPool.transform.SetParent(cachePoolRoot, false);

			m_flyItemPoolNode = flyItemPool;
			m_flyItemPool     = new GObjectPool(flyItemPool.transform);
		}

		/// <summary>
		/// 预热图标池：预先创建单批最大数量图标及其残影并归还，避免首次飞行时集中分配
		/// </summary>
		private void PrewarmPool()
		{
			if (m_flyItemPool == null) return;

			var prewarmCount = FlyItemConst.FLY_ITEM_MAX * (1 + FlyItemConst.FLY_GHOST_COUNT);
			var rented       = new GObject[prewarmCount];
			var count        = 0;
			for (var i = 0; i < rented.Length; i++)
			{
				var obj = m_flyItemPool.GetObject(CompFlyItem.URL);
				if (obj == null) break;
				rented[i] = obj;
				count++;
			}

			for (var i = 0; i < count; i++)
			{
				m_flyItemPool.ReturnObject(rented[i]);
			}
		}

		/// <summary>
		/// 从池租一个飞行图标并复位状态
		/// </summary>
		/// <returns>飞行图标；取不到时返回 null</returns>
		private CompFlyItem RentFlyItem()
		{
			var obj = m_flyItemPool.GetObject(CompFlyItem.URL);
			if (obj == null) return null;

			var item = obj as CompFlyItem;
			if (item == null)
			{
				// 类型不符也先归还，避免对象泄漏在池外
				m_flyItemPool.ReturnObject(obj);
				return null;
			}

			item.alpha     = 1f;
			item.visible   = true;
			item.touchable = false;
			item.SetScale(1f, 1f);
			item.ClearIcon();
			return item;
		}

		/// <summary>
		/// 归还飞行图标到池
		/// </summary>
		/// <param name="item">飞行图标</param>
		private void ReturnFlyItem(CompFlyItem item)
		{
			if (item == null || item.isDisposed) return;

			GTween.Kill(item);
			var parent = item.parent;
			if (parent != null) parent.RemoveChild(item);

			item.alpha     = 1f;
			item.visible   = true;
			item.touchable = false;
			item.SetScale(1f, 1f);
			m_flyItemPool?.ReturnObject(item);
		}

		/// <summary>
		/// 归还主图标及其残影到池
		/// </summary>
		/// <param name="data">飞行数据</param>
		private void ReturnFlyItemData(FlyItemData data)
		{
			ReturnFlyItem(data.Item);

			var ghosts = data.Ghosts;
			data.Ghosts = null;
			if (ghosts == null) return;

			for (var i = 0; i < ghosts.Length; i++)
			{
				ReturnFlyItem(ghosts[i]);
			}
		}

		/// <summary>
		/// 归还并清空所有飞行图标
		/// </summary>
		private void ClearAllFlyingItems()
		{
			if (m_flyingItems.Count == 0) return;

			for (var i = m_flyingItems.Count - 1; i >= 0; i--)
			{
				ReturnFlyItemData(m_flyingItems[i]);
			}

			m_flyingItems.Clear();
		}

		#endregion
	}
}
