using System;
using FairyGUI;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using Hotfix.Framework.Web;
using Hotfix.Framework.Asset;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;
using YooAsset;
using Object = UnityEngine.Object;
using Utility = Hotfix.Framework.Core.Utility;

// ReSharper disable once CheckNamespace 禁用命名空间检查
// ReSharper disable once InconsistentNaming 禁用命名风格检查
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 自定义FUI的Loader加载器。
	/// 目标：提供一个自定义的Loader加载器，用于加载Loader的纹理资源。
	/// 功能:
	///     1. 实现了网络纹理资源和YooAsset包内纹理资源的加载。
	///     2. 实现了LRU缓存机制，避免重复加载资源。
	/// </summary>
	public sealed class CustomLoader : GLoader
	{
		/// <summary>
		/// Loader纹理LRU缓存
		/// </summary>
		private static FuLRUCache<string, TextureCacheEntry> s_cache = new(onEvict: OnCacheEvict);

		/// <summary>
		/// 每个地址只登记一次下载，所有控件共享其完成源。
		/// </summary>
		private static readonly Dictionary<string, UniTaskCompletionSource<NTexture>> sr_loadingTasks = new();

		/// <summary>
		/// 共享下载的生命周期由整批缓存持有。
		/// </summary>
		private static readonly CancellationTokenIssuer sr_batchIssuer = new();

		/// <summary>
		/// 本控件的外图请求序号，用于区分切换后又回到同地址的请求。
		/// </summary>
		private long m_sequence;

		/// <summary>
		/// 控件销毁时取消本地加载及对网络图片的等待。
		/// </summary>
		private readonly CancellationTokenIssuer m_issuer = new();

		/// <summary>
		/// 本加载器是否已被释放。
		/// </summary>
		private bool m_isDisposed;

		/// <summary>
		/// 释放：取消本加载器在途的纹理加载，并释放底层。
		/// </summary>
		public override void Dispose()
		{
			m_isDisposed = true;
			m_issuer.Dispose();
			base.Dispose();
		}

		/// <summary>
		/// 清空静态纹理缓存与加载任务登记（UIModule 销毁时调用）：
		/// 仍有控件使用的图片等最后一份引用归还后再释放。
		/// </summary>
		public static void ClearCache()
		{
			// 取消回调可能立即发起同地址的新请求，必须先隔离旧缓存。
			var previous = s_cache;
			s_cache      = new FuLRUCache<string, TextureCacheEntry>(onEvict: OnCacheEvict);
			sr_loadingTasks.Clear();
			sr_batchIssuer.Recreate();
			previous.Clear();
		}

		/// <summary>
		/// 纹理缓存条目，同时持有 NTexture 和 YooAsset 资源句柄
		/// </summary>
		private sealed class TextureCacheEntry
		{
			/// <summary>
			/// FairyGUI 纹理
			/// </summary>
			public NTexture m_Texture;

			/// <summary>
			/// YooAsset 资源句柄（非 YooAsset 资源时为 null）
			/// </summary>
			public AssetHandle m_AssetHandle;

			/// <summary>
			/// 缓存与显示图片的控件各持有一份引用。
			/// </summary>
			/// <param name="texture">本条目创建的纹理。</param>
			/// <param name="handle">本地资源句柄，网络图片为空。</param>
			public TextureCacheEntry(NTexture texture, AssetHandle handle = null)
			{
				m_Texture     = texture;
				m_AssetHandle = handle;
				texture.onRelease += OnRelease;
				texture.AddRef();
			}

			/// <summary>
			/// 同地址可能已重新加载，只释放本条目接管的资源。
			/// </summary>
			/// <param name="texture">引用归零的纹理。</param>
			private void OnRelease(NTexture texture)
			{
				if (!ReferenceEquals(texture, m_Texture)) return;

				texture.onRelease -= OnRelease;
				var handle = m_AssetHandle;
				m_Texture     = null;
				m_AssetHandle = null;
				try
				{
					texture.Dispose();
				}
				catch (Exception e)
				{
					FuLogger.LogError(e);
				}

				if (handle == null) return;

				try
				{
					string assetPath;
					try
					{
						assetPath = handle.GetAssetInfo().AssetPath;
					}
					finally
					{
						handle.Release();
					}

					ModuleManager.GetModule<AssetModule>()?.UnloadAsset(assetPath);
				}
				catch (Exception e)
				{
					FuLogger.LogError(e);
				}
			}
		}

		/// <summary>
		/// 缓存驱逐时只归还缓存持有的引用。
		/// </summary>
		/// <param name="key">被淘汰的缓存键</param>
		/// <param name="entry">被淘汰的缓存条目</param>
		private static void OnCacheEvict(string key, TextureCacheEntry entry) => entry?.m_Texture?.ReleaseRef();

		/// <summary>
		/// 入库失败时没有驱逐通知，需要主动归还缓存引用。
		/// </summary>
		/// <param name="address">图片地址。</param>
		/// <param name="entry">已持有缓存引用的新条目。</param>
		private static void PutTexture(string address, TextureCacheEntry entry)
		{
			try
			{
				s_cache.Put(address, entry);
			}
			catch
			{
				entry.m_Texture.ReleaseRef();
				throw;
			}
		}

		/// <summary>
		/// 缓存路径--"Application.persistentDataPath}/FUICache/images/"
		/// </summary>
		private static readonly string sr_cachePath = UtilityAOT.Path.AppHotfixResPath + "/FUICache/images/";

		/// <summary>
		/// 资源管理模块
		/// </summary>
		private readonly AssetModule m_assetModule;

		public CustomLoader()
		{
			m_assetModule = ModuleManager.GetModule<AssetModule>();
			if (m_assetModule == null)
			{
				throw new InvalidOperationException("[CustomLoader] 资源管理模块不存在!");
			}
		}

		/// <summary>
		/// 记录当前地址和请求序号，命中缓存也要让旧请求失效。
		/// </summary>
		protected override void LoadExternal()
		{
			if (m_isDisposed) return;

			LoadExternalAsync(url, ++m_sequence, sr_batchIssuer.Token).Forget();
		}

		/// <summary>
		/// 清空地址和切换包内图不会再次进入外图入口，必须同时核对地址。
		/// </summary>
		/// <param name="address">请求发起时的地址。</param>
		/// <param name="sequence">控件请求序号。</param>
		/// <param name="batchToken">缓存批次令牌。</param>
		/// <returns>当前控件是否仍等待该请求。</returns>
		private bool IsCurrent(string address, long sequence, CancellationToken batchToken)
		{
			return !m_isDisposed && !batchToken.IsCancellationRequested && sequence == m_sequence && address == url;
		}

		/// <summary>
		/// 加载外图，仅向仍匹配本次请求的控件回填结果。
		/// </summary>
		/// <param name="address">请求发起时的地址。</param>
		/// <param name="sequence">控件请求序号。</param>
		/// <param name="batchToken">缓存批次令牌。</param>
		/// <returns>本次控件加载任务。</returns>
		private async UniTask LoadExternalAsync(string address, long sequence, CancellationToken batchToken)
		{
			AssetHandle assetHandle = null;
			NTexture    pending     = null;
			try
			{
				if (address.IsNullOrWhiteSpace())
				{
					onExternalLoadFailed();
					return;
				}

				if (address.StartsWithFast("ui://"))
				{
					LoadContent();
					return;
				}

				if (s_cache.TryGet(address, out var cachedEntry))
				{
					onExternalLoadSuccess(cachedEntry.m_Texture);
					return;
				}

				var token = m_issuer.Token;
				NTexture texture;
				if (address.StartsWithFast("http://") || address.StartsWithFast("https://"))
				{
					// 控件仅取消自己的等待，共享下载由缓存批次负责取消。
					texture = await GetSharedTextureAsync(address, batchToken).AttachExternalCancellation(token);
				}
				else
				{
					assetHandle = await LoadTextureFromAssetAsync(address, token);
					if (!IsCurrent(address, sequence, batchToken)) return;

					if (s_cache.TryGet(address, out var existing))
					{
						texture = existing.m_Texture;
					}
					else
					{
						if (assetHandle == null || !assetHandle.IsDone)
						{
							onExternalLoadFailed();
							return;
						}

						var asset = assetHandle.GetAssetObject<Texture2D>();
						if (asset == null)
						{
							var path = assetHandle.GetAssetInfo().AssetPath;
							assetHandle.Release();
							assetHandle = null;
							m_assetModule.UnloadAsset(path);
							if (IsCurrent(address, sequence, batchToken)) onExternalLoadFailed();
							return;
						}

						// 本地纹理归资源提供方所有，缓存只接管句柄。
						texture = new NTexture(asset) { destroyMethod = DestroyMethod.None };
						var entry = new TextureCacheEntry(texture, assetHandle);
						assetHandle = null;
						pending     = texture;
						pending.AddRef();
						PutTexture(address, entry);
					}
				}

				if (!IsCurrent(address, sequence, batchToken)) return;

				if (texture != null && !texture.disposed && texture.nativeTexture != null)
					onExternalLoadSuccess(texture);
				else
					onExternalLoadFailed();
			}
			catch (OperationCanceledException)
			{
				// 控件或缓存结束生命周期时不显示错误图。
			}
			catch (Exception e)
			{
				if (IsCurrent(address, sequence, batchToken)) onExternalLoadFailed();
				FuLogger.LogError(e);
			}
			finally
			{
				pending?.ReleaseRef();
				assetHandle?.Release();
			}
		}

		/// <summary>
		/// 同地址的控件共享一个可多次等待的完成源。
		/// </summary>
		/// <param name="address">网络图片地址。</param>
		/// <param name="batchToken">缓存批次令牌。</param>
		/// <returns>缓存持有的纹理，失败返回空。</returns>
		private static UniTask<NTexture> GetSharedTextureAsync(string address, CancellationToken batchToken)
		{
			if (sr_loadingTasks.TryGetValue(address, out var existing)) return existing.Task;

			var source = new UniTaskCompletionSource<NTexture>();
			sr_loadingTasks.Add(address, source);
			StartSharedLoadAsync(address, source, batchToken).Forget();
			return source.Task;
		}

		/// <summary>
		/// 仅由下载方写缓存，在唤醒控件前移除本次登记，允许失败后立即重试。
		/// </summary>
		/// <param name="address">网络图片地址。</param>
		/// <param name="source">当前下载的完成源。</param>
		/// <param name="batchToken">缓存批次令牌。</param>
		/// <returns>共享下载任务。</returns>
		private static async UniTask StartSharedLoadAsync(string address, UniTaskCompletionSource<NTexture> source, CancellationToken batchToken)
		{
			Texture2D downloaded = null;
			NTexture  texture    = null;
			NTexture  pending    = null;
			try
			{
				downloaded = await LoadTextureFromNetworkAsync(address, batchToken);
				if (!batchToken.IsCancellationRequested && downloaded != null &&
				    sr_loadingTasks.TryGetValue(address, out var registered) && ReferenceEquals(registered, source))
				{
					// 首个等待者的回调可能驱逐图片，临时引用要保留到所有同步等待者收到结果。
					var target = new NTexture(downloaded) { destroyMethod = DestroyMethod.Destroy };
					var entry  = new TextureCacheEntry(target);
					downloaded = null;
					pending    = target;
					pending.AddRef();
					PutTexture(address, entry);
					texture = pending;
				}
			}
			catch (OperationCanceledException) when (batchToken.IsCancellationRequested)
			{
				// 由下方统一结束所有等待。
			}
			catch (Exception e)
			{
				FuLogger.LogError(e);
			}
			finally
			{
				try
				{
					if (sr_loadingTasks.TryGetValue(address, out var current) && ReferenceEquals(current, source))
						sr_loadingTasks.Remove(address);

					if (downloaded != null) Object.Destroy(downloaded);

					if (batchToken.IsCancellationRequested)
						source.TrySetCanceled(batchToken);
					else
						source.TrySetResult(texture);
				}
				finally
				{
					pending?.ReleaseRef();
				}
			}
		}

		/// <summary>
		/// 从网络加载纹理
		/// </summary>
		/// <param name="textureURL">纹理URL地址。</param>
		/// <param name="token">缓存批次令牌。</param>
		/// <returns>加载完成的Texture2D。</returns>
		private static async UniTask<Texture2D> LoadTextureFromNetworkAsync(string textureURL, CancellationToken token)
		{
			var textureHashName = Utility.Hash.MD5.Hash(textureURL);
			var texturePath     = $"{sr_cachePath}{textureHashName}.png";

			// 本地文件存在，直接读取(从StreamingAssets或persistentDataPath下)
			if (UtilityAOT.File.IsExists(texturePath))
			{
				return LoadTextureFromFile(texturePath, token);
			}

			// 从网络下载并保存到本地缓存(persistentDataPath)
			if (!Directory.Exists(sr_cachePath))
				Directory.CreateDirectory(sr_cachePath);

			var webBufferResult = await ModuleManager.GetModule<WebModule>().GetToBytesAsync(textureURL, token);
			token.ThrowIfCancellationRequested();
			if (webBufferResult.IsNull() || webBufferResult.Result.IsNull() || webBufferResult.Result.Length == 0)
			{
				FuLogger.LogError($"网络图片下载失败: {textureURL}");
				return null;
			}

			return DecodeTexture(webBufferResult.Result, texturePath, token);
		}

		/// <summary>
		/// 解析图片，成功且缓存批次仍有效时才写入磁盘。
		/// </summary>
		/// <param name="bytes">图片内容。</param>
		/// <param name="cachePath">网络图片的缓存路径，读取本地文件时为空。</param>
		/// <param name="token">缓存批次令牌。</param>
		/// <returns>解析成功的纹理。</returns>
		private static Texture2D DecodeTexture(byte[] bytes, string cachePath, CancellationToken token)
		{
			// LoadImage 会按图片尺寸重新分配纹理。
			var texture = new Texture2D(2, 2);
			try
			{
				if (!texture.LoadImage(bytes)) throw new InvalidDataException("图片解码失败");

				token.ThrowIfCancellationRequested();
				if (cachePath != null) UtilityAOT.File.WriteAllBytes(cachePath, bytes);
				return texture;
			}
			catch
			{
				Object.Destroy(texture);
				throw;
			}
		}

		/// <summary>
		/// 从资源管理模块加载纹理
		/// </summary>
		/// <param name="textureURL">资源路径。</param>
		/// <param name="token">控件令牌。</param>
		/// <returns>加载完成的资源句柄。</returns>
		private async UniTask<AssetHandle> LoadTextureFromAssetAsync(string textureURL, CancellationToken token)
		{
			var assetInfo = m_assetModule.GetAssetInfo(textureURL);
			if (assetInfo == null) return null;
			return await m_assetModule.LoadAssetAsync<Texture2D>(textureURL, token);
		}

		/// <summary>
		/// 从本地文件加载纹理
		/// </summary>
		/// <param name="path">文件路径。</param>
		/// <param name="token">缓存批次令牌。</param>
		/// <returns>加载完成的Texture2D，失败返回null。</returns>
		private static Texture2D LoadTextureFromFile(string path, CancellationToken token)
		{
			try
			{
				var buffer = UtilityAOT.File.ReadAllBytes(path);
				if (buffer.IsNull() || buffer.Length == 0)
				{
					FuLogger.LogError($"读取文件失败或文件为空: {path}");
					return null;
				}

				return DecodeTexture(buffer, null, token);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"从文件加载纹理异常: {path}, {e.Message}");
				return null;
			}
		}
	}
}
