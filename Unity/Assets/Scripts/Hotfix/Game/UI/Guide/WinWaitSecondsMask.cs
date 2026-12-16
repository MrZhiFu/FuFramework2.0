using Hotfix.Framework.UI;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 秒等待引导遮罩界面：全屏透明可触摸，仅由 WaitSecondsAction 在强制引导等待期间开启/关闭，用于阻挡下层 UI 点击。
	/// 限制：不可与 WinGuidance 同时可触摸（WinGuidance 依赖反向遮罩镂空透传点击）。
	/// </summary>
	public partial class WinWaitSecondsMask : WinBase
	{
		/// <summary>
		/// 界面初始化。
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
		}

		/// <summary>
		/// 界面打开。
		/// </summary>
		protected override void OnOpen() { }

		/// <summary>
		/// 界面关闭。
		/// </summary>
		protected override void OnClose() { }

		/// <summary>
		/// 界面销毁。
		/// </summary>
		protected override void OnDispose() { }
	}
}
