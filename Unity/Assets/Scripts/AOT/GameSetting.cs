using System;
using AOT.Framework.Core.Log;
using UnityEngine;
using YooAsset;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 游戏全局配置（单例，挂载首个初始化场景并 DontDestroyOnLoad）：游戏基本设置（帧率/速度/后台运行/
	/// 禁止休眠）、资源系统配置（YooAsset 运行模式/下载参数）、本地存储配置（自动保存/加密）；
	/// 随环境变化的环境/服务器地址/CDN 从 Resources 下的 <see cref="GameSettingConfig"/> 资产读取；
	/// 并提供游戏暂停/恢复/速度重置。
	/// </summary>
	public class GameSetting : MonoBehaviour
	{
		/// <summary>
		/// 单例实例。
		/// </summary>
		public static GameSetting Instance { get; private set; }

		#region 运行时配置

		/// <summary>
		/// 运行时配置（环境/服务器地址/CDN），在 <see cref="Awake"/> 中经 Resources 加载，不参与序列化。
		/// </summary>
		private GameSettingConfig m_config;

		#endregion

		#region 游戏基本设置

		/// <summary>
		/// 游戏帧率。
		/// </summary>
		[SerializeField] private int m_frameRate = 30;

		/// <summary>
		/// 游戏速度。
		/// </summary>
		[SerializeField] private float m_gameSpeed = 1f;

		/// <summary>
		/// 是否允许后台运行。
		/// </summary>
		[SerializeField] private bool m_runInBackground = true;

		/// <summary>
		/// 是否禁止休眠。
		/// </summary>
		[SerializeField] private bool m_neverSleep = true;

		/// <summary>
		/// 是否开启引导。
		/// </summary>
		[SerializeField] private bool m_openGuide = true;

		#endregion

		#region 资源系统配置

		/// <summary>
		/// 资源运行模式覆盖（特殊调试用）。
		/// <see cref="EPlayMode.None"/> 表示按平台自动选择：编辑器 EditorSimulate、WebGL WebPlayMode、其余 OfflinePlayMode（读 StreamingAssets）。
		/// </summary>
		[SerializeField] private EPlayMode m_playModeOverride = EPlayMode.None;

		/// <summary>
		/// 默认资源包名称。
		/// </summary>
		[SerializeField] private string m_defaultPackageName = "DefaultPackage";

		/// <summary>
		/// 资源下载最大并发数量。
		/// </summary>
		[SerializeField] private int m_downloadingMaxNum = 10;

		/// <summary>
		/// 资源下载失败重试次数。
		/// </summary>
		[SerializeField] private int m_failedTryAgainNum = 3;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒）。
		/// </summary>
		[SerializeField] private int m_asyncSystemMaxSlicePerFrame = 30;

		#endregion

		#region 本地数据存储系统配置

		/// <summary>
		/// 是否启用自动保存。
		/// </summary>
		[SerializeField] private bool m_enableAutoSave = true;

		/// <summary>
		/// 自动保存间隔（秒）。
		/// </summary>
		[SerializeField] private float m_autoSaveInterval = 300f;

		/// <summary>
		/// 是否启用加密。
		/// </summary>
		[SerializeField] private bool m_enableEncrypt = false;

		/// <summary>
		/// 加密密钥。
		/// </summary>
		[SerializeField] private string m_encryptKey = "FuFrameworkStorageKey";

		#endregion

		#region 服务器配置

		/// <summary>
		/// 是否已就"服务器地址未配置"报过错，避免每次取地址都刷一条日志。
		/// </summary>
		private bool m_warnedMissingServerUrl;

		/// <summary>
		/// 是否已就"服务器 TCP 地址未配置"报过错，避免每次取地址都刷一条日志。
		/// </summary>
		private bool m_warnedMissingServerTcpUrl;

		#endregion

		/// <summary>
		/// 游戏暂停之前的速度。
		/// </summary>
		private float m_gameSpeedBeforePause = 1f;

		#region 游戏基本设置属性

		/// <summary>
		/// 获取或设置游戏帧率。
		/// </summary>
		public int FrameRate
		{
			get => m_frameRate;
			set => Application.targetFrameRate = m_frameRate = value;
		}

		/// <summary>
		/// 获取或设置游戏速度。
		/// </summary>
		public float GameSpeed
		{
			get => m_gameSpeed;
			set => Time.timeScale = m_gameSpeed = value >= 0f ? value : 0f;
		}

		/// <summary>
		/// 获取游戏是否暂停。
		/// </summary>
		public bool IsGamePaused => m_gameSpeed <= 0f;

		/// <summary>
		/// 获取是否正常游戏速度。
		/// </summary>
		public bool IsNormalGameSpeed => Mathf.Approximately(m_gameSpeed, 1f);

		/// <summary>
		/// 获取或设置是否允许后台运行。
		/// </summary>
		public bool RunInBackground
		{
			get => m_runInBackground;
			set => Application.runInBackground = m_runInBackground = value;
		}

		/// <summary>
		/// 获取或设置是否禁止休眠。
		/// </summary>
		public bool NeverSleep
		{
			get => m_neverSleep;
			set
			{
				m_neverSleep        = value;
				Screen.sleepTimeout = value ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
			}
		}

		/// <summary>
		/// 获取或设置是否开启引导。
		/// </summary>
		public bool OpenGuide
		{
			get => m_openGuide;
			set => m_openGuide = value;
		}

		#endregion

		#region 资源系统配置属性

		/// <summary>
		/// 资源运行模式：优先使用 Inspector 的覆盖值，未覆盖时按平台自动选择。
		/// </summary>
		public EPlayMode PlayMode
		{
			get
			{
				if (m_playModeOverride != EPlayMode.None) return m_playModeOverride;
#if UNITY_EDITOR
				return EPlayMode.EditorSimulateMode;
#elif UNITY_WEBGL
				return EPlayMode.WebPlayMode;
#elif BUILD_SCOPE_EMPTY_PKG
				// EmptyPkg 空包：内置目录没有 bundle，必须从 CDN 联机更新，资源全部走 Sandbox。
				return EPlayMode.HostPlayMode;
#else
				// 与项目既有出包方式一致：设备读 StreamingAssets 内置资源（构建资源包时已拷入），不依赖 CDN。
				// 需要联机热更（HostPlay）时通过 m_playModeOverride 临时切换。
				return EPlayMode.OfflinePlayMode;
#endif
			}
		}

		/// <summary>
		/// 默认资源包名称。
		/// </summary>
		public string DefaultPackageName => m_defaultPackageName;

		/// <summary>
		/// 资源下载最大并发数量。
		/// </summary>
		public int DownloadingMaxNum => m_downloadingMaxNum;

		/// <summary>
		/// 资源下载失败重试次数。
		/// </summary>
		public int FailedTryAgainNum => m_failedTryAgainNum;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒）。
		/// </summary>
		public int AsyncSystemMaxSlicePerFrame => m_asyncSystemMaxSlicePerFrame;

		/// <summary>
		/// 资源 CDN 根地址（来自运行时配置，未加载时为空串）。
		/// </summary>
		public string ResCdnRootRootURL => m_config != null ? m_config.ResCdnRootUrl : string.Empty;

		#endregion

		#region 本地数据存储系统配置属性

		/// <summary>
		/// 是否启用自动保存。
		/// </summary>
		public bool EnableAutoSave => m_enableAutoSave;

		/// <summary>
		/// 自动保存间隔（秒）。
		/// </summary>
		public float AutoSaveInterval => m_autoSaveInterval;

		/// <summary>
		/// 是否启用加密。
		/// </summary>
		public bool EnableEncrypt => m_enableEncrypt;

		/// <summary>
		/// 加密密钥。
		/// </summary>
		public string EncryptKey => m_encryptKey;

		#endregion

		#region 服务器配置属性

		/// <summary>
		/// 当前运行环境（来自运行时配置，未加载时为 Local）。
		/// </summary>
		public EEnvironment Environment => m_config != null ? m_config.Environment : EEnvironment.Local;

		/// <summary>
		/// 当前环境对应的服务器根地址（不含末尾斜杠）。
		/// 配置地址为空时：编辑器与 Development 构建回落到本地配置的地址（方便调试）；
		/// 正式包不回落到本地，返回空串并报错——避免正式包静默连 127.0.0.1 导致"全员登录失败且看不出原因"。
		/// </summary>
		public string ServerUrl
		{
			get
			{
				var url = m_config != null ? m_config.ServerUrl : string.Empty;
				if (!string.IsNullOrEmpty(url)) return url;

				// 编辑器与 Development 构建：回落到本地配置的地址，调试时只填一个地址就够
				if (Application.isEditor || UnityEngine.Debug.isDebugBuild)
				{
					return GetLocalConfigServerUrl();
				}

				// 正式包：绝不回落，只报一次错
				if (!m_warnedMissingServerUrl)
				{
					m_warnedMissingServerUrl = true;
					FuLogger.LogError($"{Environment} 环境未配置服务器地址，正式包不会回落到本地地址，请在 Resources/GameSetting 下的配置资产中填写。");
				}
				return string.Empty;
			}
		}

		/// <summary>
		/// 当前环境对应的 TCP 服务器地址（形如 tcp://host:port）。
		/// 回落语义与 <see cref="ServerUrl"/> 一致：配置为空时编辑器与 Development 构建回落本地配置；
		/// 正式包不回落，返回空串并只报一次错。
		/// </summary>
		public string ServerTcpUrl
		{
			get
			{
				var url = m_config != null ? m_config.ServerTcpUrl : string.Empty;
				if (!string.IsNullOrEmpty(url)) return url;

				// 编辑器与 Development 构建：回落到本地配置的 TCP 地址
				if (Application.isEditor || UnityEngine.Debug.isDebugBuild)
				{
					return GetLocalConfigServerTcpUrl();
				}

				// 正式包：绝不回落，只报一次错
				if (!m_warnedMissingServerTcpUrl)
				{
					m_warnedMissingServerTcpUrl = true;
					FuLogger.LogError($"{Environment} 环境未配置服务器 TCP 地址（tcp://host:port），正式包不会回落到本地地址，请在 Resources/GameSetting 下的配置资产中填写。");
				}
				return string.Empty;
			}
		}

		/// <summary>
		/// 尝试取当前环境的 TCP 服务器地址并解析为 <see cref="Uri"/>。
		/// 地址为空、不是绝对地址或 scheme 不是 tcp 时返回 false（原因记入日志）。
		/// </summary>
		/// <param name="uri">解析后的 TCP 地址；失败时为 null。</param>
		/// <returns>是否可用。</returns>
		public bool TryGetServerTcpUri(out Uri uri)
		{
			uri = null;
			var address = ServerTcpUrl;
			if (string.IsNullOrEmpty(address))
			{
				// 空地址的原因已由 ServerTcpUrl 记录（正式包只记一次），这里不重复刷屏。
				return false;
			}

			if (!Uri.TryCreate(address, UriKind.Absolute, out var parsed) ||
			    !string.Equals(parsed.Scheme, "tcp", StringComparison.OrdinalIgnoreCase))
			{
				FuLogger.LogError($"{Environment} 环境的服务器 TCP 地址格式非法：{address}（应为 tcp://host:port）。");
				return false;
			}

			uri = parsed;
			return true;
		}

		/// <summary>
		/// 取本地配置，供编辑器与 Development 构建回落使用。
		/// </summary>
		/// <returns>本地配置；本地配置缺失时返回 null</returns>
		private GameSettingConfig GetLocalConfig()
		{
			if (m_config != null && m_config.Environment == EEnvironment.Local)
			{
				return m_config;
			}

			return Resources.Load<GameSettingConfig>("GameSetting/GameSettingConfig_Local");
		}

		/// <summary>
		/// 取本地配置的服务器地址，供编辑器与 Development 构建回落使用。
		/// </summary>
		/// <returns>本地配置的服务器地址；本地配置缺失时返回空串</returns>
		private string GetLocalConfigServerUrl()
		{
			var localConfig = GetLocalConfig();
			return localConfig != null ? localConfig.ServerUrl : string.Empty;
		}

		/// <summary>
		/// 取本地配置的 TCP 服务器地址，供编辑器与 Development 构建回落使用。
		/// </summary>
		/// <returns>本地配置的 TCP 服务器地址；本地配置缺失时返回空串</returns>
		private string GetLocalConfigServerTcpUrl()
		{
			var localConfig = GetLocalConfig();
			return localConfig != null ? localConfig.ServerTcpUrl : string.Empty;
		}

		#endregion

		#region 生命周期

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				Destroy(gameObject);
				return;
			}

			Instance = this;
			DontDestroyOnLoad(gameObject);

			LoadConfig();

			Time.timeScale              = m_gameSpeed;
			Screen.sleepTimeout         = m_neverSleep ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
			Application.targetFrameRate = m_frameRate;
			Application.runInBackground = m_runInBackground;
		}

		/// <summary>
		/// 加载运行时配置：按构建宏选择 Release / Test / Local 变体，缺失时回落到 Local。
		/// YooAsset 尚未初始化，只能用 Resources.Load。
		/// </summary>
		private void LoadConfig()
		{
#if BUILD_ENV_RELEASE
			const string configVariant = "Release";
#elif BUILD_ENV_TEST
			const string configVariant = "Test";
#else
			const string configVariant = "Local";
#endif
			m_config = Resources.Load<GameSettingConfig>($"GameSetting/GameSettingConfig_{configVariant}");
			if (m_config == null)
			{
				FuLogger.LogError($"GameSetting 配置缺失：Resources/GameSetting/GameSettingConfig_{configVariant}，将尝试回落到 Local 配置。");
				m_config = Resources.Load<GameSettingConfig>("GameSetting/GameSettingConfig_Local");
			}

			if (m_config != null)
			{
				FuLogger.LogInfo($"GameSetting 配置：{configVariant}，环境={m_config.Environment}，服务器={m_config.ServerUrl}");
			}
			else
			{
				FuLogger.LogError("GameSetting 配置缺失：Local 配置也未找到（路径：Resources/GameSetting/GameSettingConfig_Local）。");
			}
		}

		#endregion

		#region 游戏速度控制

		/// <summary>
		/// 暂停游戏。
		/// </summary>
		public void PauseGame()
		{
			if (IsGamePaused) return;
			m_gameSpeedBeforePause = GameSpeed;
			GameSpeed              = 0f;
		}

		/// <summary>
		/// 恢复游戏。
		/// </summary>
		public void ResumeGame()
		{
			if (!IsGamePaused) return;
			GameSpeed = m_gameSpeedBeforePause;
		}

		/// <summary>
		/// 重置为正常游戏速度。
		/// </summary>
		public void ResetGameSpeed()
		{
			if (IsNormalGameSpeed) return;
			GameSpeed = 1f;
		}

		#endregion
	}

	/// <summary>
	/// 运行环境。决定 <see cref="GameSetting.ServerUrl"/> 取哪个服务器地址。
	/// </summary>
	public enum EEnvironment
	{
		/// <summary>
		/// 编辑器 / 本地调试：连本机服务器。
		/// </summary>
		Local = 0,

		/// <summary>
		/// 测试环境：连测试服。
		/// </summary>
		Test = 1,

		/// <summary>
		/// 正式环境：连正式服。
		/// </summary>
		Release = 2,
	}
}