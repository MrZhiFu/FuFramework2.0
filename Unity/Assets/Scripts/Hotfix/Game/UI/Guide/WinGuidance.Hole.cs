using System.Collections.Generic;
using FairyGUI;
using Hotfix.Framework.UI;
using Hotfix.Game.Guide;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 引导手指界面分部：镂空区域摆放与形状绘制。
	/// </summary>
	public partial class WinGuidance : WinBase
	{
		/// <summary>
		/// 镂空形状类型。
		/// </summary>
		private enum EHoleShapeKind
		{
			/// <summary>
			/// 矩形。
			/// </summary>
			Rect,

			/// <summary>
			/// 椭圆。
			/// </summary>
			Ellipse,

			/// <summary>
			/// 多边形。
			/// </summary>
			Polygon,

			/// <summary>
			/// 正多边形/星形。
			/// </summary>
			RegularPolygon,

			/// <summary>
			/// 圆角矩形。
			/// </summary>
			RoundedRect,
		}

		/// <summary>
		/// 镂空形状来源目标（矩形时为 null）。
		/// </summary>
		private GObject m_holeShapeSource;

		/// <summary>
		/// 上次绘制镂空时的尺寸缓存。
		/// </summary>
		private Vector2 m_holeShapeSize;

		/// <summary>
		/// 上次镂空的形状类型缓存。
		/// </summary>
		private EHoleShapeKind m_holeShapeKind;

		/// <summary>
		/// 上次镂空的圆角缓存：-1 表示按网格圆角半径缩放，-2 表示 Auto 下普通控件默认圆角，0 表示显式圆角未给半径，正数为显式圆角半径。
		/// </summary>
		private float m_holeShapeRadius = -1f;

		/// <summary>
		/// Auto 下普通控件（非 GGraph）的默认圆角半径（目标坐标像素），可按节点显式传 HoleShape/HoleCornerRadius 覆盖。
		/// </summary>
		private const float DEFAULT_HOLE_CORNER_RADIUS = 12f;

		/// <summary>
		/// 把镂空区域与手指摆到指定矩形（矩形取目标包围盒）。
		/// </summary>
		/// <param name="rect">目标在窗口本地坐标下的包围盒。</param>
		private void ApplyHoleRect(Rect rect)
		{
			var holeSize = new Vector2(rect.width + HOLE_PADDING * 2f, rect.height + HOLE_PADDING * 2f);
			if (m_clickArea != null)
			{
				m_clickArea.xy = new Vector2(rect.x - HOLE_PADDING, rect.y - HOLE_PADDING);
				m_clickArea.size = holeSize;
			}
			UpdateHoleShape(m_target, holeSize);
			if (m_finger != null)
			{
				// 手指摆在目标左侧外侧；左侧放不下时回到右侧外侧，避免挡住目标
				var centerY = rect.y + rect.height * 0.5f;
				var fx = rect.x - HOLE_PADDING - m_finger.width;
				if (fx < 0f) fx = rect.x + rect.width + HOLE_PADDING;
				m_finger.xy = new Vector2(fx, centerY - m_finger.height * 0.5f);
			}
		}

		/// <summary>
		/// 按显式形状提示或目标形状（椭圆/多边形/正多边形/圆角矩形）重绘镂空，无形状来源时用矩形；带缓存避免每帧重绘。
		/// </summary>
		/// <param name="target">引导目标（Position/ScenePosition 为 null）。</param>
		/// <param name="holeSize">镂空区域尺寸（含留边）。</param>
		private void UpdateHoleShape(GObject target, Vector2 holeSize)
		{
			if (m_clickArea is not GGraph hole) return;
			// 无目标或非 GGraph：矩形
			IMeshFactory mesh = null;
			if (target is GGraph graph && graph.shape != null && graph.shape.graphics != null)
				mesh = graph.shape.graphics.meshFactory;
			var hint = m_data != null ? m_data.HoleShape : EGuidanceHoleShape.Auto;
			var kind = EHoleShapeKind.Rect;
			// 自动识别时圆角半径缓存标记为 -1（按网格四角半径缩放）/ -2（普通控件默认圆角）
			var radiusKey = -1f;
			if (hint == EGuidanceHoleShape.Rect)
			{
				kind = EHoleShapeKind.Rect;
			}
			else if (hint == EGuidanceHoleShape.Ellipse)
			{
				// 显式椭圆不需要目标（Position/ScenePosition 也生效）
				kind = EHoleShapeKind.Ellipse;
			}
			else if (hint == EGuidanceHoleShape.RoundedRect)
			{
				// 显式圆角矩形不需要目标也能画
				kind = EHoleShapeKind.RoundedRect;
				radiusKey = m_data.HoleCornerRadius > 0f ? m_data.HoleCornerRadius : 0f;
			}
			else
			{
				if (mesh is EllipseMesh) kind = EHoleShapeKind.Ellipse;
				else if (mesh is PolygonMesh) kind = EHoleShapeKind.Polygon;
				else if (mesh is RegularPolygonMesh) kind = EHoleShapeKind.RegularPolygon;
				else if (mesh is RoundedRectMesh) kind = EHoleShapeKind.RoundedRect;
				else if (mesh is RectMesh || target is GGraph) kind = EHoleShapeKind.Rect;
				else if (target != null && target.width > 0f && target.height > 0f)
					// 非 GGraph 普通控件默认圆角矩形
					kind = EHoleShapeKind.RoundedRect;
				// 多边形/正多边形/圆角矩形需要目标宽高归一化，尺寸无效时退化为矩形
				if (kind != EHoleShapeKind.Rect && kind != EHoleShapeKind.Ellipse &&
					(target == null || target.width <= 0f || target.height <= 0f))
				{
					kind = EHoleShapeKind.Rect;
				}
				if (kind == EHoleShapeKind.RoundedRect)
					radiusKey = mesh is RoundedRectMesh ? -1f : -2f;
			}
			var source = kind == EHoleShapeKind.Rect ? null : target;
			if (m_holeShapeSource == source && m_holeShapeSize == holeSize &&
				m_holeShapeKind == kind && m_holeShapeRadius == radiusKey) return;
			m_holeShapeSource = source;
			m_holeShapeSize = holeSize;
			m_holeShapeKind = kind;
			m_holeShapeRadius = radiusKey;
			// 遮罩材质 ColorMask=0 不显示颜色，alpha 只用于 stencil 写入；alpha=0 会被 shader clip 丢弃导致镂空失效
			var fill = new Color(1f, 1f, 1f, 1f);
			switch (kind)
			{
				case EHoleShapeKind.Ellipse:
					hole.DrawEllipse(holeSize.x, holeSize.y, fill);
					return;
				case EHoleShapeKind.Polygon:
				{
					// 比例坐标直接按尺寸缩放，像素坐标按目标宽高归一化
					var polygon = (PolygonMesh)mesh;
					var pts = new List<Vector2>(polygon.points.Count);
					for (var i = 0; i < polygon.points.Count; i++)
					{
						var p = polygon.points[i];
						if (polygon.usePercentPositions)
							pts.Add(new Vector2(p.x * holeSize.x, p.y * holeSize.y));
						else
							pts.Add(new Vector2(p.x / target.width * holeSize.x, p.y / target.height * holeSize.y));
					}
					hole.DrawPolygon(holeSize.x, holeSize.y, pts, fill);
					return;
				}
				case EHoleShapeKind.RegularPolygon:
				{
					// 按 RegularPolygonMesh 的几何公式生成点集再缩放到镂空尺寸
					var regular = (RegularPolygonMesh)mesh;
					if (regular.sides < 3)
					{
						hole.DrawRect(holeSize.x, holeSize.y, 0, fill, fill);
						return;
					}
					var rect = regular.drawRect ?? new Rect(0f, 0f, target.width, target.height);
					var radius = Mathf.Min(rect.width * 0.5f, rect.height * 0.5f);
					var centerX = rect.x + radius;
					var centerY = rect.y + radius;
					var angleDelta = 2f * Mathf.PI / regular.sides;
					var angle = regular.rotation * Mathf.Deg2Rad;
					var pts = new List<Vector2>(regular.sides);
					for (var i = 0; i < regular.sides; i++)
					{
						var r = radius;
						if (regular.distances != null && i < regular.distances.Length) r *= regular.distances[i];
						var px = centerX + Mathf.Cos(angle) * r;
						var py = centerY + Mathf.Sin(angle) * r;
						pts.Add(new Vector2(px / target.width * holeSize.x, py / target.height * holeSize.y));
						angle += angleDelta;
					}
					hole.DrawPolygon(holeSize.x, holeSize.y, pts, fill);
					return;
				}
				case EHoleShapeKind.RoundedRect:
				{
					var minSide = Mathf.Min(holeSize.x, holeSize.y) * 0.5f;
					// 显式圆角矩形且给了半径：四角统一半径（镂空每边外扩 HOLE_PADDING）
					if (m_data != null && m_data.HoleShape == EGuidanceHoleShape.RoundedRect && m_data.HoleCornerRadius > 0f)
					{
						var radius = Mathf.Min(m_data.HoleCornerRadius + HOLE_PADDING, minSide);
						hole.DrawRoundRect(holeSize.x, holeSize.y, fill, new float[] { radius, radius, radius, radius });
						return;
					}
					// 目标为圆角矩形 GGraph：按网格四角半径等比缩放
					if (mesh is RoundedRectMesh rounded && target != null && target.width > 0f && target.height > 0f)
					{
						var scale = Mathf.Min(holeSize.x / target.width, holeSize.y / target.height);
						var corner = new float[]
						{
							rounded.topLeftRadius * scale, rounded.topRightRadius * scale,
							rounded.bottomLeftRadius * scale, rounded.bottomRightRadius * scale,
						};
						hole.DrawRoundRect(holeSize.x, holeSize.y, fill, corner);
						return;
					}
					// 兜底：Auto 下普通控件默认圆角 / 显式圆角矩形未给半径
					var fallback = Mathf.Min(DEFAULT_HOLE_CORNER_RADIUS + HOLE_PADDING, minSide);
					hole.DrawRoundRect(holeSize.x, holeSize.y, fill, new float[] { fallback, fallback, fallback, fallback });
					return;
				}
				default:
					hole.DrawRect(holeSize.x, holeSize.y, 0, fill, fill);
					return;
			}
		}

		/// <summary>
		/// 重置镂空形状缓存（目标失效或重新打开时调用，下次 Apply 会重绘）。
		/// </summary>
		private void ResetHoleShapeCache()
		{
			m_holeShapeSource = null;
			m_holeShapeSize = default;
			m_holeShapeKind = EHoleShapeKind.Rect;
			m_holeShapeRadius = -1f;
		}
	}
}
