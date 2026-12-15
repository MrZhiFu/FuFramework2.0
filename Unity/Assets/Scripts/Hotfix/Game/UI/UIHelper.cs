using FairyGUI;
using UnityEngine;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.UI;
using Hotfix.Game.Events;

namespace Hotfix.Game.UI
{
	/// <summary>
	/// 通用 UI 快捷入口：集中放置各类通用 UI 操作的广播与确保方法，各功能按 region 分块。
	/// </summary>
	public static class UIHelper
	{
		#region 飞道具

		/// <summary>
		/// 广播一次飞道具（按道具 id 取图标）：图标从屏幕起点飞向终点对象。
		/// </summary>
		/// <param name="itemId">道具 id（查道具表取图标）</param>
		/// <param name="num">数量（决定飞行图标个数）</param>
		/// <param name="startScreenPos">起点屏幕坐标（GRoot 坐标系）</param>
		/// <param name="endTarget">终点对象（飞行期间每帧追踪其中心点）</param>
		public static void BroadcastFlyToTarget(int itemId, long num, Vector2 startScreenPos, GObject endTarget)
		{
			Broadcast(itemId, null, num, startScreenPos, endTarget, default);
		}

		/// <summary>
		/// 广播一次飞道具（按 url 取图标）：图标从屏幕起点飞向终点对象。
		/// </summary>
		/// <param name="iconUrl">图标 url（非空时优先于道具 id）</param>
		/// <param name="num">数量（决定飞行图标个数）</param>
		/// <param name="startScreenPos">起点屏幕坐标（GRoot 坐标系）</param>
		/// <param name="endTarget">终点对象（飞行期间每帧追踪其中心点）</param>
		public static void BroadcastFlyToTargetByUrl(string iconUrl, long num, Vector2 startScreenPos, GObject endTarget)
		{
			Broadcast(0, iconUrl, num, startScreenPos, endTarget, default);
		}

		/// <summary>
		/// 确保常驻飞行层已打开（不存在时打开，已存在不重复打开）。
		/// </summary>
		public static void EnsureFlyItemLayer()
		{
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return;
			if (uiModule.Has(nameof(WinFlyItem))) return;
			uiModule.Open<WinFlyItem>();
		}

		/// <summary>
		/// 广播飞道具事件（事件在下一帧由飞行层接收）。
		/// </summary>
		/// <param name="itemId">道具 id</param>
		/// <param name="iconUrl">图标 url（非空优先）</param>
		/// <param name="num">数量</param>
		/// <param name="startScreenPos">起点屏幕坐标</param>
		/// <param name="endTarget">终点对象</param>
		/// <param name="endScreenPos">终点固定屏幕坐标</param>
		private static void Broadcast(int itemId, string iconUrl, long num, Vector2 startScreenPos, GObject endTarget, Vector2 endScreenPos)
		{
			ModuleManager.GetModule<EventModule>().Broadcast(FlyItemToTargetEventArgs.Create(itemId, iconUrl, num, startScreenPos, endTarget, endScreenPos));
		}

		#endregion
	}
}
