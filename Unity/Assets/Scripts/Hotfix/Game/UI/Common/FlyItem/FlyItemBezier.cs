using UnityEngine;

namespace Hotfix.Game.UI
{
	/// <summary>
	/// 二次贝塞尔曲线：由起点、控制点、终点决定飞行弧线路径。
	/// </summary>
	public struct FlyItemBezier
	{
		/// <summary>
		/// 起点
		/// </summary>
		public Vector2 Start;

		/// <summary>
		/// 控制点（决定弧线的弯曲方向与幅度）
		/// </summary>
		public Vector2 Control;

		/// <summary>
		/// 终点
		/// </summary>
		public Vector2 End;

		/// <summary>
		/// 取曲线上进度 t（0~1）处的位置
		/// </summary>
		/// <param name="t">路径进度（0~1）</param>
		/// <returns>曲线上的位置</returns>
		public Vector2 GetPosition(float t)
		{
			var oneMinusT = 1f - t;
			return oneMinusT * oneMinusT * Start
			       + 2f * oneMinusT * t * Control
			       + t * t * End;
		}
	}
}
