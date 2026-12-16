using FairyGUI;
using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Config;
using Hotfix.Game.Guide;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 引导对话界面：逐字显示、点击推进（打字中显示全文，显示完下一句），支持 NextId 对话链与左右立绘。
	/// </summary>
	public partial class WinDialogue : WinBase
	{
		/// <summary>
		/// 逐字速度（字/秒）。
		/// </summary>
		private const float TYPEWRITER_CHARS_PER_SECOND = 30f;

		/// <summary>
		/// 对话参数。
		/// </summary>
		private DialogueData m_data;

		/// <summary>
		/// 当前对话句配置。
		/// </summary>
		private Dialogue m_current;

		/// <summary>
		/// 已显示字符数（浮点累计）。
		/// </summary>
		private float m_visibleChars;

		/// <summary>
		/// 是否正在逐字。
		/// </summary>
		private bool m_typing;

		/// <summary>
		/// 当前句完整文本。
		/// </summary>
		private string m_fullText = string.Empty;

		/// <summary>
		/// 回调是否已通知。
		/// </summary>
		private bool m_callbackInvoked;

		/// <summary>
		/// 正文文本组件缓存。
		/// </summary>
		private GTextField m_contentField;

		/// <summary>
		/// 上一帧已显示的字符数（仅在变化时更新文本）。
		/// </summary>
		private int m_lastVisible = -1;

		/// <summary>
		/// 界面初始化。
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			m_contentField = GetChild("_txtContent") as GTextField;
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// UI 事件初始化：整屏点击区推进。
		/// </summary>
		private void InitUIEvent()
		{
			var btnNext = GetChild("_btnNext");
			if (btnNext != null)
			{
				AddUIListener(btnNext.onClick, OnBtnNextClick);
			}
		}

		/// <summary>
		/// 逻辑事件初始化（无）。
		/// </summary>
		private void InitEvent() { }

		/// <summary>
		/// 界面打开：按参数播第一句。
		/// </summary>
		protected override void OnOpen()
		{
			m_callbackInvoked = false;
			m_data = UserData as DialogueData;
			if (m_data == null)
			{
				FuLogger.LogError("WinDialogue 缺少 DialogueData，直接关闭");
				CloseSelf();
				return;
			}
			BeginDialogue(m_data);
		}

		/// <summary>
		/// 外部接管：先结算旧回调（解除旧节点 Running），再重置状态播放新对话链。
		/// </summary>
		/// <param name="data">新的对话参数。</param>
		public void Restart(DialogueData data)
		{
			InvokeCallback();
			m_callbackInvoked = false;
			m_data = data;
			BeginDialogue(data);
		}

		/// <summary>
		/// 按起始句 Id 查找配置并渲染第一句。
		/// </summary>
		/// <param name="data">要播放的对话参数。</param>
		private void BeginDialogue(DialogueData data)
		{
			if (data == null)
			{
				CloseSelf();
				return;
			}
			var table = ModuleManager.GetModule<ConfigModule>()?.GetConfig<TbDialogue>();
			var config = table?.Get(data.DialogueId);
			if (config == null)
			{
				FuLogger.LogError($"对话配置 {data.DialogueId} 不存在");
				CompleteDialogue();
				return;
			}
			RenderLine(config);
		}

		/// <summary>
		/// 渲染一句对话：重置逐字、文本、立绘左右。
		/// </summary>
		/// <param name="config">当前对话句配置。</param>
		private void RenderLine(Dialogue config)
		{
			m_current = config;
			m_fullText = config.Text ?? string.Empty;
			m_visibleChars = 0f;
			m_lastVisible = 0;
			m_typing = m_fullText.Length > 0;
			if (m_contentField != null) m_contentField.text = m_typing ? string.Empty : m_fullText;
			var nameField = GetChild("_txtName") as GTextField;
			if (nameField != null) nameField.text = string.Empty;
			var left = GetChild("_loaderBustLeft") as GLoader;
			var right = GetChild("_loaderBustRight") as GLoader;
			var showLeft = config.Position == EDialoguePosition.Left;
			var portrait = config.Portrait ?? string.Empty;
			if (left != null)
			{
				left.visible = showLeft;
				left.url = showLeft ? portrait : string.Empty;
			}
			if (right != null)
			{
				right.visible = !showLeft;
				right.url = showLeft ? string.Empty : portrait;
			}
		}

		/// <summary>
		/// 每帧推进逐字显示。
		/// </summary>
		/// <param name="deltaTime">本帧缩放时间间隔（秒）。</param>
		/// <param name="unscaledDeltaTime">本帧不受时间缩放影响的时间间隔（秒）。</param>
		protected override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			if (!m_typing || m_current == null) return;
			m_visibleChars += unscaledDeltaTime * TYPEWRITER_CHARS_PER_SECOND;
			var visible = Mathf.Min(m_fullText.Length, Mathf.FloorToInt(m_visibleChars));
			if (visible != m_lastVisible)
			{
				m_lastVisible = visible;
				if (m_contentField != null) m_contentField.text = m_fullText.Substring(0, visible);
			}
			if (visible >= m_fullText.Length)
			{
				m_typing = false;
				if (m_contentField != null) m_contentField.text = m_fullText;
			}
		}

		/// <summary>
		/// 点击推进：打字中→显示全文；显示完→下一句或结束。
		/// </summary>
		/// <param name="ctx">FairyGUI 事件上下文。</param>
		private void OnBtnNextClick(EventContext ctx)
		{
			if (m_current == null) return;
			if (m_typing)
			{
				m_typing = false;
				m_visibleChars = m_fullText.Length;
				m_lastVisible = m_fullText.Length;
				if (m_contentField != null) m_contentField.text = m_fullText;
				return;
			}
			if (m_current.NextId.HasValue && m_current.NextId.Value != 0)
			{
				var table = ModuleManager.GetModule<ConfigModule>()?.GetConfig<TbDialogue>();
				var next = table?.Get(m_current.NextId.Value);
				if (next == null)
				{
					FuLogger.LogError($"对话 {m_current.NextId.Value} 不存在，结束对话");
					CompleteDialogue();
					return;
				}
				RenderLine(next);
				return;
			}
			CompleteDialogue();
		}

		/// <summary>
		/// 播放结束：通知回调并关闭界面。
		/// </summary>
		private void CompleteDialogue()
		{
			InvokeCallback();
			CloseSelf();
		}

		/// <summary>
		/// 界面关闭：兜底通知回调。
		/// </summary>
		protected override void OnClose()
		{
			InvokeCallback();
		}

		/// <summary>
		/// 界面销毁：兜底通知回调并清理引用。
		/// </summary>
		protected override void OnDispose()
		{
			InvokeCallback();
			m_data = null;
			m_current = null;
			m_fullText = string.Empty;
		}

		/// <summary>
		/// 幂等通知完成回调。
		/// </summary>
		private void InvokeCallback()
		{
			if (m_callbackInvoked) return;
			m_callbackInvoked = true;
			var callback = m_data?.OnDialogueCompleted;
			if (m_data != null) m_data.OnDialogueCompleted = null;
			callback?.Invoke();
		}
	}
}
