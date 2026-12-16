using System;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.UI;
using Hotfix.Game.UI;
using Kurisu.AkiBT;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// 按秒延时等待节点：强制引导期间打开 WinWaitSecondsMask 阻挡下层点击，等待结束/中止时关闭。
	/// </summary>
	[AkiGroup("引导")]
	[AkiLabel("引导/等待秒")]
	[AkiInfo("等待指定秒数；强制引导期间用 WinWaitSecondsMask 阻挡下层点击（存在 WinGuidance 时跳过）")]
	public sealed class WaitSecondsAction : Kurisu.AkiBT.Action
	{
		/// <summary>
		/// 阻挡遮罩窗口名。
		/// </summary>
		private const string BLOCKER_WIN_NAME = "WinWaitSecondsMask";

		/// <summary>
		/// 等待秒数。
		/// </summary>
		public SharedFloat seconds;

		/// <summary>
		/// 开始时间（unscaledTime）。
		/// </summary>
		private float m_startTime;

		/// <summary>
		/// 是否已开始计时。
		/// </summary>
		private bool m_started;

		/// <summary>
		/// 当前是否在阻挡下层点击。
		/// </summary>
		private bool m_blocking;

		/// <summary>
		/// 遮罩异步打开请求是否进行中。
		/// </summary>
		private bool m_opening;

		/// <summary>
		/// 遮罩异步打开生命周期签发器。
		/// </summary>
		private CancellationTokenIssuer m_issuer;

		/// <summary>
		/// 节点驱动。
		/// </summary>
		/// <returns>执行状态。</returns>
		protected override Status OnUpdate()
		{
			if (!m_started)
			{
				m_started = true;
				m_startTime = Time.unscaledTime;
				StartBlocking();
				return Status.Running;
			}
			var elapsed = Time.unscaledTime - m_startTime;
			if (elapsed < seconds.Value) return Status.Running;
			StopBlocking();
			m_started = false;
			return Status.Success;
		}

		/// <summary>
		/// 强制引导且当前无引导窗口时打开全局阻挡遮罩。
		/// </summary>
		private void StartBlocking()
		{
			var guideModule = ModuleManager.GetModule<GuideModule>();
			if (guideModule == null || !guideModule.IsGuiding || guideModule.IsCurrentGuideWeak) return;
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return;
			// WinGuidance 靠反向遮罩镂空透传点击，存在时不可叠加可触摸的全局遮罩
			if (uiModule.Get("WinGuidance") != null) return;
			m_blocking = true;
			m_issuer?.Dispose();
			m_issuer = new CancellationTokenIssuer();
			if (m_opening) return;
			m_opening = true;
			OpenBlockerAsync(m_issuer).Forget();
		}

		/// <summary>
		/// 异步打开阻挡遮罩；若打开完成前已结束则立即关闭。
		/// </summary>
		/// <param name="issuer">本次打开的生命周期签发器。</param>
		/// <returns>无返回值的异步任务。</returns>
		private async UniTaskVoid OpenBlockerAsync(CancellationTokenIssuer issuer)
		{
			try
			{
				var uiModule = ModuleManager.GetModule<UIModule>();
				if (uiModule == null) { m_opening = false; return; }
				if (uiModule.Get(BLOCKER_WIN_NAME) != null) { m_opening = false; return; }
				var win = await uiModule.OpenAsync<WinWaitSecondsMask>();
				m_opening = false;
				if (win != null && !m_blocking) uiModule.CloseNow(win);
			}
			catch (Exception e)
			{
				m_opening = false;
				FuLogger.LogError($"引导等待遮罩打开异常：{e.Message}");
			}
		}

		/// <summary>
		/// 关闭阻挡遮罩并取消未完成的打开请求。
		/// </summary>
		private void StopBlocking()
		{
			if (!m_blocking) return;
			m_blocking = false;
			m_issuer?.Cancel();
			var uiModule = ModuleManager.GetModule<UIModule>();
			if (uiModule == null) return;
			var win = uiModule.Get(BLOCKER_WIN_NAME);
			if (win != null) uiModule.CloseNow(win);
		}

		/// <summary>
		/// 中止：关闭阻挡并复位计时。
		/// </summary>
		public override void Abort()
		{
			StopBlocking();
			m_started = false;
		}

		/// <summary>
		/// 释放：关闭阻挡并释放签发器。
		/// </summary>
		public override void Dispose()
		{
			StopBlocking();
			m_issuer?.Dispose();
			m_issuer = null;
			base.Dispose();
		}
	}
}
