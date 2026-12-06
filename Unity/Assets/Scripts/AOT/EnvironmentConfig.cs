using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 运行期选服策略。
	/// </summary>
	public enum EBuildSelectionPolicy
	{
		/// <summary>
		/// 构建期固定一台服务器。
		/// </summary>
		Fixed,

		/// <summary>
		/// 包内带服务器列表，运行期可选。
		/// </summary>
		RuntimeSelectable,
	}

	/// <summary>
	/// 启动期环境配置（构建期生成，AOT 在 YooAsset 初始化前经 Resources 加载）：
	/// 资源 CDN 根地址、当前服务器分类、选服策略。
	/// 服务器列表在 Hotfix 的 TbServer 表中，按当前分类过滤。
	/// </summary>
	public sealed class EnvironmentConfig : ScriptableObject
	{
		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_cdnRoot = string.Empty;

		/// <summary>
		/// 当前服务器分类（local / test / pre / production）。
		/// </summary>
		[SerializeField] private string m_activeCategory = string.Empty;

		/// <summary>
		/// 选服策略。
		/// </summary>
		[SerializeField] private EBuildSelectionPolicy m_selectionPolicy;

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		public string CdnRoot => m_cdnRoot;

		/// <summary>
		/// 当前服务器分类。
		/// </summary>
		public string ActiveCategory => m_activeCategory;

		/// <summary>
		/// 选服策略。
		/// </summary>
		public EBuildSelectionPolicy SelectionPolicy => m_selectionPolicy;

		/// <summary>
		/// 构建期写入当前环境配置。
		/// </summary>
		/// <param name="cdnRoot">资源 CDN 根地址。</param>
		/// <param name="activeCategory">当前服务器分类。</param>
		/// <param name="selectionPolicy">选服策略。</param>
		public void Configure(string cdnRoot, string activeCategory, EBuildSelectionPolicy selectionPolicy)
		{
			m_cdnRoot         = cdnRoot ?? string.Empty;
			m_activeCategory  = activeCategory ?? string.Empty;
			m_selectionPolicy = selectionPolicy;
		}
	}
}
