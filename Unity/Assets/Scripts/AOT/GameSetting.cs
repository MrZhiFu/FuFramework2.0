using AOT.Framework.Core.Log;
using UnityEngine;
using YooAsset;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 游戏全局配置（单例，挂载首个初始化场景并 DontDestroyOnLoad）：游戏基本设置（帧率/速度/后台运行/
	/// 禁止休眠）、资源系统配置（YooAsset 运行模式/下载参数/CDN）、本地存储配置（自动保存/加密），
	/// 并提供游戏暂停/恢复/速度重置。
	/// </summary>
	public class GameSetting : MonoBehaviour
	{
		/// <summary>
		/// 单例实例。
		/// </summary>
		public static GameSetting Instance { get; private set; }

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
		/// 资源运行模式。
		/// </summary>
		[SerializeField] private EPlayMode m_playMode = EPlayMode.EditorSimulateMode;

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

		/// <summary>
		/// 资源 CDN 根地址。
		/// </summary>
		[SerializeField] private string m_resCdnRootURL = "http://localhost:8080/CDN/";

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
		/// 当前运行环境。决定 <see cref="ServerUrl"/> 取哪个地址。
		/// </summary>
		[SerializeField] private EEnvironment m_environment = EEnvironment.Local;

		/// <summary>
		/// 本地调试服地址（编辑器与同一台 PC 上的模拟器实测用）。
		/// 真机连本机时，要么用 adb reverse 把设备端口映射回来，要么改成本机局域网 IP。
		/// </summary>
		[SerializeField] private string m_localServerUrl = "http://127.0.0.1:28080";

		/// <summary>
		/// 测试服地址。
		/// </summary>
		[SerializeField] private string m_testServerUrl = "";

		/// <summary>
		/// 正式服地址。
		/// </summary>
		[SerializeField] private string m_releaseServerUrl = "";

		/// <summary>
		/// 是否已就"服务器地址未配置"报过错，避免每次取地址都刷一条日志。
		/// </summary>
		private bool m_warnedMissingServerUrl;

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
		/// 资源运行模式。
		/// </summary>
		public EPlayMode PlayMode => m_playMode;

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
		/// 资源 CDN 根地址。
		/// </summary>
		public string ResCdnRootRootURL => m_resCdnRootURL;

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
		/// 当前运行环境。
		/// </summary>
		public EEnvironment Environment => m_environment;

		/// <summary>
		/// 当前环境对应的服务器根地址（不含末尾斜杠）。
		/// 测试/正式地址留空时：编辑器与 Development 构建回落到本地地址（方便调试）；
		/// 正式包不回落到本地，返回空串并报错——避免正式包静默连 127.0.0.1 导致"全员登录失败且看不出原因"。
		/// </summary>
		public string ServerUrl
		{
			get
			{
				switch (m_environment)
				{
					case EEnvironment.Test:
						return ResolveServerUrl(m_testServerUrl, EEnvironment.Test);
					case EEnvironment.Release:
						return ResolveServerUrl(m_releaseServerUrl, EEnvironment.Release);
					default:
						return m_localServerUrl;
				}
			}
		}

		/// <summary>
		/// 解析某个环境的服务器地址。
		/// </summary>
		/// <param name="configuredUrl">该环境配置的地址，可能为空</param>
		/// <param name="environment">环境，仅用于日志</param>
		/// <returns>可用地址；正式包未配置时返回空串</returns>
		private string ResolveServerUrl(string configuredUrl, EEnvironment environment)
		{
			if (!string.IsNullOrEmpty(configuredUrl))
			{
				return configuredUrl;
			}

			// 编辑器与 Development 构建：回落到本地地址，调试时只填一个地址就够
			if (Application.isEditor || UnityEngine.Debug.isDebugBuild)
			{
				return m_localServerUrl;
			}

			// 正式包：绝不回落，只报一次错
			if (!m_warnedMissingServerUrl)
			{
				m_warnedMissingServerUrl = true;
				FuLogger.LogError($"{environment} 环境未配置服务器地址，正式包不会回落到本地地址，请先在 GameSetting 面板填写。");
			}
			return string.Empty;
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

			Time.timeScale              = m_gameSpeed;
			Screen.sleepTimeout         = m_neverSleep ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
			Application.targetFrameRate = m_frameRate;
			Application.runInBackground = m_runInBackground;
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