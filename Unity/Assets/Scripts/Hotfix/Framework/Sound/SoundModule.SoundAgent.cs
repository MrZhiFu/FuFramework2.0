using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Audio;
using YooAsset;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Entity;

namespace Hotfix.Framework.Sound
{
	public partial class SoundModule
	{
		/// <summary>
		/// 声音播放代理：封装 AudioSource 完成播放/暂停/停止/重置/渐入渐出，支持绑定实体或 3D 位置，
		/// 并暴露长度/播放位置/静音/循环/优先级/音量/音调/声相/空间混合/最大距离/多普勒等级等属性。
		/// </summary>
		public sealed partial class SoundAgent : MonoBehaviour
		{
			/// <summary>
			/// 资源管理模块。
			/// </summary>
			private AssetModule m_assetModule;

			/// <summary>
			/// 所在的声音组。
			/// </summary>
			private SoundGroup m_soundGroup;

			/// <summary>
			/// 声音资源。
			/// </summary>
			private object m_soundAsset;

			/// <summary>
			/// 声音资源句柄。随播放持有，Reset 时释放（先于 UnloadAsset，使引用计数归零后可真正卸载）。
			/// 同一路径并发播放时各自持有句柄，互不影响。
			/// </summary>
			private AssetHandle m_soundAssetHandle;

			/// <summary>
			/// 在声音组内是否静音。
			/// </summary>
			private bool m_muteInSoundGroup;

			/// <summary>
			/// 在声音组内音量大小。
			/// </summary>
			private float m_volumeInSoundGroup;

			/// <summary>
			/// 播放声音的AudioSource组件
			/// </summary>
			private AudioSource m_audioSource;

			/// <summary>
			/// 声音绑定的实体
			/// </summary>
			private EntityLogic m_bindingEntityLogic;

			/// <summary>
			/// 在途音量渐变的取消源。每次发起渐变时重建；被新的渐变/停止/暂停/重置/销毁打断时取消并释放。
			/// </summary>
			private CancellationTokenSource m_fadeCts;


			/// <summary>
			/// 获取或设置声音的序列编号。
			/// </summary>
			public int SerialId { get; set; }

			/// <summary>
			/// 声音资源全路径。
			/// </summary>
			private string SoundAssetPath { get; set; }

			/// <summary>
			/// 获取声音创建时间。
			/// </summary>
			internal DateTime SetSoundAssetTime { get; private set; }


			/// <summary>
			/// 获取或设置播放位置(以秒为单位)。
			/// </summary>
			public float Time
			{
				get => m_audioSource.time;
				set => m_audioSource.time = value;
			}

			/// <summary>
			/// 获取或设置是否静音。
			/// </summary>
			public bool Mute
			{
				get => m_audioSource.mute;
				set => m_audioSource.mute = value;
			}

			/// <summary>
			/// 获取或设置是否循环播放。
			/// </summary>
			public bool Loop
			{
				get => m_audioSource.loop;
				set => m_audioSource.loop = value;
			}

			/// <summary>
			/// 获取或设置声音优先级。
			/// </summary>
			public int Priority
			{
				get => 128 - m_audioSource.priority;
				set => m_audioSource.priority = 128 - value;
			}

			/// <summary>
			/// 获取或设置音量大小。
			/// </summary>
			public float Volume
			{
				get => m_audioSource.volume;
				set
				{
					m_audioSource.volume = value;
					m_targetVolume       = m_audioSource.volume;
				}
			}

			/// <summary>
			/// 获取或设置声音音调。
			/// </summary>
			public float Pitch
			{
				get => m_audioSource.pitch;
				set => m_audioSource.pitch = value;
			}

			/// <summary>
			/// 获取或设置声音立体声声相。
			/// </summary>
			public float PanStereo
			{
				get => m_audioSource.panStereo;
				set => m_audioSource.panStereo = value;
			}

			/// <summary>
			/// 获取或设置声音空间混合量。
			/// </summary>
			public float SpatialBlend
			{
				get => m_audioSource.spatialBlend;
				set => m_audioSource.spatialBlend = value;
			}

			/// <summary>
			/// 获取或设置声音最大距离。
			/// </summary>
			public float MaxDistance
			{
				get => m_audioSource.maxDistance;
				set => m_audioSource.maxDistance = value;
			}

			/// <summary>
			/// 获取或设置声音多普勒等级。
			/// </summary>
			public float DopplerLevel
			{
				get => m_audioSource.dopplerLevel;
				set => m_audioSource.dopplerLevel = value;
			}

			/// <summary>
			/// 获取或设置在声音组内是否静音。
			/// </summary>
			public bool MuteInSoundGroup
			{
				get => m_muteInSoundGroup;
				set
				{
					m_muteInSoundGroup = value;
					RefreshMute();
				}
			}

			/// <summary>
			/// 获取或设置在声音组内音量大小。
			/// </summary>
			public float VolumeInSoundGroup
			{
				get => m_volumeInSoundGroup;
				set
				{
					m_volumeInSoundGroup = value;
					RefreshVolume();
				}
			}


			/// <summary>
			/// 获取当前是否正在播放。
			/// </summary>
			public bool IsPlaying => m_audioSource && m_audioSource.isPlaying;

			/// <summary>
			/// 获取声音长度。
			/// </summary>
			public float Length => m_audioSource && m_audioSource.clip ? m_audioSource.clip.length : 0f;


			/// <summary>
			/// 初始化声音代理的新实例。
			/// </summary>
			/// <param name="soundGroup">所在的声音组。</param>
			public void Init(SoundGroup soundGroup)
			{
				soundGroup.NotNull(nameof(soundGroup));
				m_assetModule = ModuleManager.GetModule<AssetModule>();
				m_isAppPause  = ModuleManager.GetModule<SoundModule>()?.IsApplicationPaused ?? false;

				m_soundGroup       = soundGroup;
				SerialId           = 0;
				SoundAssetPath     = null;
				m_soundAsset       = null;
				m_soundAssetHandle = null;
				Reset();
			}

			/// <summary>
			/// 应用混音器输出分组（null = AudioSource 默认输出）。
			/// </summary>
			/// <param name="mixerGroup">混音器分组。</param>
			public void ApplyAudioMixerGroup(AudioMixerGroup mixerGroup)
			{
				if (m_audioSource == null) return;
				m_audioSource.outputAudioMixerGroup = mixerGroup;
			}

			private void Awake()
			{
				m_audioSource             = gameObject.GetOrAddComponent<AudioSource>();
				m_audioSource.playOnAwake = false;
				m_audioSource.rolloffMode = AudioRolloffMode.Custom;
			}

			private void Update()
			{
				// 只有已开始播放的声音可以自然结束，待播和暂停不触发完成回调。
				if (m_playbackState == EPlaybackState.Playing && !IsPlaying && m_audioSource.clip && Time >= Length)
				{
					FuLogger.LogInfo($"声音 '{m_audioSource.clip.name}' 播放完成!");
					m_playbackState = EPlaybackState.Idle;
					try
					{
						m_onPlayEnd?.Invoke();
					}
					finally
					{
						// 完成回调可能已在本代理播放新声音。
						if (m_playbackState == EPlaybackState.Idle) Reset();
					}

					return;
				}

				// 声音绑定的实体存在，则更新声音位置
				if (m_bindingEntityLogic)
					UpdateAgentPosition();
			}

			/// <summary>
			/// 随着绑定的实体位置更新声音位置。
			/// </summary>
			private void UpdateAgentPosition()
			{
				if (!m_bindingEntityLogic.Available)
				{
					Reset();
					return;
				}

				transform.position = m_bindingEntityLogic.CachedTransform.position;
			}

			/// <summary>
			/// 设置声音资源。
			/// </summary>
			/// <param name="soundAsset">声音资源。</param>
			/// <param name="soundAssetHandle">声音资源句柄（随播放持有，Reset 时释放）。</param>
			/// <returns>是否设置声音资源成功。</returns>
			internal bool SetSoundAsset(object soundAsset, AssetHandle soundAssetHandle)
			{
				Reset();
				// 先校验资源类型：非 AudioClip 时不设置状态（m_soundAsset/m_soundAssetHandle 保持 null），
				// 避免后续 Reset 因 m_soundAsset 非空而调 UnloadAsset(null) 抛异常；句柄由调用方（SoundGroup）释放。
				var audioClip = soundAsset as AudioClip;
				if (!audioClip) return false;

				m_soundAsset       = soundAsset;
				m_soundAssetHandle = soundAssetHandle;
				SetSoundAssetTime  = DateTime.UtcNow;
				m_audioSource.clip = audioClip;
				return true;
			}

			/// <summary>
			/// 设置声音绑定的实体。
			/// </summary>
			/// <param name="bindingEntity">声音绑定的实体。</param>
			public void SetBindingEntity(Entity.Entity bindingEntity)
			{
				m_bindingEntityLogic = bindingEntity.Logic;
				if (!m_bindingEntityLogic)
				{
					Reset();
					return;
				}

				UpdateAgentPosition();
			}

			/// <summary>
			/// 设置声音所在的世界坐标。
			/// </summary>
			/// <param name="wPos">声音所在的世界坐标。</param>
			public void SetWorldPosition(Vector3 wPos) => transform.position = wPos;

			/// <summary>
			/// 重置声音代理。
			/// </summary>
			public void Reset()
			{
				ResetPlayback();

				// 先释放句柄再卸载资源（托管操作，即使组件已被 Unity teardown 销毁也执行）：
				// 句柄不释放则 provider.RefCount 不为 0，UnloadAsset 的 TryUnloadUnusedAsset 永不生效
				if (m_soundAssetHandle != null)
				{
					m_soundAssetHandle.Release();
					m_soundAssetHandle = null;
				}

				if (m_soundAsset != null)
				{
					m_assetModule.UnloadAsset(SoundAssetPath);
					m_soundAsset = null;
				}
				SoundAssetPath = null; // 清理陈旧路径，避免后续误用
				SerialId       = 0;    // 清除序列编号：否则 StopSound(serialId) 会误匹配到已重置（未在播放）的代理

				// Unity 停止 Play 时组件可能已被 teardown 销毁：防御后续 Unity 对象访问（transform/AudioSource），避免"对象已销毁仍访问"警告
				if (this == null) return;

				transform.localPosition = Vector3.zero;
				m_audioSource.clip      = null;
				m_bindingEntityLogic    = null;

				SetSoundAssetTime  = DateTime.MinValue;
				Time               = 0;
				Pitch              = 1;
				Loop               = false;
				Priority           = 0;
				PanStereo          = 0;
				SpatialBlend       = 0;
				DopplerLevel       = 1;
				MaxDistance        = SoundModule.SOUND_MAX_DISTANCE;
				VolumeInSoundGroup = 1;
				MuteInSoundGroup   = false;
			}


			/// <summary>
			/// 刷新静音设置。
			/// </summary>
			internal void RefreshMute() => Mute = m_soundGroup.Mute || m_muteInSoundGroup;

			/// <summary>
			/// 刷新音量设置。
			/// </summary>
			internal void RefreshVolume() => Volume = m_soundGroup.Volume * m_volumeInSoundGroup;
		}
	}
}
