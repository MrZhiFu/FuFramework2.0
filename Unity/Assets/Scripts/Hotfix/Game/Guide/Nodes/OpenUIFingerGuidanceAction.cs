using System;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.UI;
using Hotfix.Game.Guide;
using Hotfix.Game.UI;
using Kurisu.AkiBT;
using AOT.Framework.Core.Log;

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
		/// 是否已启动。
		/// </summary>
		private bool m_started;

		/// <summary>
		/// 是否完成。
		/// </summary>
		private bool m_done;

		/// <summary>
		/// 是否成功完成。
		/// </summary>
		private bool m_success;

		/// <summary>
		/// 是否被中止。
		/// </summary>
		private bool m_aborted;

		/// <summary>
		/// 节点级异步生命周期签发器。
		/// </summary>
		private CancellationTokenIssuer m_issuer;

		/// <summary>
		/// 节点驱动。
		/// </summary>
		/// <returns>节点状态。</returns>
		protected override Status OnUpdate()
		{
			if (m_started)
			{
				if (!m_done) return Status.Running;
				var success = m_success;
				ResetState();
				return success ? Status.Success : Status.Failure;
			}
			m_started = true;
			m_done = false;
			m_success = false;
			m_aborted = false;
			m_issuer?.Dispose();
			m_issuer = new CancellationTokenIssuer();
			OpenAsync().Forget();
			return Status.Running;
		}

		/// <summary>
		/// 打开手指引导界面。
		/// </summary>
		/// <returns>无返回值的异步任务。</returns>
		private async UniTaskVoid OpenAsync()
		{
			try
			{
				var data = GuidanceData.FromViewURLPath(targetWindow.Value, componentPath.Value);
				ApplyHoleShape(data);
				data.IsWeak = ModuleManager.GetModule<GuideModule>()?.IsCurrentGuideWeak ?? false;
				data.OnGuidanceCompleted = OnGuidanceCompleted;
				var uiModule = ModuleManager.GetModule<UIModule>();
				if (uiModule == null)
				{
					m_success = false;
					m_done = true;
					return;
				}
				var existing = uiModule.Get<WinGuidance>();
				if (existing != null) uiModule.CloseNow<WinGuidance>();
				var win = await uiModule.OpenAsync<WinGuidance>(data);
				if (m_aborted || m_issuer == null || m_issuer.Token.IsCancellationRequested)
				{
					if (win != null) uiModule.Close(win);
					return;
				}
				if (win == null)
				{
					FuLogger.LogWarning("打开 WinGuidance 失败");
					m_success = false;
					m_done = true;
				}
			}
			catch (Exception e)
			{
				FuLogger.LogError($"UI 手指引导打开异常：{e.Message}");
				m_success = false;
				m_done = true;
			}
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
		/// 界面完成回调。
		/// </summary>
		private void OnGuidanceCompleted()
		{
			m_success = true;
			m_done = true;
		}

		/// <summary>
		/// 中止：取消异步并复位。
		/// </summary>
		public override void Abort()
		{
			m_aborted = true;
			m_issuer?.Cancel();
			ResetState();
		}

		/// <summary>
		/// 释放：取消并释放签发器。
		/// </summary>
		public override void Dispose()
		{
			m_issuer?.Dispose();
			m_issuer = null;
			base.Dispose();
		}

		/// <summary>
		/// 复位状态机。
		/// </summary>
		private void ResetState()
		{
			m_started = false;
			m_done = false;
			m_success = false;
		}
	}
}
