using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using FairyGUI;
using Cysharp.Threading.Tasks;
using YooAsset;
using HybridCLR;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using AOT.Launch.Localization;
using AOT.Launch.UpdateConfig;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

// ReSharper disable once CheckNamespace
namespace AOT.Launch
{
	/// <summary>
	/// AOT 启动流程：加载界面 → 资源更新（远端配置/版本/清单/下载）→ 加载 AOT 元数据与 Hotfix.dll → 移交热更入口。
	/// 资源链路失败不再无限重试：每个步骤有最大次数，耗尽后弹出错误对话框，由玩家选择重试或退出。
	/// </summary>
	public static class LaunchProcess
	{
		/// <summary>
		/// 远端更新配置文件名，从远端资源服务器获取。
		/// </summary>
		private const string REMOTE_UPDATE_CONFIG_NAME = "RemoteUpdateConfig.json";

		/// <summary>
		/// 热更 dll 名称。
		/// </summary>
		private const string HOTFIX_DLL_NAME = "Hotfix";

		/// <summary>
		/// 单个资源步骤的最大尝试次数（远端配置/版本/清单/下载各自独立计数）。
		/// </summary>
		private const int MAX_STEP_ATTEMPTS = 3;

		/// <summary>
		/// 两次尝试之间的等待秒数。
		/// </summary>
		private const int RETRY_INTERVAL_SECONDS = 3;

		/// <summary>
		/// 远端更新配置请求的单次超时秒数。
		/// </summary>
		private const int REMOTE_CONFIG_TIMEOUT_SECONDS = 5;

		/// <summary>
		/// 版本号/资源清单请求的单次超时秒数。
		/// </summary>
		private const int RESOURCE_REQUEST_TIMEOUT_SECONDS = 15;

		/// <summary>
		/// 错误对话框里技术细节的最大长度，避免长错误撑爆界面。
		/// </summary>
		private const int MAX_ERROR_DETAIL_LENGTH = 300;

		/// <summary>
		/// 加载界面视图。
		/// </summary>
		private static ILaunchView s_launchView;

		/// <summary>
		/// 启动流程是否正在运行，防止重复调用产生并行的资源初始化。
		/// </summary>
		private static bool s_isRunning;

		/// <summary>
		/// 启动流程：创建加载界面后循环执行资源链路；失败时弹窗等待玩家选择重试或退出。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌；取消时启动链在最近的 await 点中止。</param>
		/// <returns>异步流程</returns>
		public static async UniTask RunAsync(CancellationToken cancellationToken)
		{
			if (s_isRunning)
			{
				FuLogger.LogWarning("启动流程已在运行，忽略重复调用。");
				return;
			}

			s_isRunning = true;
			try
			{
				cancellationToken.ThrowIfCancellationRequested();

				await EnsureLaunchViewAsync();
				cancellationToken.ThrowIfCancellationRequested();

				while (true)
				{
					cancellationToken.ThrowIfCancellationRequested();

					var failure = await RunStartupOnceAsync(cancellationToken);
					if (string.IsNullOrEmpty(failure)) return;

					FuLogger.LogError($"启动失败：{failure}");

					// 移交热更入口后界面可能已被关闭（HotfixLauncher.EnterGame）：先重建，避免在失效实例上弹错误框
					await EnsureLaunchViewAsync();
					cancellationToken.ThrowIfCancellationRequested();

					var retry = await ShowStartupErrorAsync(failure, cancellationToken);
					if (!retry)
					{
						QuitGame();
						return;
					}

					ResetLoadingView();
				}
			}
			finally
			{
				s_isRunning = false;
			}
		}

		/// <summary>
		/// 确保加载界面可用：首次创建，或界面已关闭（Close 后失效）时重建。
		/// </summary>
		/// <returns>异步流程</returns>
		private static async UniTask EnsureLaunchViewAsync()
		{
			if (s_launchView != null && s_launchView.IsAlive) return;

			// 初始化 AOT 本地化（加载 AOT 多语言表并确定语言，供启动流程文本使用）
			// 必须先于加载界面创建：界面上的声明式 L10n 绑定在构建（Setup）时即解析文本，委托此时必须已注入
			await LaunchLocalization.InitializeAsync();

			// 关闭界面时 HotfixLauncher 会移除 Launcher 包，重建前必须重新加载（包已存在时直接复用缓存）
			UIPackage.AddPackage("UI/Launcher");

			// 显示加载界面
			s_launchView = await LaunchView.CreateAsync();
		}

		/// <summary>
		/// 执行一次完整的启动资源链路。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>成功移交热更入口时返回 null；失败返回可展示的错误详情</returns>
		private static async UniTask<string> RunStartupOnceAsync(CancellationToken cancellationToken)
		{
			try
			{
				FuLogger.LogInfo("------进入启动流程------".Color(LogColorEx.Green));

				var playMode = GameSetting.Instance.PlayMode;

				RemoteUpdateConfig updateConfig = null;

				// 联机/Web 模式：请求远端更新配置（含强更判断）
				if (playMode is not (EPlayMode.EditorSimulateMode or EPlayMode.OfflinePlayMode))
				{
					updateConfig = await ReqRemoteUpdateConfigAsync(cancellationToken);
					if (updateConfig == null)
						return $"RemoteUpdateConfig：{FormatError(LaunchAssetHelper.LastError)}";

					if (updateConfig.ForceUpdate)
					{
						// 强更中止后续流程（由玩家点确认后跳转下载页）
						s_launchView.ShowUpdateDialog(updateConfig.UpdateAnnouncement, () => Application.OpenURL(updateConfig.AppDownloadUrl));
						return null;
					}
				}

				// 初始化资源包
				s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_init_res_package));
				var initSucceeded = updateConfig == null
					? await LaunchAssetHelper.InitPackageAsync(null, null, cancellationToken)
					: await LaunchAssetHelper.InitPackageAsync(
						string.Format(updateConfig.ResDownloadUrl, $"v{UtilityAOT.Version.MajorMinorVersion}"),
						string.Format(updateConfig.ResDownloadBackupUrl, $"v{UtilityAOT.Version.MajorMinorVersion}"),
						cancellationToken);
				if (!initSucceeded)
					return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_init_res_package)}：{FormatError(LaunchAssetHelper.LastError)}";

				// 获取版本号（有上限重试）
				var packageVersion = await RequestVersionWithRetryAsync(cancellationToken);
				if (string.IsNullOrEmpty(packageVersion))
					return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_get_res_version)}：{FormatError(LaunchAssetHelper.LastError)}";

				// 更新资源清单（有上限重试）
				if (!await UpdateManifestWithRetryAsync(packageVersion, cancellationToken))
					return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_update_res_manifest)}：{FormatError(LaunchAssetHelper.LastError)}";

				// 联机模式：创建下载器并下载（编辑器/离线跳过）
				if (playMode is not (EPlayMode.EditorSimulateMode or EPlayMode.OfflinePlayMode))
				{
					var downloadFailure = await CreateAndDownloadAsync(updateConfig, cancellationToken);
					if (!string.IsNullOrEmpty(downloadFailure)) return downloadFailure;
				}

				// 资源更新完毕
				s_launchView.SetDownloading(false);
				s_launchView.SetTip(string.Empty);

				// 加载 AOT 补充元数据 + Hotfix.dll，移交热更入口
				if (!await LoadHotfixAndHandoffAsync(cancellationToken))
					return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_load_fail)} {FormatError(LaunchAssetHelper.LastError)}";

				return null;
			}
			catch (OperationCanceledException)
			{
				// 取消属于生命周期结束的预期路径：记录后重抛，交给 RunAsync 的调用方处理
				FuLogger.LogInfo("启动流程随取消令牌中止。");
				throw;
			}
			catch (Exception e)
			{
				FuLogger.LogError($"启动流程异常：{e.Message}");
				return FormatError(e.Message);
			}
		}

		/// <summary>
		/// 请求远端更新配置（有上限重试）。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>更新配置；耗尽尝试或地址未配置时返回 null</returns>
		private static async UniTask<RemoteUpdateConfig> ReqRemoteUpdateConfigAsync(CancellationToken cancellationToken)
		{
			var rootUrl = GameSetting.Instance.ResCdnRootRootURL;
			if (string.IsNullOrEmpty(rootUrl))
			{
				LaunchAssetHelper.SetLastError("CDN 根地址为空（GameSettingConfig 未配置）");
				return null;
			}

			var configUrl = $"{rootUrl}{UtilityAOT.Application.PlatformName}/{REMOTE_UPDATE_CONFIG_NAME}";
			for (var attempt = 1; attempt <= MAX_STEP_ATTEMPTS; attempt++)
			{
				cancellationToken.ThrowIfCancellationRequested();

				try
				{
					using var request = UnityWebRequest.Get(configUrl);
					request.timeout = REMOTE_CONFIG_TIMEOUT_SECONDS;
					// 用 UniTask 的 WithCancellation 让在途请求随令牌中止（取消时 Abort 并抛取消异常）
					await request.SendWebRequest().WithCancellation(cancellationToken);
					if (request.result == UnityWebRequest.Result.Success)
					{
						var remoteUpdateCfg = UtilityAOT.Json.ToObject<RemoteUpdateConfig>(request.downloadHandler.text);
						if (remoteUpdateCfg != null)
							return remoteUpdateCfg;

						LaunchAssetHelper.SetLastError($"更新配置解析为空：{configUrl}");
					}
					else
					{
						LaunchAssetHelper.SetLastError($"{configUrl}：{request.error}");
					}
				}
				catch (OperationCanceledException)
				{
					// 取消不是网络失败：不得转成 LastError 走重试，直接中止
					throw;
				}
				catch (Exception e)
				{
					LaunchAssetHelper.SetLastError($"{configUrl}：{e.Message}");
					FuLogger.LogError($"获取远端更新配置异常：{e.Message}");
				}

				if (attempt < MAX_STEP_ATTEMPTS)
				{
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_req_remote_update_config_fail));
					await UniTask.Delay(RETRY_INTERVAL_SECONDS * 1000, ignoreTimeScale: false, cancellationToken: cancellationToken);
				}
			}

			return null;
		}

		/// <summary>
		/// 请求资源版本号（有上限重试）。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>资源版本号；耗尽尝试时返回 null</returns>
		private static async UniTask<string> RequestVersionWithRetryAsync(CancellationToken cancellationToken)
		{
			s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_get_res_version));
			for (var attempt = 1; attempt <= MAX_STEP_ATTEMPTS; attempt++)
			{
				cancellationToken.ThrowIfCancellationRequested();

				var packageVersion = await LaunchAssetHelper.RequestVersionAsync(RESOURCE_REQUEST_TIMEOUT_SECONDS, cancellationToken);
				if (!string.IsNullOrEmpty(packageVersion)) return packageVersion;

				if (attempt < MAX_STEP_ATTEMPTS)
				{
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_get_res_version_fail));
					await UniTask.Delay(RETRY_INTERVAL_SECONDS * 1000, ignoreTimeScale: false, cancellationToken: cancellationToken);
				}
			}

			return null;
		}

		/// <summary>
		/// 更新资源清单（有上限重试）。
		/// </summary>
		/// <param name="packageVersion">资源版本号。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>是否成功</returns>
		private static async UniTask<bool> UpdateManifestWithRetryAsync(string packageVersion, CancellationToken cancellationToken)
		{
			s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_update_res_manifest));
			for (var attempt = 1; attempt <= MAX_STEP_ATTEMPTS; attempt++)
			{
				cancellationToken.ThrowIfCancellationRequested();

				if (await LaunchAssetHelper.UpdateManifestAsync(packageVersion, RESOURCE_REQUEST_TIMEOUT_SECONDS, cancellationToken)) return true;

				if (attempt < MAX_STEP_ATTEMPTS)
				{
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_update_res_manifest_fail));
					await UniTask.Delay(RETRY_INTERVAL_SECONDS * 1000, ignoreTimeScale: false, cancellationToken: cancellationToken);
				}
			}

			return false;
		}

		/// <summary>
		/// 创建下载器并下载资源（有上限重试）。
		/// </summary>
		/// <param name="updateConfig">远端更新配置。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>成功返回 null；失败返回可展示的错误详情</returns>
		private static async UniTask<string> CreateAndDownloadAsync(RemoteUpdateConfig updateConfig, CancellationToken cancellationToken)
		{
			var updateTipsShown = false;
			for (var attempt = 1; attempt <= MAX_STEP_ATTEMPTS; attempt++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				// 语言 tag 过滤：首启只下载「公共依赖 + 当前语种」bundle，其余语种按需下载（切换语言时经 AssetModule 补齐）。
				// AOT 阶段 LaunchLocalization.InitializeAsync 先于本流程执行（启动 UI 文本已依赖它），
				// Language 经注册表归一，恒为注册表内有效语种（兜底语种取自 LaunchLanguageRegistry.FallbackName）
				var languageTag = LaunchLocalization.Language.ToString();
				var downloader  = LaunchAssetHelper.CreateDownloader(new[] { languageTag });
				if (downloader.TotalDownloadCount == 0) return null; // 无需下载

				// 需要确认更新（只弹一次，重试下载不再重复打断玩家）
				if (updateConfig is { ShowUpdateTips: true } && !updateTipsShown)
				{
					updateTipsShown = true;
					var confirmed = new UniTaskCompletionSource();
					// 等待玩家确认期间令牌取消：让等待方立即以取消结束，避免卸载后仍挂起
					using var confirmRegistration = cancellationToken.Register(() => confirmed.TrySetCanceled(cancellationToken));
					s_launchView.ShowUpdateDialog(updateConfig.UpdateAnnouncement, () =>
					{
						s_launchView.SetNeedUpgrade(false);
						confirmed.TrySetResult();
					});
					await confirmed.Task;
				}

				downloader.DownloadProgressChanged += args =>
				{
					var progress = args.CurrentDownloadBytes / (args.TotalDownloadBytes * 1f);
					var cur      = UtilityAOT.File.GetBytesSizeWithUnit(args.CurrentDownloadBytes);
					var tot      = UtilityAOT.File.GetBytesSizeWithUnit(args.TotalDownloadBytes);
					s_launchView.SetProgress(progress, LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_downloading, cur, tot));
				};
				var failed = false;
				downloader.DownloadError += _ => failed = true;

				// v3 API: 使用 StartDownload() 替代旧版 BeginDownload()
				// YooAsset 下载器无 Token 参数：令牌取消时主动中止下载，并在 await 后抛出取消而不是当失败重试
				var downloadRegistration = cancellationToken.Register(downloader.CancelDownload);
				try
				{
					downloader.StartDownload();
					await downloader;
				}
				finally
				{
					downloadRegistration.Dispose();
				}

				cancellationToken.ThrowIfCancellationRequested();

				if (!failed && downloader.Status == EOperationStatus.Succeeded) return null; // 下载成功

				LaunchAssetHelper.SetLastError(FormatError(downloader.Error));
				if (attempt < MAX_STEP_ATTEMPTS)
				{
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_download_fail));
					await UniTask.Delay(RETRY_INTERVAL_SECONDS * 1000, ignoreTimeScale: false, cancellationToken: cancellationToken); // 失败后重建下载器重试
				}
			}

			return $"下载资源：{FormatError(LaunchAssetHelper.LastError)}";
		}

		/// <summary>
		/// 加载 AOT 补充元数据与 Hotfix 程序集，随后反射进入热更入口。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>是否成功移交热更入口</returns>
		private static async UniTask<bool> LoadHotfixAndHandoffAsync(CancellationToken cancellationToken)
		{
			FuLogger.LogInfo("------进入代码热更流程------".Color(LogColorEx.Green));

			// 编辑器模拟模式：程序集已在域中，直接进入热更入口
			if (UtilityAOT.Application.IsEditor && LaunchAssetHelper.PlayMode == EPlayMode.EditorSimulateMode)
			{
				cancellationToken.ThrowIfCancellationRequested();
				return await EnterHotfixAsync();
			}

			// 补充 AOT 元数据
			foreach (var aotDll in AOTGenericReferences.PatchedAOTAssemblyList)
			{
				cancellationToken.ThrowIfCancellationRequested();

				var aotPath = UtilityAOT.AssetPath.GetAOTCodePath(aotDll);
				var bytes   = await LaunchAssetHelper.LoadDllBytesAsync(aotPath, cancellationToken);

				// 加载失败：LoadDllBytesAsync 返回 null，禁止把 null 传给 RuntimeApi，记录路径并中止移交。
				if (bytes == null)
				{
					FuLogger.LogError($"加载 AOT 补充元数据失败，中止热更移交：{aotPath}");
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_load_fail));
					return false;
				}

				RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
				FuLogger.LogInfo($"补充 AOT 元数据：{aotDll}");
			}

			// 加载 Hotfix.dll 并反射进入热更入口
			cancellationToken.ThrowIfCancellationRequested();
			var dllPath  = UtilityAOT.AssetPath.GetCodePath($"{HOTFIX_DLL_NAME}.dll");
			var dllBytes = await LaunchAssetHelper.LoadDllBytesAsync(dllPath, cancellationToken);

			// 加载失败：禁止把 null 传给 Assembly.Load，记录路径并中止移交。
			if (dllBytes == null)
			{
				FuLogger.LogError($"加载 Hotfix 程序集失败，中止热更移交：{dllPath}");
				s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_load_fail));
				return false;
			}

			// 重试时程序集可能已在域中，避免重复加载。
			if (FindLoadedAssembly(HOTFIX_DLL_NAME) == null)
			{
				System.Reflection.Assembly.Load(dllBytes);
				FuLogger.LogInfo("Hotfix 程序集加载完成");
			}

			cancellationToken.ThrowIfCancellationRequested();
			return await EnterHotfixAsync();
		}

		/// <summary>
		/// 反射调用 HotfixLauncher.MainAsync() 进入热更逻辑。
		/// Hotfix 程序集已在域中（编辑器模拟模式直接可用，非编辑器模式由 LoadHotfixAndHandoffAsync 加载到域）。
		/// </summary>
		/// <returns>是否成功调用热更入口</returns>
		private static async UniTask<bool> EnterHotfixAsync()
		{
			var hotfixAssembly = FindLoadedAssembly(HOTFIX_DLL_NAME);
			if (hotfixAssembly == null)
			{
				LaunchAssetHelper.SetLastError("未找到已加载的 Hotfix 程序集，无法进入热更入口。");
				FuLogger.LogError(LaunchAssetHelper.LastError);
				return false;
			}

			var entryType  = hotfixAssembly.GetType("Hotfix.HotfixLauncher");
			var mainMethod = entryType?.GetMethod("MainAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
			if (mainMethod == null)
			{
				LaunchAssetHelper.SetLastError("未找到热更入口 Hotfix.HotfixLauncher.MainAsync。");
				FuLogger.LogError(LaunchAssetHelper.LastError);
				return false;
			}

			await (UniTask)mainMethod.Invoke(null, new object[] { s_launchView });
			return true;
		}

		/// <summary>
		/// 在已加载程序集中按名称查找程序集。
		/// </summary>
		/// <param name="assemblyName">程序集名称。</param>
		/// <returns>找到的程序集；未加载时返回 null</returns>
		private static System.Reflection.Assembly FindLoadedAssembly(string assemblyName)
		{
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (assembly.GetName().Name == assemblyName) return assembly;
			}

			return null;
		}

		/// <summary>
		/// 弹出启动失败对话框并等待玩家选择。
		/// </summary>
		/// <param name="detail">失败详情（会截断后展示）。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌；取消时结束等待。</param>
		/// <returns>true=重试；false=退出</returns>
		private static async UniTask<bool> ShowStartupErrorAsync(string detail, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var choice = new UniTaskCompletionSource<bool>();
			// 等待玩家选择期间令牌取消：让等待方立即以取消结束，避免卸载后仍挂起
			using var registration = cancellationToken.Register(() => choice.TrySetCanceled(cancellationToken));
			var message = LaunchLocalization.GetL10nText(LaunchL10nKey.aot_startup_error, LimitDetail(detail));
			s_launchView.ShowStartupError(message,
				() => choice.TrySetResult(true),
				() => choice.TrySetResult(false));
			return await choice.Task;
		}

		/// <summary>
		/// 重试前把加载界面恢复到初始状态。
		/// </summary>
		private static void ResetLoadingView()
		{
			s_launchView.SetNeedUpgrade(false);
			s_launchView.SetDownloading(false);
			s_launchView.SetTip(string.Empty);
		}

		/// <summary>
		/// 结束游戏（编辑器内停止 Play）。
		/// </summary>
		private static void QuitGame()
		{
#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
#else
			Application.Quit();
#endif
		}

		/// <summary>
		/// 错误信息兜底：空错误显示占位符。
		/// </summary>
		/// <param name="error">原始错误信息。</param>
		/// <returns>可展示文本</returns>
		private static string FormatError(string error) => string.IsNullOrEmpty(error) ? "-" : error;

		/// <summary>
		/// 截断过长的错误详情，避免撑爆对话框。
		/// </summary>
		/// <param name="detail">原始详情。</param>
		/// <returns>截断后的详情</returns>
		private static string LimitDetail(string detail)
		{
			var text = FormatError(detail);
			return text.Length <= MAX_ERROR_DETAIL_LENGTH ? text : text.Substring(0, MAX_ERROR_DETAIL_LENGTH) + "…";
		}
	}
}
