using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 热更新程序集编译选项帮助类。
	/// 功能：
	///     1. 移除热更新程序集的编辑器编译指令。
	///     2. 增加热更新程序集的编辑器编译指令。
	/// 用途：
	///     手动修复残留状态——编辑器被强杀后 Hotfix.asmdef 可能遗留 excludePlatforms=Editor 标记，
	///     导致编辑器内无法编译热更程序集；用"标记 Editor 环境可用"恢复。
	///     打包/编译流程内的自动标记与恢复由 BuildProductHelper 与 BuildHotfixHelper 自行完成，不经此菜单。
	/// </summary>
	public static class HotFixEditorCompilerHelper
	{
		/// <summary>
		/// 移除热更新程序集的编辑器编译指令
		/// </summary>
		[MenuItem("FuFramework/Build/标记HotFix.asmdef程序集在Editor环境下也可使用", false, FuMenuPriority.BUILD_ASMDEF_MARK_EDITOR_AVAILABLE)]
		public static void RemoveEditorInExcludePlatforms()
		{
			HotFixAssemblyDefinitionHelper.RemoveEditorInExcludePlatforms("Assets/Scripts/Hotfix/Hotfix.asmdef");
		}

		/// <summary>
		/// 增加热更新程序集的编辑器编译指令
		/// </summary>
		[MenuItem("FuFramework/Build/标记HotFix.asmdef程序集仅在非Editor环境(运行时)下使用", false, FuMenuPriority.BUILD_ASMDEF_MARK_RUNTIME_ONLY)]
		public static void AddEditorInExcludePlatforms()
		{
			HotFixAssemblyDefinitionHelper.AddEditorInExcludePlatforms("Assets/Scripts/Hotfix/Hotfix.asmdef");
		}
	}
}
