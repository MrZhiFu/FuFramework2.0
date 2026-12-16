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
				var uiModule = ModuleManager.GetModule<UIModule>();
				if (uiModule == null)
				{
					m_success = false;
					m_done = true;
					return;
				}
				GuidanceData data;
				if (mode == EGuidanceMode.GObject)
				{
					var winName = targetWindow.Value;
					var targetWin = string.IsNullOrEmpty(winName) ? null : uiModule.Get(winName);
					var target = targetWin?.WinUI != null ? GuiPathFinder.Find(targetWin.WinUI, componentPath.Value) : null;
					if (target == null)
					{
						FuLogger.LogWarning($"通用手指引导解析 GObject 目标失败：{targetWindow.Value}/{componentPath.Value}");
						m_success = false;
						m_done = true;
						return;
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
				data.IsWeak = ModuleManager.GetModule<GuideModule>()?.IsCurrentGuideWeak ?? false;
				data.OnGuidanceCompleted = OnGuidanceCompleted;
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
				FuLogger.LogError($"通用手指引导打开异常：{e.Message}");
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
