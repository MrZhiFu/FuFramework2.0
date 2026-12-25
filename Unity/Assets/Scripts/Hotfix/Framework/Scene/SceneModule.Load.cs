using System;
using System.Threading;
using YooAsset;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;
using System.Collections.Generic;
using AOT.Framework.Core.Utility;
using UnityEngine.SceneManagement;

// ReSharper disable once CheckNamespace
// ReSharper disable NotAccessedField.Local
// ReSharper disable UnusedMember.Global
namespace Hotfix.Framework.Scene
{
	/// <summary>
	/// 场景管理模块的场景加载部分：加载场景并广播进度与结果。
	/// </summary>
	public sealed partial class SceneModule : ModuleBase, ICancelAsync
	{
		#region 加载场景

		/// <summary>
		/// 加载场景。
		/// </summary>
		/// <param name="sceneAssetName">场景资源路径。</param>
		/// <param name="token">取消令牌。</param>
		/// <param name="sceneMode">加载模式。</param>
		/// <param name="userData">用户自定义数据。</param>
		public UniTask<SceneHandle> LoadSceneByNameAsync(string sceneAssetName, CancellationToken token, LoadSceneMode sceneMode = LoadSceneMode.Additive, object userData = null)
		{
			if (string.IsNullOrEmpty(sceneAssetName)) throw new InvalidOperationException("[SceneModule] 场景资源名称不能为空!.");
			var sceneAssetPath = UtilityAOT.AssetPath.GetScenePath(sceneAssetName);
			return LoadSceneAsync(sceneAssetPath, token, sceneMode, userData);
		}


		/// <summary>
		/// 加载场景。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="token">取消令牌。</param>
		/// <param name="sceneMode">场景加载模式。</param>
		public async UniTask<SceneHandle> LoadSceneAsync(string sceneAssetPath, CancellationToken token, LoadSceneMode sceneMode = LoadSceneMode.Additive, object userData = null)
		{
			if (string.IsNullOrEmpty(sceneAssetPath))
			{
				FuLogger.LogError("场景资源路径为空，已忽略本次加载");
				return null;
			}

			if (!sceneAssetPath.StartsWith("Assets/", StringComparison.Ordinal) || !sceneAssetPath.EndsWith(".unity", StringComparison.Ordinal))
			{
				FuLogger.LogError($"场景资源路径 '{sceneAssetPath}' 格式错误，已忽略本次加载");
				return null;
			}

			if (IsUnloading(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 正在卸载中，已忽略本次加载");
				return null;
			}

			if (IsLoading(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 正在加载中，已忽略本次加载");
				return null;
			}

			if (IsLoaded(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 已被加载过，不能重复加载，已忽略本次加载");
				return null;
			}

			// await 前置位：先登记 loading 状态拦截并发同路径加载（m_loadingSceneDict 需 await 完成拿到 handle 才能登记）
			m_loadingSceneSet.Add(sceneAssetPath);
			var capturedToken = m_barrier.Token; // 发起时捕获生命周期 Token：重启后旧在途加载据此识别并拒绝写回新生命周期
			try
			{
				var sceneName            = GetSceneName(sceneAssetPath);
				var sceneOperationHandle = await m_assetModule.LoadSceneAsync(sceneAssetPath, sceneMode, token, onProgress: p => OnLoadSceneProgress(sceneName, p, userData, capturedToken));
				// 模块已销毁/生命周期变更/调用方取消（重启期间在途加载）：释放句柄、不登记，抛 OperationCanceledException
				if (capturedToken.IsCancellationRequested || capturedToken != m_barrier.Token || token.IsCancellationRequested)
				{
					// 此刻场景已加载成功：SceneHandle.Release() 不会卸载 Unity 场景，必须显式卸载，
					// 否则场景既不进 m_loadedSceneDict（IsLoaded 为 false，无法再走 UnloadScene）又真实驻留，成为不可回收的孤儿场景。
					sceneOperationHandle.UnloadSceneAsync().Completed += _ =>
					{
						if (sceneOperationHandle.IsValid) sceneOperationHandle.Release();
					};
					throw new OperationCanceledException(capturedToken);
				}

				m_loadingSceneDict.Add(sceneAssetPath, new SceneHandleData(sceneOperationHandle, userData));
				sceneOperationHandle.Completed += OnLoadSceneCompleted;
				return sceneOperationHandle;
			}
			catch (OperationCanceledException)
			{
				// 取消属调用方/生命周期主动中止，不是加载失败：不广播失败事件
				throw;
			}
			catch (Exception e)
			{
				// AssetModule 以异常表达加载失败：先转播失败事件，再原样抛出（调用方仍按异常契约处理）
				if (!capturedToken.IsCancellationRequested && capturedToken == Token && EventRegister != null)
				{
					var failureArgs = LoadSceneFailureEventArgs.Create(GetSceneName(sceneAssetPath), EOperationStatus.Failed, e.Message, userData);
					EventRegister.Broadcast(failureArgs);
				}

				throw;
			}
			finally
			{
				// 重启后同路径可能已被新请求占用。
				if (capturedToken == Token) m_loadingSceneSet.Remove(sceneAssetPath);
			}
		}

		#endregion

		#region 加载场景回调

		/// <summary>
		/// 加载场景进度回调（LoadSceneAsync 每帧上报，供加载界面显示进度）。
		/// </summary>
		/// <param name="sceneName">场景名称。</param>
		/// <param name="progress">加载进度（0~1）。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="capturedToken">加载发起时的模块生命周期令牌。</param>
		private void OnLoadSceneProgress(string sceneName, float progress, object userData, CancellationToken capturedToken)
		{
			if (capturedToken.IsCancellationRequested || capturedToken != Token) return;
			var loadSceneUpdateEventArgs = LoadSceneUpdateEventArgs.Create(sceneName, progress, userData);
			EventRegister.Broadcast(loadSceneUpdateEventArgs);
		}

		/// <summary>
		/// 加载场景完成回调。
		/// </summary>
		/// <param name="sceneHandle">场景句柄。</param>
		private void OnLoadSceneCompleted(SceneHandle sceneHandle)
		{
			if (sceneHandle == null)
			{
				FuLogger.LogError("场景句柄为空，已忽略本次加载完成处理");
				return;
			}

			if (!sceneHandle.IsValid) return;
			// 模块已销毁（OnDispose 已清空字典）：不登记，释放句柄避免泄漏
			if (Token.IsCancellationRequested)
			{
				sceneHandle.Release();
				return;
			}

			var assetPath = sceneHandle.GetAssetInfo().AssetPath;
			if (!m_loadingSceneDict.TryGetValue(assetPath, out var sceneHandleData) || sceneHandleData.m_SceneHandle != sceneHandle) return;
			m_loadingSceneDict.Remove(assetPath);

			// 失败句柄由 AssetModule 的异常契约拦截（LoadSceneAsync 的 catch 中广播失败事件并重抛），
			// 正常不会进入本回调；保留防御兜底，避免契约变化时把失败句柄登记为已加载。
			if (sceneHandle.Status != EOperationStatus.Succeeded)
			{
				sceneHandle.Release();
				return;
			}

			// 加载成功：登记已加载字典（失败不登记，否则 IsLoaded 恒 true 导致无法重试）
			m_loadedSceneDict.Add(assetPath, new LoadedSceneData(sceneHandle));
			FuLogger.LogInfo($"加载场景 '{sceneHandle.SceneName}' 成功！");
			var loadSceneSuccessEventArgs = LoadSceneSuccessEventArgs.Create(sceneHandle.SceneName, sceneHandleData.m_UserData);
			EventRegister.Broadcast(loadSceneSuccessEventArgs);
		}

		#endregion

	}
}
