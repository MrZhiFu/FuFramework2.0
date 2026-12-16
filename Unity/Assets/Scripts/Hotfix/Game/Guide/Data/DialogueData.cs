using System;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide
{
	/// <summary>引导对话界面（WinDialogue）参数对象。</summary>
	public sealed class DialogueData
	{
		/// <summary>起始对话句 Id。</summary>
		public int DialogueId { get; private set; }
		/// <summary>对话链播完回调。</summary>
		public Action OnDialogueCompleted { get; set; }

		/// <summary>按起始句 Id 创建参数。</summary>
		public static DialogueData From(int dialogueId)
		{
			return new DialogueData { DialogueId = dialogueId };
		}
	}
}
