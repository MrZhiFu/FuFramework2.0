using System;
using YooAsset;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;

namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 声音管理模块——生命周期分部：初始化/释放、取消排水、监听器刷新与混音器加载。
	/// </summary>
	public sealed partial class SoundModule
	{
		/// <summary>
		/// 应用是否暂停，供晚于暂停通知创建的代理同步状态。
		/// </summary>
		internal bool IsApplicationPaused { get; private set; }

		/// <summary>
		/// 将应用暂停状态同步到已创建的声音组。
		/// </summary>
		/// <param name="pauseStatus">应用是否暂停。</param>
		protected internal override void OnApplicationPause(bool pauseStatus)
		{
			if (IsApplicationPaused == pauseStatus) return;

			IsApplicationPaused = pauseStatus;
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup != null) soundGroup.SetApplicationPaused(pauseStatus);
			}
		}

		/// <summary>
		/// 触发取消并等待在途操作完成清理后才返回。供框架重启取消清理。
		/// </summary>
		public async UniTask CancelAsync()
		{
			await m_barrier.CancelAsync(); // 等待在途音频/混音器加载取消清理完毕（含 PlaySound 取消路径上的播放参数回收）

			// 排水完成后才回收仍登记在案的所有权参数：此刻在途 PlaySound 已全部结束、不会再访问这两个集合，
			// 回收 + 清空安全；否则未回池的播放参数会让 ReferencePool 使用计数每次重启单向累积。
			RecycleAllOwnedSoundParams();
		}

		/// <summary>
		/// 回收全部仍登记的所有权播放参数并清空登记。
		/// <b>只允许在排水完成（在途计数归零）后调用</b>：在途 PlaySound 仍可能持有这些参数引用，
		/// 提前回收会把池对象交给新的持有者，造成同一实例被两处使用。
		/// </summary>
		private void RecycleAllOwnedSoundParams()
		{
			// 逐项回收后再清空：RecycleSoundParams/3D 走的是「先 Remove 再 Recycle」，
			// 此处回收掉的对象已不在集合内，在途路径的迟到回收会因 Remove 失败而安全跳过，不会二次回收。
			foreach (var soundParams in m_ownedSoundParams)
			{
				ReferencePool.Recycle(soundParams);
			}

			m_ownedSoundParams.Clear();

			foreach (var soundParams3D in m_ownedSoundParams3D)
			{
				ReferencePool.Recycle(soundParams3D);
			}

			m_ownedSoundParams3D.Clear();
		}

		/// <summary>
		/// 初始化
		/// </summary>
		protected internal override void OnInit()
		{
			m_barrier = new CancellationBarrier(); // 新生命周期 = 新 Token

			// 新生命周期必须从空的所有权登记起步：正常路径下 CancelAsync 排水后已回收并清空，
			// 这里兜底处理「未经 CancelAllAsync 的销毁路径」遗留的条目，杜绝跨重启隐式累积（ReferencePool 使用计数单向增长）。
			RecycleAllOwnedSoundParams();

			m_serial = 0;

			m_assetModule = ModuleManager.GetModule<AssetModule>();
			if (m_assetModule == null)
			{
				FuLogger.LogFatal("资源管理模块不存在!");
				return;
			}

			m_eventModule = ModuleManager.GetModule<EventModule>();
			if (m_eventModule == null)
			{
				FuLogger.LogFatal("事件组件不存在!");
				return;
			}

			// 添加AudioListener组件
			var audioListener = new GameObject($"SoundListener");

			// 监听器由模块持有、跨场景复用：LoadSceneMode.Single 会销毁场景内非常驻对象，
			// 不标记 DontDestroyOnLoad 则切场景后 m_audioListener 变成已销毁对象（RefreshAudioListener 抛异常）。
			UnityEngine.Object.DontDestroyOnLoad(audioListener);

			m_audioListener = audioListener.GetOrAddComponent<AudioListener>();

			// 加载混音器（声音组由 SetConfigProvider 注入配置后添加）
			LoadAudioMixerAsync().Forget();

			// 监听场景加载和卸载事件
			SceneManager.sceneLoaded   += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
		}

		/// <summary>
		/// 释放
		/// </summary>
		protected internal override void OnDispose()
		{
			m_barrier.Cancel(); // 随模块销毁取消在途音频/混音器加载

			// 释放所有组内 agent 句柄并销毁组 GameObject（含暂停/停止状态未播放的 agent，避免句柄/bundle 跨重启残留）。
			// Unity 停止 Play 时场景对象（SoundGroup/SoundAgent）可能已被 teardown 先于 ModuleManager.Dispose 销毁，跳过已销毁组。
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup == null) continue;
				soundGroup.ResetAllAgents();
				UnityEngine.Object.Destroy(soundGroup.gameObject);
			}

			m_soundGroupDict.Clear();
			m_loadingSoundList.Clear();
			m_loadingToReleaseSet.Clear();
			m_audioMixer = null;

			// 组销毁后释放持久化实现（由 Game 层注入，所有权随模块销毁归还）
			m_persistence?.Dispose();
			m_persistence = null;
			// 此处**不得**清空 m_ownedSoundParams / m_ownedSoundParams3D：
			// 在途 PlaySound 被取消后，其 catch 依赖这两个集合判定「参数是否由模块创建」才会回收，
			// 若在排水（CancelAllAsync → CancelAsync）之前置空，这些播放参数将永不回池，
			// 而 ReferencePool.ClearAll 保留计数 → 每次重启单向累积。
			// 生命周期内残留的所有权参数统一由 CancelAsync 排水完成后回收并清空（见 RecycleAllOwnedSoundParams）。

			SceneManager.sceneLoaded   -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;

			// 销毁 AudioListener 挂载的 SoundListener 对象（OnInit 会重建），避免重启后重复对象泄漏
			if (m_audioListener != null)
			{
				UnityEngine.Object.Destroy(m_audioListener.gameObject);
				m_audioListener = null;
			}
		}

		/// <summary>
		/// 场景加载成功时刷新AudioListener。
		/// </summary>
		/// <param name="scene">已加载的场景。</param>
		/// <param name="loadSceneMode">场景加载模式。</param>
		private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode loadSceneMode) => RefreshAudioListener();

		/// <summary>
		/// 场景卸载时刷新AudioListener。
		/// </summary>
		/// <param name="scene">已卸载的场景。</param>
		private void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene) => RefreshAudioListener();

		/// <summary>
		/// 刷新AudioListener。
		/// </summary>
		private void RefreshAudioListener()
		{
			// Unity 假 null 防护：SoundListener 对象可能已被销毁（场景 teardown / 模块重启先于本回调），
			// 直接访问 m_audioListener.enabled 会抛 MissingReferenceException 并逃逸到 SceneManager 回调。
			if (m_audioListener == null) return;

			m_audioListener.enabled = UnityEngine.Object.FindObjectsOfType<AudioListener>().Length <= 1;
		}

		/// <summary>
		/// 异步加载 AudioMixer 资源。
		/// </summary>
		private async UniTaskVoid LoadAudioMixerAsync()
		{
			// 登记在途：CancelAllAsync → CancelAsync 等待混音器加载的取消清理（句柄释放）结束，避免句柄跨生命周期残留
			using (m_barrier.Register())
			{
				try
				{
					var handle = await m_assetModule.LoadAssetAsync<AudioMixer>(AUDIO_MIXER_ASSET_PATH, m_barrier.Token);
					if (m_barrier.Token.IsCancellationRequested)
					{
						// SoundModule 自身销毁（重启）：中止在途混音器加载，释放句柄避免泄漏
						handle.Release();
						return;
					}
					if (handle.Status == EOperationStatus.Succeeded)
					{
						m_audioMixer = handle.GetAssetObject<AudioMixer>();

						// 混音器晚于声音组加载完成：补应用到已创建的组（组内代理已在 Init 中建好）
						foreach (var (_, soundGroup) in m_soundGroupDict)
						{
							if (soundGroup != null) soundGroup.ApplyAudioMixer(m_audioMixer);
						}
					}
					else
						FuLogger.LogFatal($"AudioMixer 加载失败: {AUDIO_MIXER_ASSET_PATH} - {handle.Error}");

					handle.Release(); // 释放句柄，AudioMixer 对象已由 m_audioMixer 持有
				}
				catch (Exception e)
				{
					FuLogger.LogFatal($"AudioMixer 加载异常: {AUDIO_MIXER_ASSET_PATH} - {e.Message}");
				}
			}
		}
	}
}
