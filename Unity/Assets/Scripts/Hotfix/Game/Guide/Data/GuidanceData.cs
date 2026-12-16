using System;
using FairyGUI;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide
{
	/// <summary>
	/// 手指镂空形状提示。
	/// </summary>
	public enum EGuidanceHoleShape
	{
		/// <summary>
		/// 自动：GGraph 按目标图形形状（矩形保持直角），普通控件默认圆角矩形（12px+8px 留边），无目标场景（Position/ScenePosition）为矩形。
		/// </summary>
		Auto,

		/// <summary>
		/// 强制矩形镂空。
		/// </summary>
		Rect,

		/// <summary>
		/// 强制椭圆镂空。
		/// </summary>
		Ellipse,

		/// <summary>
		/// 强制圆角矩形镂空。
		/// </summary>
		RoundedRect,
	}

	/// <summary>
	/// 手指引导定位模式。
	/// </summary>
	public enum EGuidanceMode
	{
		/// <summary>
		/// 固定坐标。
		/// </summary>
		Position,

		/// <summary>
		/// 跟随 GObject。
		/// </summary>
		GObject,

		/// <summary>
		/// 界面 + 组件路径。
		/// </summary>
		ViewURLPath,

		/// <summary>
		/// 场景世界坐标。
		/// </summary>
		ScenePosition,

		/// <summary>
		/// 跳转专用纯手指（任意点击关闭）。
		/// </summary>
		Jump,
	}

	/// <summary>
	/// 手指引导界面（WinGuidance）参数对象。
	/// </summary>
	public sealed class GuidanceData
	{
		/// <summary>
		/// 定位模式。
		/// </summary>
		public EGuidanceMode Mode { get; private set; }

		/// <summary>
		/// 是否弱引导（透传）。
		/// </summary>
		public bool IsWeak { get; set; }

		/// <summary>
		/// Position 模式坐标（GRoot 全局坐标）。
		/// </summary>
		public Vector2 Position { get; private set; }

		/// <summary>
		/// GObject 模式目标。
		/// </summary>
		public GObject Target { get; private set; }

		/// <summary>
		/// ViewURLPath/Jump 模式目标窗口名。
		/// </summary>
		public string TargetWindow { get; private set; }

		/// <summary>
		/// ViewURLPath/Jump 模式组件路径（/ 分段，数字段按列表索引）。
		/// </summary>
		public string ComponentPath { get; private set; }

		/// <summary>
		/// ScenePosition 模式世界坐标。
		/// </summary>
		public Vector3 ScenePosition { get; private set; }

		/// <summary>
		/// ScenePosition 模式镂空尺寸。
		/// </summary>
		public Vector2 MaskSize { get; private set; }

		/// <summary>
		/// 镂空形状提示（默认 Auto：GGraph 按目标图形形状（矩形保持直角），普通控件默认圆角矩形（12px+8px 留边），无目标场景（Position/ScenePosition）为矩形）。
		/// </summary>
		public EGuidanceHoleShape HoleShape { get; set; }

		/// <summary>
		/// 圆角矩形镂空的圆角半径（目标坐标像素，HoleShape=RoundedRect 时生效）。
		/// </summary>
		public float HoleCornerRadius { get; set; }

		/// <summary>
		/// 引导完成回调（界面关闭/完成时触发一次）。
		/// </summary>
		public Action OnGuidanceCompleted { get; set; }

		/// <summary>
		/// 固定坐标模式。
		/// </summary>
		/// <param name="position">GRoot 全局坐标。</param>
		/// <returns>创建的引导参数。</returns>
		public static GuidanceData FromPosition(Vector2 position)
		{
			return new GuidanceData { Mode = EGuidanceMode.Position, Position = position };
		}

		/// <summary>
		/// 跟随 GObject 模式。
		/// </summary>
		/// <param name="target">要跟随的 GObject。</param>
		/// <returns>创建的引导参数。</returns>
		public static GuidanceData FromGObject(GObject target)
		{
			return new GuidanceData { Mode = EGuidanceMode.GObject, Target = target };
		}

		/// <summary>
		/// 界面组件路径模式。
		/// </summary>
		/// <param name="targetWindow">目标窗口名。</param>
		/// <param name="componentPath">组件路径。</param>
		/// <returns>创建的引导参数。</returns>
		public static GuidanceData FromViewURLPath(string targetWindow, string componentPath)
		{
			return new GuidanceData { Mode = EGuidanceMode.ViewURLPath, TargetWindow = targetWindow, ComponentPath = componentPath };
		}

		/// <summary>
		/// 场景世界坐标模式。
		/// </summary>
		/// <param name="scenePosition">目标世界坐标。</param>
		/// <param name="maskSize">镂空尺寸。</param>
		/// <returns>创建的引导参数。</returns>
		public static GuidanceData FromScenePosition(Vector3 scenePosition, Vector2 maskSize)
		{
			return new GuidanceData { Mode = EGuidanceMode.ScenePosition, ScenePosition = scenePosition, MaskSize = maskSize };
		}

		/// <summary>
		/// 跳转纯手指模式。
		/// </summary>
		/// <param name="targetWindow">目标窗口名。</param>
		/// <param name="componentPath">组件路径。</param>
		/// <returns>创建的引导参数。</returns>
		public static GuidanceData FromJump(string targetWindow, string componentPath)
		{
			return new GuidanceData { Mode = EGuidanceMode.Jump, TargetWindow = targetWindow, ComponentPath = componentPath };
		}
	}
}
