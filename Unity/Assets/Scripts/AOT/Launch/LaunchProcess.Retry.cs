using System;
using System.Threading;
using UnityEngine.Networking;
using Cysharp.Threading.Tasks;
using YooAsset;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using AOT.Launch.Localization;
using AOT.Launch.UpdateConfig;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

// ReSharper disable once CheckNamespace
namespace AOT.Launch
{
	/// <summary>
	/// AOT 启动流程的失败重试与错误弹窗部分：远端配置/版本/清单/下载的上限重试、失败对话框与重试前的界面复位。
	/// </summary>
	public static partial class LaunchProcess
	{
		/// <summary>
		/// 远端更新配置文件名，从远端资源服务器获取。
		/// </summary>
		private const string REMOTE_UPDATE_CONFIG_NAME = "RemoteUpdateConfig.json";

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
		/// 请求远端更新配置（有上限重试）。
		/// </summary>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>更新配置；耗尽尝试或地址未配置时返回 null</returns>
		private static async UniTask<RemoteUpdateConfig> ReqRemoteUpdateConfigAsync(CancellationToken cancellationToken)
		{
			var rootUrl = GameSetting.Instance.ResCdnRootRootURL;
			if (string.IsNullOrEmpty(rootUrl))
			{
				LaunchAssetHelper.SetLastError("CDN 根地址为空（EnvironmentConfig 未配置）");
				return null;
			}

			// 追加时间戳：灰度比例/白名单调整后需要立即生效，避免 CDN 返回缓存的旧配置。
			var configUrl = $"{rootUrl}{UtilityAOT.Application.PlatformName}/{REMOTE_UPDATE_CONFIG_NAME}?t={System.DateTime.UtcNow.Ticks}";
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
