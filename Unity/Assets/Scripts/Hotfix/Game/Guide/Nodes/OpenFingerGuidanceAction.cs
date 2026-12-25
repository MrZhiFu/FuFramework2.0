using System;
using Hotfix.Framework.UI;
using Kurisu.AkiBT;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// 通用手指引导节点：固定坐标（Position）、跟随 GObject（GObject）或跳转纯手指（Jump）。
	/// </summary>
	[AkiGroup("引导")]
	[AkiLabel("引导/通用手指引导")]
	[AkiInfo("Position 模式按固定坐标显示手指；GObject 模式由窗口名+组件路径解析目标并跟随；Jump 模式按窗口名+组件路径显示跳转纯手指，任意点击结束")]
	public sealed class OpenFingerGuidanceAction : Kurisu.AkiBT.Action
	{
		/// <summary>
		/// 模式：Position（固定坐标）、GObject（跟随窗口组件）或 Jump（跳转纯手指）。
		/// </summary>
		public EGuidanceMode mode = EGuidanceMode.Position;

		/// <summary>
		/// Position 模式坐标。
		/// </summary>
		public SharedVector2 position;

		/// <summary>
		/// GObject / Jump 模式目标窗口名。
		/// </summary>
		public SharedString targetWindow;

		/// <summary>
		/// GObject / Jump 模式组件路径。
		/// </summary>
		public SharedString componentPath;

		/// <summary>
		/// 镂空形状提示：Auto 自动适配 GGraph 图形，Rect/Ellipse/RoundedRect 显式指定。
		/// </summary>
		public EGuidanceHoleShape holeShape = EGuidanceHoleShape.Auto;

		/// <summary>
		/// 圆角矩形镂空的圆角半径（holeShape=RoundedRect 时生效，目标坐标像素）。
		/// </summary>
		public SharedFloat holeCornerRadius;

		/// <summary>
		/// 当前轮的引导，结束或中止后释放。
		/// </summary>
		[NonSerialized] private FingerGuidanceRun m_run;

		/// <summary>
		/// 缓存参数创建委托，避免每帧创建。
		/// </summary>
		[NonSerialized] private Func<UIModule, GuidanceData> m_createData;

		/// <summary>
		/// 节点驱动。
		/// </summary>
		/// <returns>节点状态。</returns>
		protected override Status OnUpdate()
		{
			return FingerGuidanceRun.Tick(ref m_run, m_createData ??= CreateData);
		}

		/// <summary>
		/// 按节点配置创建本轮引导参数。
		/// </summary>
		/// <param name="uiModule">界面模块。</param>
		/// <returns>本轮引导参数。</returns>
		private GuidanceData CreateData(UIModule uiModule)
		{
			GuidanceData data;
			if (mode == EGuidanceMode.GObject)
			{
				var winName   = targetWindow.Value;
				var targetWin = string.IsNullOrEmpty(winName) ? null : uiModule.Get(winName);
				var target    = targetWin?.WinUI != null ? GuiPathFinder.Find(targetWin.WinUI, componentPath.Value) : null;
				if (target == null)
				{
					FuLogger.LogWarning($"通用手指引导解析 GObject 目标失败：{targetWindow.Value}/{componentPath.Value}");
					return null;
				}

				data = GuidanceData.FromGObject(target);
			}
			else if (mode == EGuidanceMode.Jump)
			{
				data = GuidanceData.FromJump(targetWindow.Value, componentPath.Value);
			}
			else
			{
				data = GuidanceData.FromPosition(position.Value);
			}

			ApplyHoleShape(data);
			return data;
		}

		/// <summary>
		/// 把节点的镂空形状提示写入引导参数。
		/// </summary>
		/// <param name="data">引导参数。</param>
		private void ApplyHoleShape(GuidanceData data)
		{
			data.HoleShape = holeShape;
			if (holeCornerRadius != null)
			{
				data.HoleCornerRadius = holeCornerRadius.Value;
			}
		}

		/// <summary>
		/// 中止本轮引导。
		/// </summary>
		public override void Abort()
		{
			FingerGuidanceRun.Stop(ref m_run);
		}

		/// <summary>
		/// 释放节点及本轮引导。
		/// </summary>
		public override void Dispose()
		{
			FingerGuidanceRun.Stop(ref m_run);
			base.Dispose();
		}
	}
}
