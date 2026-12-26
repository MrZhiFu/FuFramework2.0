// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 界面变体收集器的输入和输出。
	/// </summary>
	public sealed partial class UIShaderVariants
	{
		/// <summary>
		/// FairyGUI 运行时内置的界面着色器。
		/// </summary>
		private const string FGUI_FOLDER = "Assets/3rdPlugins/FairyGUI/Resources/Shaders";

		/// <summary>
		/// 背板显示与离屏计算共用的着色器。
		/// </summary>
		private const string BLUR_PATH = "Assets/Bundles/Shader/UIBlurBackground.shader";

		/// <summary>
		/// 由启动场景直接引用的集合。
		/// </summary>
		internal const string COLLECTION_PATH = "Assets/Rendering/UI.shadervariants";

		/// <summary>
		/// 变体收集入口。
		/// </summary>
		private const string COLLECT_MENU = "FuFramework/渲染/收集界面着色器变体";

		/// <summary>
		/// 只展开项目界面着色器声明的互斥关键字组。
		/// </summary>
		private const string KEYWORD_PATTERN = @"^\s*#pragma\s+multi_compile(?:_local)?\s+([^/]+)";
	}
}
