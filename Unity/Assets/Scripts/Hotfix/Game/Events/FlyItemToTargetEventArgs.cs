using FairyGUI;
using UnityEngine;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;

namespace Hotfix.Game.Events
{
	/// <summary>
	/// 飞道具到终点事件：携带一次飞行的起终点与图标来源。
	/// </summary>
	public sealed class FlyItemToTargetEventArgs : GameEventArgs
	{
		/// <summary>
		/// 道具 id（IconUrl 为空时按它查道具表取图标）
		/// </summary>
		public int ItemId { get; private set; }

		/// <summary>
		/// 图标 url（非空时优先于 ItemId）
		/// </summary>
		public string IconUrl { get; private set; }

		/// <summary>
		/// 数量（决定生成几个飞行图标）
		/// </summary>
		public long Num { get; private set; }

		/// <summary>
		/// 起点屏幕坐标（GRoot 坐标系）
		/// </summary>
		public Vector2 ScreenPosition { get; private set; }

		/// <summary>
		/// 终点对象（非空时飞行期间每帧追踪其中心点）
		/// </summary>
		public GObject EndTarget { get; private set; }

		/// <summary>
		/// 终点固定屏幕坐标（EndTarget 为空时使用）
		/// </summary>
		public Vector2 EndScreenPosition { get; private set; }

		/// <summary>
		/// 创建飞道具事件参数
		/// </summary>
		/// <param name="itemId">道具 id</param>
		/// <param name="iconUrl">图标 url（非空优先）</param>
		/// <param name="num">数量</param>
		/// <param name="screenPosition">起点屏幕坐标</param>
		/// <param name="endTarget">终点对象（可为空）</param>
		/// <param name="endScreenPosition">终点固定屏幕坐标（endTarget 为空时使用）</param>
		/// <returns>事件参数实例</returns>
		public static FlyItemToTargetEventArgs Create(int itemId, string iconUrl, long num, Vector2 screenPosition, GObject endTarget, Vector2 endScreenPosition)
		{
			var eventArgs = ReferencePool.Acquire<FlyItemToTargetEventArgs>();
			eventArgs.ItemId            = itemId;
			eventArgs.IconUrl           = iconUrl;
			eventArgs.Num               = num;
			eventArgs.ScreenPosition    = screenPosition;
			eventArgs.EndTarget         = endTarget;
			eventArgs.EndScreenPosition = endScreenPosition;
			return eventArgs;
		}

		/// <summary>
		/// 清理引用。
		/// </summary>
		public override void Clear()
		{
			ItemId            = 0;
			IconUrl           = null;
			Num               = 0;
			ScreenPosition    = default;
			EndTarget         = null;
			EndScreenPosition = default;
		}
	}
}
