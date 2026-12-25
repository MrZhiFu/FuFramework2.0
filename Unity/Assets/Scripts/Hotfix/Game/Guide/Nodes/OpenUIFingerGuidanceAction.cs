using System;
using Hotfix.Framework.UI;
using Kurisu.AkiBT;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// UI 手指引导节点（ViewURLPath 模式）：按窗口名+组件路径定位，点击目标完成。
	/// </summary>
	[AkiGroup("引导")]
	[AkiLabel("引导/UI手指引导")]
	[AkiInfo("按界面+组件路径定位目标；强制引导镂空并等待玩家点击目标，弱引导透传任意点击结束")]
	public sealed class OpenUIFingerGuidanceAction : Kurisu.AkiBT.Action
	{
		/// <summary>
		/// 目标窗口名（WinName，如 WinMain）。
		/// </summary>
		public SharedString targetWindow;

		/// <summary>
		/// 目标组件路径（/ 分段，数字段按列表索引）。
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
			var data = GuidanceData.FromViewURLPath(targetWindow.Value, componentPath.Value);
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
