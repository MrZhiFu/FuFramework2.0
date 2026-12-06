using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 随运行环境变化的配置资产（环境、服务器地址、资源 CDN）。
	/// 三个环境各有一份，放在 Resources/GameSetting 下：
	/// <c>GameSettingConfig_Local</c> / <c>GameSettingConfig_Test</c> / <c>GameSettingConfig_Release</c>。
	/// 由 <see cref="GameSetting"/> 在启动时经 Resources 加载——此时 YooAsset 尚未初始化，不能走 YooAsset。
	/// </summary>
	public sealed class GameSettingConfig : ScriptableObject
	{
		/// <summary>
		/// 该配置对应的运行环境。
		/// </summary>
		[SerializeField] private EEnvironment m_environment = EEnvironment.Local;

		/// <summary>
		/// 该环境的服务器根地址（不含末尾斜杠）。
		/// </summary>
		[SerializeField] private string m_serverUrl = string.Empty;

		/// <summary>
		/// 该环境的 TCP 服务器地址（形如 tcp://host:port）。
		/// </summary>
		[SerializeField] private string m_serverTcpUrl = string.Empty;

		/// <summary>
		/// 该环境的资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_resCdnRootUrl = string.Empty;

		/// <summary>
		/// 该配置对应的运行环境。
		/// </summary>
		public EEnvironment Environment => m_environment;

		/// <summary>
		/// 该环境的服务器根地址（不含末尾斜杠）。
		/// </summary>
		public string ServerUrl => m_serverUrl;

		/// <summary>
		/// 该环境的 TCP 服务器地址（形如 tcp://host:port）。
		/// </summary>
		public string ServerTcpUrl => m_serverTcpUrl;

		/// <summary>
		/// 该环境的资源 CDN 根地址。
		/// </summary>
		public string ResCdnRootUrl => m_resCdnRootUrl;
	}
}
