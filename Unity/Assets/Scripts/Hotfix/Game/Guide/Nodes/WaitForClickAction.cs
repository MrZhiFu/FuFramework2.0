using FairyGUI;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Game.Guide;
using Kurisu.AkiBT;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide.Nodes
{
	/// <summary>
	/// 等待点击节点：找到目标组件后监听其点击，点击后完成。
	/// </summary>
	[AkiGroup("引导")]
	[AkiLabel("引导/等待点击")]
	[AkiInfo("等待指定窗口内组件路径的目标被点击")]
	public sealed class WaitForClickAction : Action
	{
		/// <summary>
		/// 目标窗口名。
		/// </summary>
		public SharedString targetWindow;

		/// <summary>
		/// 目标组件路径。
		/// </summary>
		public SharedString componentPath;

		/// <summary>
		/// 是否已点击完成。
		/// </summary>
		private bool m_done;

		/// <summary>
		/// 已绑定的目标组件。
		/// </summary>
		private GObject m_target;

		/// <summary>
		/// 上次解析的组件路径。
		/// </summary>
		private string m_parsedPath;

		/// <summary>
		/// 解析后的组件路径分段（每段只解析一次，避免每帧 Split 分配垃圾）。
		/// </summary>
		private string[] m_pathSegments;

		/// <summary>
		/// 节点驱动：每帧查找目标，找到后订阅点击。
		/// </summary>
		/// <returns>节点状态。</returns>
		protected override Status OnUpdate()
		{
			if (m_done)
			{
				Cleanup();
				return Status.Success;
			}
			if (m_target == null || m_target.isDisposed)
			{
				UnbindTarget();
				var uiModule = ModuleManager.GetModule<UIModule>();
				if (uiModule == null) return Status.Running;
				var winName = targetWindow.Value;
				if (string.IsNullOrEmpty(winName)) return Status.Running;
				var win = uiModule.Get(winName);
				if (win == null) return Status.Running;
				var path = componentPath.Value;
				if (!object.ReferenceEquals(m_parsedPath, path))
				{
					m_parsedPath = path;
					m_pathSegments = GuiPathFinder.ParsePath(path);
				}
				m_target = GuiPathFinder.Find(win.WinUI, m_pathSegments);
				if (m_target == null) return Status.Running;
				m_target.onClick.Add(OnTargetClicked);
			}
			return Status.Running;
		}

		/// <summary>
		/// 目标点击回调。
		/// </summary>
		private void OnTargetClicked()
		{
			m_done = true;
		}

		/// <summary>
		/// 中止：解绑并复位。
		/// </summary>
		public override void Abort()
		{
			Cleanup();
		}

		/// <summary>
		/// 释放：解绑监听并清空状态。
		/// </summary>
		public override void Dispose()
		{
			Cleanup();
			base.Dispose();
		}

		/// <summary>
		/// 解绑目标监听并清空状态。
		/// </summary>
		private void Cleanup()
		{
			UnbindTarget();
			m_done = false;
			m_parsedPath = null;
			m_pathSegments = null;
		}

		/// <summary>
		/// 解绑目标监听：已销毁目标不再回调 Remove，仅清空引用。
		/// </summary>
		private void UnbindTarget()
		{
			var target = m_target;
			m_target = null;
			if (target == null || target.isDisposed) return;
			target.onClick.Remove(OnTargetClicked);
		}
	}
}
