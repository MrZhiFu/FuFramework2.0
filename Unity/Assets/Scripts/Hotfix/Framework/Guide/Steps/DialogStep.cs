using Hotfix.Game.Config;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 对话引导步骤：执行对话，完成后移除。
	/// </summary>
	public class DialogStep : BaseStep
	{
		/// <summary>
		/// 执行步骤。
		/// 失败路径与 ClickUIStep 同款走 ForceNextStep()（而不是静默 return）：本步状态已由基类 Execute()
		/// 置为 Executing，静默返回会让步骤永久停在 Executing——既不再有人推进（引导静默死锁），也不会被回收。
		/// </summary>
		protected override void OnExecute()
		{
			base.OnExecute();

			// 判空引导动作执行器：缺少执行器时跳过该步骤，交由引导模块推进下一步
			if (GuideAction == null)
			{
				FuLogger.LogWarning($"步骤 {StepInfo.Id} 无法执行：引导动作执行器为null，跳过该步骤");
				ModuleManager.GetModule<GuideModule>()?.ForceNextStep();
				return;
			}

			GuideAction.DoDialogGuide(StepInfo.DialogContent, Complete);
		}

		protected override void OnComplete()
		{
			// 与 ClickUIStep.OnComplete / WaitStep 一致，用 ?. 空判
			GuideAction?.EndDialogGuide();
			base.OnComplete();
		}

		/// <summary>
		/// 步骤取消。
		/// 覆写原因：DoDialogGuide 把本步骤的 Complete 作为 onConfirm 存进了 WinDialogGuide.m_onConfirm，
		/// 而基类 Cancel() 只调 OnCancel()、不经过 Clear()；SkipCurrentStep / JumpToStep / ForceNextStep /
		/// GoToPreviousStep / InterruptGuide 取消本步骤后，对话框（及其持有的 onConfirm）仍然存活，
		/// 玩家点确认会驱动「已取消的步骤」调 Complete()（StepInfo 已失效则 NRE，实例被复用则 ABA 跳错步）。
		/// 故这里与 ClickUIStep.OnCancel 同款：结束对话引导（关闭 WinDialogGuide，随 OnDispose 清空 m_onConfirm）。
		/// </summary>
		protected override void OnCancel()
		{
			GuideAction?.EndDialogGuide();
			base.OnCancel();
		}

		/// <summary>
		/// 清理步骤。
		/// 覆写原因：基类 Clear() 只置空 StepInfo，不会结束对话引导。步骤回池后 WinDialogGuide 仍可能持有
		/// 指向本实例的 onConfirm（同一池对象被复用时会驱动错误引导），故补上引导结束，与 OnCancel 口径一致。
		/// </summary>
		public override void Clear()
		{
			GuideAction?.EndDialogGuide();
			base.Clear();
		}

		/// <summary>
		/// 创建对话引导步骤实例
		/// </summary>
		/// <param name="stepInfo">步骤数据信息</param>
		public static DialogStep Create(GuideStep stepInfo)
		{
			var step = ReferencePool.Acquire<DialogStep>();
			step.StepInfo = stepInfo;
			return step;
		}
	}
}