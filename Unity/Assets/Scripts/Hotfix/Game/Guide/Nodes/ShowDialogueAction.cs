using System;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Guide;
using Hotfix.Game.UI;
using Kurisu.AkiBT;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// 显示对话节点：按起始对话句 Id 播放整条对话链，播完完成。
	/// </summary>
	[AkiGroup("引导")]
	[AkiLabel("引导/显示对话")]
	[AkiInfo("打开对话界面逐字播放指定对话链（NextId 串联），点击推进到结束")]
	public sealed class ShowDialogueAction : Kurisu.AkiBT.Action
	{
		/// <summary>
		/// 起始对话句 Id（TbDialogue 主键）。
		/// </summary>
		public SharedInt dialogueId;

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
		/// 打开/接管对话界面。
		/// </summary>
		/// <returns>无返回值的异步任务。</returns>
		private async UniTaskVoid OpenAsync()
		{
			try
			{
				var data = DialogueData.From(dialogueId.Value);
				data.OnDialogueCompleted = OnDialogueCompleted;
				var uiModule = ModuleManager.GetModule<UIModule>();
				if (uiModule == null)
				{
					m_success = false;
					m_done = true;
					return;
				}
				var existing = uiModule.Get<WinDialogue>();
				if (existing != null)
				{
					existing.Restart(data);
					return;
				}
				var win = await uiModule.OpenAsync<WinDialogue>(data);
				if (m_aborted || m_issuer == null || m_issuer.Token.IsCancellationRequested)
				{
					if (win != null) uiModule.Close(win);
					return;
				}
				if (win == null)
				{
					FuLogger.LogWarning("打开 WinDialogue 失败");
					m_success = false;
					m_done = true;
				}
			}
			catch (Exception e)
			{
				FuLogger.LogError($"显示对话异常：{e.Message}");
				m_success = false;
				m_done = true;
			}
		}

		/// <summary>
		/// 对话链播完回调。
		/// </summary>
		private void OnDialogueCompleted()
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
