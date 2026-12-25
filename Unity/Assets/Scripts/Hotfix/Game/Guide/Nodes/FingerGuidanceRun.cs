using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.UI;
using Hotfix.Game.UI;
using Kurisu.AkiBT;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// 一轮手指引导。窗口回调只绑定本轮，节点重启后不会改写下一轮的状态。
	/// </summary>
	internal sealed class FingerGuidanceRun
	{
		/// <summary>
		/// 本轮开窗任务的取消令牌签发器。
		/// </summary>
		private readonly CancellationTokenIssuer m_runIssuer = new();

		/// <summary>
		/// 当前窗口绑定的引导参数。
		/// </summary>
		private GuidanceData m_data;

		/// <summary>
		/// 本轮等待节点读取的结果。
		/// </summary>
		private Status m_status = Status.Running;

		/// <summary>
		/// 首次更新启动引导，后续更新等待窗口完成并取走结果。
		/// </summary>
		/// <param name="current">节点当前持有的引导。</param>
		/// <param name="createData">按节点配置创建本轮引导参数。</param>
		/// <returns>本次更新的节点状态。</returns>
		internal static Status Tick(ref FingerGuidanceRun current, Func<UIModule, GuidanceData> createData)
		{
			if (current == null)
			{
				current = new FingerGuidanceRun();
				current.OpenAsync(createData, current.m_runIssuer.Token).Forget();
				return Status.Running;
			}

			var status = current.m_status;
			if (status != Status.Running) Stop(ref current);
			return status;
		}

		/// <summary>
		/// 先解除节点对本轮的引用，避免取消时的同步回调覆盖新一轮。
		/// </summary>
		/// <param name="current">节点当前持有的引导。</param>
		internal static void Stop(ref FingerGuidanceRun current)
		{
			var run = current;
			if (run == null) return;

			current = null;
			run.m_runIssuer.Cancel();
			if (run.m_data != null) run.m_data.OnGuidanceCompleted = null;
			run.m_runIssuer.Dispose();
		}

		/// <summary>
		/// 关闭上一次提示，打开本轮的手指引导窗口。
		/// </summary>
		/// <param name="createData">按节点配置创建本轮引导参数。</param>
		/// <param name="token">本轮引导的取消令牌。</param>
		/// <returns>引导窗口打开任务。</returns>
		private async UniTask OpenAsync(Func<UIModule, GuidanceData> createData, CancellationToken token)
		{
			try
			{
				var uiModule = ModuleManager.GetModule<UIModule>();
				var data     = uiModule == null ? null : createData(uiModule);
				if (token.IsCancellationRequested) return;
				if (data == null)
				{
					m_status = Status.Failure;
					return;
				}

				m_data                   = data;
				data.IsWeak              = ModuleManager.GetModule<GuideModule>()?.IsCurrentGuideWeak ?? false;
				data.OnGuidanceCompleted = OnGuidanceCompleted;

				// 关闭旧窗口会同步触发回调，本轮可能在回调里被中止。
				if (uiModule.Get<WinGuidance>() != null) uiModule.CloseNow<WinGuidance>();
				if (token.IsCancellationRequested) return;

				var win = await uiModule.OpenAsync<WinGuidance>(data);
				if (token.IsCancellationRequested)
				{
					// 窗口可能已被下一轮复用，只有参数和登记实例都匹配时才能关闭。
					if (win != null && ReferenceEquals(win.UserData, data) && ReferenceEquals(uiModule.Get<WinGuidance>(), win))
					{
						uiModule.Close(win);
					}
					return;
				}

				if (win != null || m_status != Status.Running) return;
				m_status = Status.Failure;
				FuLogger.LogWarning($"打开 WinGuidance 失败，节点：{createData.Target}");
			}
			catch (Exception e)
			{
				if (token.IsCancellationRequested || m_status != Status.Running) return;
				m_status = Status.Failure;
				FuLogger.LogError($"手指引导打开异常，节点：{createData.Target}，原因：{e.Message}");
			}
		}

		/// <summary>
		/// 只接收本轮尚未结束时的完成通知。
		/// </summary>
		private void OnGuidanceCompleted()
		{
			if (m_runIssuer.Token.IsCancellationRequested || m_status != Status.Running) return;
			m_status = Status.Success;
		}
	}
}
