using System.Collections.Generic;
using System.Threading;
using YooAsset;
using UnityEngine;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using AOT.Launch.Encryption;

// ReSharper disable once CheckNamespace
namespace AOT.Launch
{
	/// <summary>
	/// AOT 资源启动助手：启动期直连 YooAsset 完成初始化包/请求版本/更新清单/创建下载器/加载原始字节，
	/// 不依赖 AssetModule；s_yooAssetInitialized 供 AOT 内部防二次初始化。
	/// </summary>
	public static class LaunchAssetHelper
	{
		/// <summary>
		/// YooAsset 是否已完成初始化（AOT/Hotfix 共用，防止二次初始化）。
		/// </summary>
		private static bool s_yooAssetInitialized;

		/// <summary>
		/// 最大下载数。
		/// </summary>
		private static int s_downloadingMaxNum;

		/// <summary>
		/// 失败重试次数。
		/// </summary>
		private static int s_failedTryAgainNum;

		/// <summary>
		/// 资源运行模式。
		/// </summary>
		public static EPlayMode PlayMode { get; private set; }

		/// <summary>
		/// 最近一次资源操作失败的错误信息（成功时为空），供启动流程展示给玩家。
		/// </summary>
		public static string LastError { get; private set; }

		/// <summary>
		/// 记录最近一次失败原因（供启动流程写入非本类的失败信息）。
		/// </summary>
		/// <param name="error">错误信息。</param>
		internal static void SetLastError(string error) => LastError = error;

		/// <summary>
		/// 默认资源包名称。
		/// </summary>
		public static string DefaultPackageName { get; private set; }

		/// <summary>
		/// 默认资源包。
		/// </summary>
		public static ResourcePackage DefaultPackage { get; private set; }


		/// <summary>
		/// 初始化 YooAsset 与默认资源包。
		/// <param name="url"> 远端资源服务器地址（编辑器/离线模式传 null）。</param>
		/// <param name="backupUrl"> 备用资源服务器地址（编辑器/离线模式传 null）。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>是否初始化成功；失败原因见 <see cref="LastError"/>。</returns>
		/// </summary>
		public static async UniTask<bool> InitPackageAsync(string url, string backupUrl, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			LastError           = null;
			PlayMode            = GameSetting.Instance.PlayMode;
			DefaultPackageName  = GameSetting.Instance.DefaultPackageName;
			s_downloadingMaxNum = GameSetting.Instance.DownloadingMaxNum;
			s_failedTryAgainNum = GameSetting.Instance.FailedTryAgainNum;

			// 加密配置在构建期已校验；运行期再校验一次，避免坏配置进入文件系统后才报「清单解析失败」。
			if (GameSetting.Instance.ResourceEncryptionAlgorithm != EResourceEncryptionAlgorithm.Disabled &&
			    !ResourceEncryption.TryParseKey(GameSetting.Instance.ResourceEncryptionKey, out _, out var encryptionError))
			{
				LastError = encryptionError;
				FuLogger.LogError($"资源加密配置无效：{encryptionError}");
				return false;
			}

			// 初始化 YooAsset 与默认资源包。
			if (!s_yooAssetInitialized)
			{
				YooAssets.Initialize();
				YooAssets.SetAsyncOperationMaxTimeSlice(GameSetting.Instance.AsyncSystemMaxSlicePerFrame);

				// 记入启动共享状态
				s_yooAssetInitialized = true;
			}

			// 获取或创建默认资源包（v3 移除了 SetDefaultPackage，改为自行持有引用）。
			DefaultPackage = YooAssets.TryGetPackage(DefaultPackageName, out var existingPackage) ? existingPackage : YooAssets.CreatePackage(DefaultPackageName);

			// 重启场景：包已初始化则跳过重复初始化（YooAsset 会抛 already initialized）。
			// 版本检查/清单更新/下载等资源热更操作是独立的，不依赖重新初始化包。
			if (DefaultPackage.InitializeStatus == EOperationStatus.Succeeded)
				return true;

			// 根据运行模式初始化资源包
			var initOperation = InitByPlayMode(url, backupUrl);
			if (initOperation == null)
			{
				LastError = $"未知的资源运行模式: {PlayMode}";
				FuLogger.LogError(LastError);
				return false;
			}

			// 等待初始化结果；失败时记录原因并让调用方中止启动。
			// YooAsset 初始化操作无 Token 参数：await 前后各查一次，取消时让调用方中止。
			await initOperation;
			cancellationToken.ThrowIfCancellationRequested();
			if (initOperation.Status != EOperationStatus.Succeeded)
			{
				LastError = string.IsNullOrEmpty(initOperation.Error) ? "资源包初始化失败" : initOperation.Error;
				FuLogger.LogError($"资源包初始化失败: {LastError}");
				return false;
			}

			return true;
		}

		/// <summary>
		/// 根据运行模式初始化资源包。
		/// <param name="url"> 远端资源服务器地址。</param>
		/// <param name="backupUrl"> 备用资源服务器地址。</param>
		/// <returns>初始化操作。</returns>
		/// </summary>
		private static InitializePackageOperation InitByPlayMode(string url, string backupUrl)
		{
			switch (PlayMode)
			{
				// 编辑器模拟模式：模拟打包并创建文件系统。
				case EPlayMode.EditorSimulateMode:
				{
					var buildResult = EditorSimulateBuildInvoker.Build(DefaultPackageName, (int)EBundleType.VirtualAssetBundle);
					var fs          = FileSystemParameters.CreateDefaultEditorFileSystemParameters(buildResult.PackageRootDirectory);
					return DefaultPackage.InitializePackageAsync(new EditorSimulateModeOptions { EditorFileSystemParameters = fs });
				}

				// 离线模式：使用内置文件系统(StreamingAssets)。
				case EPlayMode.OfflinePlayMode:
				{
					var fs = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();
					ApplyDecryptors(fs, false);
					return DefaultPackage.InitializePackageAsync(new OfflinePlayModeOptions { BuiltinFileSystemParameters = fs });
				}

				// 主机模式：使用远程服务器文件系统(资源CDN服务器)。
				case EPlayMode.HostPlayMode:
				{
					IRemoteService remote    = new RemoteServices(url, backupUrl);
					var            cacheFs   = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remote);
					var            buildInFs = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();
					ApplyDecryptors(buildInFs, false);
					ApplyDecryptors(cacheFs, false);
					return DefaultPackage.InitializePackageAsync(new HostPlayModeOptions { BuiltinFileSystemParameters = buildInFs, CacheFileSystemParameters = cacheFs });
				}

				// Web 模式：使用 Web 服务器文件系统（资源服务器）。
				case EPlayMode.WebPlayMode:
				{
					FileSystemParameters webFs = null;

#if UNITY_WEBGL
	#if ENABLE_DOUYIN_MINI_GAME
					// 创建抖音小游戏文件系统
					if (string.IsNullOrWhiteSpace(url))
						webFs = ByteGameFileSystemCreater.CreateByteGameFileSystemParameters();
					else
						webFs = ByteGameFileSystemCreater.CreateByteGameFileSystemParameters(url);
	#elif ENABLE_WECHAT_MINI_GAME
					// 创建微信小游戏文件系统
					WeChatWASM.WXBase.PreloadConcurrent(10);
					if (string.IsNullOrWhiteSpace(url))
						webFs = WechatFileSystemCreater.CreateWechatFileSystemParameters();
					else
						webFs = WechatFileSystemCreater.CreateWechatPathFileSystemParameters(url);
	#else
					// 创建默认WebGL文件系统
					webFs = FileSystemParameters.CreateDefaultWebFileSystemParameters();
	#endif
#else
					// 非 WebGL 平台回退默认 Web 服务器文件系统
					webFs = FileSystemParameters.CreateDefaultWebServerFileSystemParameters();
#endif
					ApplyDecryptors(webFs, true);
					return DefaultPackage.InitializePackageAsync(new WebPlayModeOptions { WebServerFileSystemParameters = webFs });
				}
				case EPlayMode.CustomPlayMode:
				default: return null;
			}
		}

		/// <summary>
		/// 按构建期烘焙的加密配置给文件系统挂解密器；未启用加密时不做任何事。
		/// </summary>
		/// <param name="fs">文件系统参数。</param>
		/// <param name="web">是否 Web 文件系统（用内存解密器，其余用流式解密器）。</param>
		private static void ApplyDecryptors(FileSystemParameters fs, bool web)
		{
			var algorithm = GameSetting.Instance.ResourceEncryptionAlgorithm;
			if (algorithm == EResourceEncryptionAlgorithm.Disabled) return;
			if (!ResourceEncryption.TryParseKey(GameSetting.Instance.ResourceEncryptionKey, out var key, out var error))
			{
				FuLogger.LogError($"资源解密器挂载失败：{error}");
				return;
			}

			fs.AddParameter(EFileSystemParameter.ManifestDecryptor, new ResourceManifestDecryptor(key, algorithm));
			if (web)
			{
				fs.AddParameter(EFileSystemParameter.AssetBundleDecryptor, new ResourceBundleMemoryDecryptor(key, algorithm));
				fs.AddParameter(EFileSystemParameter.RawBundleDecryptor, new ResourceBundleMemoryDecryptor(key, algorithm));
			}
			else
			{
				fs.AddParameter(EFileSystemParameter.AssetBundleDecryptor, new ResourceBundleStreamDecryptor(key, algorithm));
				fs.AddParameter(EFileSystemParameter.RawBundleDecryptor, new ResourceBundleStreamDecryptor(key, algorithm));
			}
		}

		/// <summary>
		/// 请求资源版本号，失败返回 null。
		/// </summary>
		/// <param name="timeoutSeconds">单次请求超时（秒）。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>资源版本号；失败时返回 null，原因见 <see cref="LastError"/>。</returns>
		public static async UniTask<string> RequestVersionAsync(int timeoutSeconds, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			LastError = null;
			var reqOperation = DefaultPackage.RequestPackageVersionAsync(new RequestPackageVersionOptions(true, timeoutSeconds));
			// YooAsset 版本请求无 Token 参数：await 前后各查一次，取消时让调用方中止。
			await reqOperation;
			cancellationToken.ThrowIfCancellationRequested();
			if (reqOperation.Status == EOperationStatus.Succeeded)
				return reqOperation.PackageVersion;

			LastError = string.IsNullOrEmpty(reqOperation.Error) ? "请求资源版本失败" : reqOperation.Error;
			return null;
		}

		/// <summary>
		/// 更新资源清单，返回是否成功。
		/// </summary>
		/// <param name="version">资源版本号。</param>
		/// <param name="timeoutSeconds">单次请求超时（秒）。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>是否成功；失败原因见 <see cref="LastError"/>。</returns>
		public static async UniTask<bool> UpdateManifestAsync(string version, int timeoutSeconds, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			LastError = null;
			var updateOperation = DefaultPackage.LoadPackageManifestAsync(new LoadPackageManifestOptions(version, timeoutSeconds));
			// YooAsset 清单加载无 Token 参数：await 前后各查一次，取消时让调用方中止。
			await updateOperation;
			cancellationToken.ThrowIfCancellationRequested();
			if (updateOperation.Status == EOperationStatus.Succeeded)
				return true;

			LastError = string.IsNullOrEmpty(updateOperation.Error) ? "更新资源清单失败" : updateOperation.Error;
			return false;
		}

		/// <summary>
		/// 创建资源下载器（全量：未打标签的公共依赖 + 全部资源）。
		/// </summary>
		public static ResourceDownloaderOperation CreateDownloader() =>
			DefaultPackage.CreateResourceDownloader(new ResourceDownloaderOptions(s_downloadingMaxNum, s_failedTryAgainNum));

		/// <summary>
		/// 创建按标签过滤的资源下载器。
		/// YooAsset 语义：未打标签的 bundle 视为公共依赖始终包含，下载范围 = 公共依赖 + 指定标签 bundle。
		/// 首启按当前语言 tag 过滤（只下当前语种本地化 bundle），运行时切换语言前的补齐走 AssetModule。
		/// </summary>
		/// <param name="tags">资源标签数组（如语种名 English）；传 null 等价全量</param>
		public static ResourceDownloaderOperation CreateDownloader(string[] tags) =>
			DefaultPackage.CreateResourceDownloader(new ResourceDownloaderOptions(tags, s_downloadingMaxNum, s_failedTryAgainNum));

		/// <summary>
		/// 加载程序集字节文件(用于 AOT/Hotfix DLL)。
		/// 本项目将 DLL/AOT 以 .bytes(TextAsset) 形式打包，故通过 LoadAssetAsync&lt;Object&gt; 加载后取 TextAsset.bytes。
		/// </summary>
		/// <param name="location"> 资源路径。</param>
		/// <param name="cancellationToken">调用方生命周期取消令牌。</param>
		/// <returns>加载字节操作；失败时返回 null，取消时以取消结束。</returns>
		public static UniTask<byte[]> LoadDllBytesAsync(string location, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();

			LastError  = null;
			var tcs    = new UniTaskCompletionSource<byte[]>();
			var handle = DefaultPackage.LoadAssetAsync<Object>(location);

			// YooAsset 资源加载无 Token 参数：令牌取消时让等待方立即以取消结束；
			// 句柄与 bundle 仍由完成回调统一释放，避免取消后资源常驻。
			var registration = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));

			handle.Completed += h =>
			{
				registration.Dispose();

				// 加载失败：记录错误并以 null 结果完成，避免回调抛异常导致 await 永久挂起。
				if (h.Status != EOperationStatus.Succeeded)
				{
					LastError = $"加载原始文件失败: {location}, 错误信息: {h.Error}";
					FuLogger.LogError(LastError);
					h.Release();
					DefaultPackage.TryUnloadUnusedAsset(location); // AutoUnloadBundleWhenUnused=false 下仅 Release 不会卸载 bundle
					tcs.TrySetResult(null);
					return;
				}

				// 资源非 TextAsset（GetAssetObject 返回 null）：记录错误并以 null 结果完成。
				var textAsset = h.GetAssetObject<TextAsset>();
				if (textAsset == null)
				{
					LastError = $"加载的资源不是 TextAsset 或为空: {location}";
					FuLogger.LogError(LastError);
					h.Release();
					DefaultPackage.TryUnloadUnusedAsset(location);
					tcs.TrySetResult(null);
					return;
				}

				// 先取出字节（bytes 已复制到托管数组，此后不再需要该资源），再释放句柄并卸载 bundle：
				// 不释放则 provider 引用计数永不归零，DLL bundle 常驻，且每次 RestartGame 重跑启动流程再叠加一份
				var bytes = textAsset.bytes;
				h.Release();
				DefaultPackage.TryUnloadUnusedAsset(location);
				tcs.TrySetResult(bytes);
			};
			return tcs.Task;
		}

		/// <summary>
		/// 远端资源服务器定义，用于提供远端资源的下载地址。
		/// </summary>
		private class RemoteServices : IRemoteService
		{
			/// <summary>
			/// 远端资源服务器地址。
			/// </summary>
			private string HostServer { get; }

			/// <summary>
			/// 备用资源服务器地址。
			/// </summary>
			private string FallbackHostServer { get; }

			/// <summary>
			/// 初始化远端资源服务器定义。
			/// </summary>
			/// <param name="hostServer"> 远端资源服务器地址。</param>
			/// <param name="fallbackHostServer"> 备用资源服务器地址。</param>
			public RemoteServices(string hostServer, string fallbackHostServer)
			{
				HostServer         = hostServer;
				FallbackHostServer = fallbackHostServer;
			}

			/// <summary>
			/// 获取指定文件的所有远端候选地址，按优先级排序。
			/// </summary>
			/// <param name="fileName"> 资源文件名。</param>
			/// <returns>按优先级排序的远端候选地址列表。</returns>
			public IReadOnlyList<string> GetRemoteUrls(string fileName)
			{
				var urls = new List<string>(2);

				if (!string.IsNullOrEmpty(HostServer))
					urls.Add(HostServer + fileName);

				if (!string.IsNullOrEmpty(FallbackHostServer))
					urls.Add(FallbackHostServer + fileName);

				return urls;
			}
		}
	}
}