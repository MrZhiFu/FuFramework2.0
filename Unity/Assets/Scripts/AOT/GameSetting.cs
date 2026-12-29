using System;
using AOT.Framework.Core.Log;
using AOT.Launch.Encryption;
using UnityEngine;
using YooAsset;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.ModuleSetting.Runtime
{
	/// <summary>
	/// 游戏全局配置（单例，挂载首个初始化场景并 DontDestroyOnLoad）：游戏基本设置（帧率/速度/后台运行/
	/// 禁止休眠）、资源系统配置（YooAsset 运行模式/下载参数）；
	/// 启动期环境配置（CDN/网关/环境编号/下载调参/资源与存档加密）从 Resources 下的 <see cref="EnvironmentConfig"/> 读取，
	/// 区服列表由当前环境的网关下发。
	/// 并提供游戏暂停/恢复/速度重置。
	/// </summary>
	public partial class GameSetting : MonoBehaviour
	{
		/// <summary>
		/// 单例实例。
		/// </summary>
		public static GameSetting Instance { get; private set; }

		/// <summary>
		/// 编辑器选择服务器分类的 EditorPrefs 键。
		/// </summary>
		public const string EDITOR_CATEGORY_PREF_KEY = "FuFramework.Server.EditorCategory";

		#region 运行时配置

		/// <summary>
		/// 构建期生成的启动环境配置。
		/// </summary>
		private EnvironmentConfig m_environmentConfig;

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
		/// <see cref="EPlayMode.None"/> 表示按平台自动选择：编辑器 EditorSimulate、WebGL WebPlayMode；
		/// EmptyPkg / PkgAndRes 构建（范围宏）走 HostPlayMode，其余 OfflinePlayMode（读 StreamingAssets）。
		/// </summary>
		[SerializeField] private EPlayMode m_playModeOverride = EPlayMode.None;

		/// <summary>
		/// 唯一资源包名：运行时、构建、上传/回滚共用这一处，禁止另写字面量。
		/// 原先的序列化字段已移除，避免 Inspector/场景值同构建侧包名不一致。
		/// </summary>
		public const string DEFAULT_PACKAGE_NAME = "DefaultPackage";

		/// <summary>
		/// 下载并发/重试/时间切片的默认值：真机使用构建期按平台烘焙的配置，编辑器 Play 回退到这些值。
		/// </summary>
		public const int DEFAULT_DOWNLOADING_MAX_NUM               = 10;
		public const int DEFAULT_FAILED_TRY_AGAIN_NUM              = 3;
		public const int DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME  = 30;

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
#elif BUILD_SCOPE_EMPTY_PKG || BUILD_SCOPE_PKG_AND_RES
				// EmptyPkg 空包没有内置 bundle，只能联机；PkgAndRes 以内置首包为基线并检查 CDN 热更。
				// 两者都走 HostPlayMode：启动先请求 RemoteUpdateConfig，再按版本指针拉差量。
				return EPlayMode.HostPlayMode;
#else
				// 与项目既有出包方式一致：设备读 StreamingAssets 内置资源（构建资源包时已拷入），不依赖 CDN。
				// 需要联机热更（HostPlay）时通过 m_playModeOverride 临时切换。
				return EPlayMode.OfflinePlayMode;
#endif
			}
		}

		/// <summary>
		/// 资源包名称（固定值，不再支持 Inspector 修改）。
		/// </summary>
		public string DefaultPackageName => DEFAULT_PACKAGE_NAME;

		/// <summary>
		/// 资源下载最大并发数量（构建期按平台烘焙；编辑器 Play 无烘焙配置时用默认值）。
		/// </summary>
		public int DownloadingMaxNum =>
			m_environmentConfig != null ? m_environmentConfig.DownloadingMaxNum : DEFAULT_DOWNLOADING_MAX_NUM;

		/// <summary>
		/// 资源下载失败重试次数（构建期按平台烘焙；编辑器 Play 无烘焙配置时用默认值）。
		/// </summary>
		public int FailedTryAgainNum =>
			m_environmentConfig != null ? m_environmentConfig.FailedTryAgainNum : DEFAULT_FAILED_TRY_AGAIN_NUM;

		/// <summary>
		/// YooAsset 异步系统每帧最大时间切片（毫秒，构建期按平台烘焙；编辑器 Play 用默认值）。
		/// </summary>
		public int AsyncSystemMaxSlicePerFrame =>
			m_environmentConfig != null ? m_environmentConfig.AsyncSystemMaxSlicePerFrame : DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME;

		/// <summary>
		/// 资源加密算法（构建期按平台烘焙；编辑器 Play 未烘焙时为 Disabled）。
		/// </summary>
		public EResourceEncryptionAlgorithm ResourceEncryptionAlgorithm =>
			m_environmentConfig != null ? m_environmentConfig.ResourceEncryptionAlgorithm : EResourceEncryptionAlgorithm.Disabled;

		/// <summary>
		/// 资源加密密钥（Base64，构建期烘焙；编辑器 Play 未烘焙时为空）。
		/// </summary>
		public string ResourceEncryptionKey =>
			m_environmentConfig != null ? m_environmentConfig.ResourceEncryptionKey : string.Empty;

		/// <summary>
		/// 资源 CDN 根地址（来自启动期环境配置；编辑器 Play 未生成时为空串）。
		/// </summary>
		public string ResCdnRootRootURL => m_environmentConfig != null ? m_environmentConfig.CdnRoot : string.Empty;

		/// <summary>
		/// 启动期环境配置；编辑器 Play 未生成时为空。
		/// </summary>
		public EnvironmentConfig EnvironmentConfig => m_environmentConfig;

		/// <summary>
		/// 本次启动的环境编号，用于隔离上次选区记录。
		/// </summary>
		public string ActiveServerCategory { get; private set; }

		/// <summary>
		/// 构建配置或编辑器当前环境提供的网关入口。
		/// </summary>
		public string GatewayRoot { get; private set; }

#if UNITY_EDITOR
		/// <summary>
		/// 由编辑器程序集提供环境查询，避免运行时程序集依赖构建工具。
		/// </summary>
		public static Func<string, string> EditorGatewayResolver { private get; set; }
#endif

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
		/// 在资源系统启动前读取构建配置，编辑器未打包时使用面板选择的环境。
		/// </summary>
		private void LoadConfig()
		{
			m_environmentConfig = Resources.Load<EnvironmentConfig>("EnvironmentConfig/" + nameof(EnvironmentConfig));
			if (m_environmentConfig != null)
			{
				ActiveServerCategory = m_environmentConfig.ActiveCategory;
				GatewayRoot          = m_environmentConfig.GatewayRoot;
				return;
			}

#if UNITY_EDITOR
			ActiveServerCategory = UnityEditor.EditorPrefs.GetString(EDITOR_CATEGORY_PREF_KEY, "local");
			GatewayRoot = EditorGatewayResolver?.Invoke(ActiveServerCategory);
#else
			FuLogger.LogError("缺少启动环境配置，无法获取网关区服。请使用项目构建工具重新出包。");
#endif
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

}
