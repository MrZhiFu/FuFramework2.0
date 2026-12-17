using System;
using System.Threading;
using UnityEngine;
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
	public static partial class LaunchProcess
	{
		/// <summary>
		/// 热更框架程序集名称（先于游戏程序集加载）。
		/// </summary>
		private const string HOTFIX_FRAMEWORK_ASSEMBLY_NAME = "HotFix.Framework";

		/// <summary>
		/// 热更游戏程序集名称（热更入口所在程序集）。
		/// </summary>
		private const string HOTFIX_GAME_ASSEMBLY_NAME = "HotFix.Game";

		/// <summary>
		/// 热更程序集加载顺序（框架在前，游戏程序集依赖框架程序集）。
		/// </summary>
		private static readonly string[] sr_hotfixAssemblyNames = { HOTFIX_FRAMEWORK_ASSEMBLY_NAME, HOTFIX_GAME_ASSEMBLY_NAME };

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

				// 灰度：配置带 GrayResVersion 时先试灰度版本；灰度清单失败则回退正式版本。
				string grayVersion = null;
				string grayReason  = null;
				if (updateConfig != null)
					grayVersion = GrayReleaseSelector.Select(updateConfig, LaunchStableId.Get(), out grayReason);

				string packageVersion = null;
				if (!string.IsNullOrEmpty(grayVersion))
				{
					FuLogger.LogInfo($"[灰度] 命中：{grayVersion}（{grayReason}）");
					packageVersion = grayVersion;
					if (!await UpdateManifestWithRetryAsync(packageVersion, cancellationToken))
					{
						FuLogger.LogWarning($"[灰度] 清单加载失败，回退正式版本：{LaunchAssetHelper.LastError}");
						packageVersion = null;
					}
				}
				else if (updateConfig != null)
				{
					FuLogger.LogInfo($"[灰度] 未命中（{grayReason}）");
				}

				if (string.IsNullOrEmpty(packageVersion))
				{
					// 获取版本号（有上限重试）
					packageVersion = await RequestVersionWithRetryAsync(cancellationToken);
					if (string.IsNullOrEmpty(packageVersion))
						return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_get_res_version)}：{FormatError(LaunchAssetHelper.LastError)}";

					// 更新资源清单（有上限重试）
					if (!await UpdateManifestWithRetryAsync(packageVersion, cancellationToken))
						return $"{LaunchLocalization.GetL10nText(LaunchL10nKey.aot_update_res_manifest)}：{FormatError(LaunchAssetHelper.LastError)}";
				}

				if (updateConfig != null)
					FuLogger.LogInfo($"[灰度] 资源版本确认：{packageVersion}");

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

				// 校验补元数据结果：非 OK 即本次启动步骤失败，写入 LastError 交给上层重试/退出弹窗，禁止丢弃返回值
				var errorCode = RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
				if (errorCode != LoadImageErrorCode.OK)
				{
					LaunchAssetHelper.SetLastError($"补充 AOT 元数据失败（{aotDll}）：{errorCode}");
					FuLogger.LogError(LaunchAssetHelper.LastError);
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_load_fail));
					return false;
				}

				FuLogger.LogInfo($"补充 AOT 元数据：{aotDll}");
			}

			// 按序加载热更程序集（框架在前）并反射进入热更入口
			cancellationToken.ThrowIfCancellationRequested();
			for (var i = 0; i < sr_hotfixAssemblyNames.Length; i++)
			{
				var assemblyName = sr_hotfixAssemblyNames[i];
				var dllPath      = UtilityAOT.AssetPath.GetCodePath($"{assemblyName}.dll");
				var dllBytes     = await LaunchAssetHelper.LoadDllBytesAsync(dllPath, cancellationToken);

				// 加载失败：禁止把 null 传给 Assembly.Load，记录路径并中止移交。
				if (dllBytes == null)
				{
					FuLogger.LogError($"加载热更程序集失败，中止热更移交：{dllPath}");
					s_launchView.SetTip(LaunchLocalization.GetL10nText(LaunchL10nKey.aot_res_load_fail));
					return false;
				}

				// 重试时程序集可能已在域中，避免重复加载。
				if (FindLoadedAssembly(assemblyName) == null)
				{
					System.Reflection.Assembly.Load(dllBytes);
					FuLogger.LogInfo($"热更程序集加载完成：{assemblyName}");
				}
			}

			cancellationToken.ThrowIfCancellationRequested();
			return await EnterHotfixAsync();
		}

		/// <summary>
		/// 反射调用 HotfixLauncher.MainAsync() 进入热更逻辑。
		/// 热更程序集已在域中（编辑器模拟模式直接可用，非编辑器模式由 LoadHotfixAndHandoffAsync 加载到域）。
		/// </summary>
		/// <returns>是否成功调用热更入口</returns>
		private static async UniTask<bool> EnterHotfixAsync()
		{
			var hotfixAssembly = FindLoadedAssembly(HOTFIX_GAME_ASSEMBLY_NAME);
			if (hotfixAssembly == null)
			{
				LaunchAssetHelper.SetLastError("未找到已加载的 HotFix.Game 程序集，无法进入热更入口。");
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
	}
}
