using UnityEngine;
using UnityEngine.Audio;
using Hotfix.Framework.Core;
using System.Collections.Generic;

namespace Hotfix.Framework.Sound
{
	public partial class SoundModule
	{
		/// <summary>
		/// 声音组：管理组内声音代理的播放/停止/暂停/恢复，提供组级静音与音量设置（玩家设置经 ISoundPersistence 持久化）。
		/// </summary>
		public class SoundGroup : MonoBehaviour
		{
			/// <summary>
			/// 音效组 ID（持久化键，取自配置表 groupInfo.Id）。
			/// </summary>
			private int m_groupId;

			/// <summary>
			/// 音效设置持久化实现；null 表示尚未注入，降级为不持久化（仅保留内存中的组值）。
			/// </summary>
			private ISoundPersistence m_persistence;

			/// <summary>
			/// 声音播放代理列表
			/// </summary>
			private readonly List<SoundAgent> m_soundAgents = new();

			/// <summary>
			/// 当前应用的混音器分组（null = AudioSource 默认输出）。
			/// </summary>
			private AudioMixerGroup m_audioMixerGroup;

			/// <summary>
			/// 是否静音
			/// </summary>
			private bool m_mute;

			/// <summary>
			/// 声音组音量。
			/// </summary>
			private float m_volume;

			/// <summary>
			/// 获取声音组名称。
			/// </summary>
			public string Name { get; private set; }

			/// <summary>
			/// 获取或设置声音组中的声音是否允许被同优先级声音替换。
			/// </summary>
			public bool AllowBeReplacedBySamePriority { get; private set; }

			/// <summary>
			/// 获取声音代理数。
			/// </summary>
			public int SoundAgentCount => m_soundAgents.Count;

			/// <summary>
			/// 获取或设置声音组静音。
			/// </summary>
			public bool Mute
			{
				get => m_mute;
				set
				{
					if (value == m_mute) return;
					m_mute = value;
					SaveMuteSetting();
					foreach (var soundAgent in m_soundAgents)
					{
						soundAgent.RefreshMute();
					}
				}
			}

			/// <summary>
			/// 获取或设置声音组音量。
			/// </summary>
			public float Volume
			{
				get => m_volume;
				set
				{
					if (Mathf.Approximately(value, m_volume)) return;
					m_volume = value;
					SaveVolumeSetting();
					foreach (var soundAgent in m_soundAgents)
					{
						soundAgent.RefreshVolume();
					}
				}
			}

			/// <summary>
			/// 初始化声音组的新实例。
			/// </summary>
			/// <param name="groupInfo">声音组信息。</param>
			/// <param name="persistence">音效设置持久化实现；可为 null（尚未注入，不持久化）。</param>
			public void Init(ISoundGroupConfig groupInfo, ISoundPersistence persistence)
			{
				groupInfo.NotNull(nameof(groupInfo));
				Name                          = groupInfo.Id.ToString();
				AllowBeReplacedBySamePriority = groupInfo.AllowBeReplacedBySamePriority;
				m_groupId                     = (int)groupInfo.Id;
				m_persistence                 = persistence;

				// 还原玩家存储的设置；未存储过（首次启动/新增组）时回退配置表默认值。
				// 直接赋字段不走 setter：还原不应触发存储回写（无谓标脏）。
				// 代理创建（下方 AddSoundAgentHelper）经 SoundAgent.Init → Reset → RefreshVolume/RefreshMute
				// 应用组值，故须先设值后建代理。
				m_volume = LoadVolumeSetting(groupInfo.Volume);
				m_mute   = LoadMuteSetting(groupInfo.Mute);

				// 添加声音组辅助器中的声音播放代理辅助器
				for (var i = 0; i < groupInfo.AgentCount; i++)
				{
					AddSoundAgentHelper(i);
				}
			}

			/// <summary>
			/// 应用 AudioMixer：按声音组名匹配混音器分组，找不到时回落到 Master 分组；随后应用到已有代理。
			/// </summary>
			/// <param name="mixer">混音器；null 表示清空分组（回到 AudioSource 默认输出）。</param>
			public void ApplyAudioMixer(AudioMixer mixer)
			{
				m_audioMixerGroup = ResolveAudioMixerGroup(mixer, Name);
				foreach (var soundAgent in m_soundAgents)
				{
					soundAgent.ApplyAudioMixerGroup(m_audioMixerGroup);
				}
			}

			/// <summary>
			/// 按组名解析混音器分组；无同名分组时回落到 Master，再回落到 mixer 默认输出。
			/// </summary>
			/// <param name="mixer">混音器。</param>
			/// <param name="groupName">声音组名。</param>
			/// <returns>混音器分组；解析不到返回 null。</returns>
			private static AudioMixerGroup ResolveAudioMixerGroup(AudioMixer mixer, string groupName)
			{
				if (mixer == null) return null;

				var groups = mixer.FindMatchingGroups(groupName);
				if (groups is { Length: > 0 }) return groups[0];

				groups = mixer.FindMatchingGroups("Master");
				return groups is { Length: > 0 } ? groups[0] : mixer.outputAudioMixerGroup;
			}

			/// <summary>
			/// 注入音效设置持久化实现，并立即把已保存的音量/静音应用到本组（不写盘）。
			/// </summary>
			/// <param name="persistence">音效设置持久化实现；可为 null。</param>
			public void SetPersistence(ISoundPersistence persistence)
			{
				m_persistence = persistence;
				ApplyPersistence();
			}

			/// <summary>
			/// 从持久化实现重新读取本组音量与静音并应用到已有代理（直接赋字段，不触发写盘）。
			/// </summary>
			public void ApplyPersistence()
			{
				m_volume = m_persistence?.GetVolume(m_groupId, m_volume) ?? m_volume;
				m_mute   = m_persistence?.GetMute(m_groupId, m_mute) ?? m_mute;
				foreach (var soundAgent in m_soundAgents)
				{
					if (soundAgent == null) continue; // Unity teardown 时 agent 组件可能已销毁
					soundAgent.RefreshVolume();
					soundAgent.RefreshMute();
				}
			}

			/// <summary>
			/// 读取玩家存储的音量设置，未存储过时返回默认值。
			/// </summary>
			/// <param name="defaultValue">配置表默认音量。</param>
			/// <returns>玩家存储的音量，无存储时为配置表默认值。</returns>
			private float LoadVolumeSetting(float defaultValue)
				=> m_persistence?.GetVolume(m_groupId, defaultValue) ?? defaultValue;

			/// <summary>
			/// 读取玩家存储的静音设置，未存储过时返回默认值。
			/// </summary>
			/// <param name="defaultValue">配置表默认静音。</param>
			/// <returns>玩家存储的静音，无存储时为配置表默认值。</returns>
			private bool LoadMuteSetting(bool defaultValue)
				=> m_persistence?.GetMute(m_groupId, defaultValue) ?? defaultValue;

			/// <summary>
			/// 保存音量设置（仅标脏，立即写盘由持久化实现统一处理）。
			/// </summary>
			private void SaveVolumeSetting()
			{
				m_persistence?.SetVolume(m_groupId, m_volume); // 持久化缺失：降级为不持久化
			}

			/// <summary>
			/// 保存静音设置（仅标脏，立即写盘由持久化实现统一处理）。
			/// </summary>
			private void SaveMuteSetting()
			{
				m_persistence?.SetMute(m_groupId, m_mute); // 持久化缺失：降级为不持久化
			}

			/// <summary>
			/// 增加声音代理辅助器。
			/// </summary>
			/// <param name="idx">声音代理索引。</param>
			public void AddSoundAgentHelper(int idx)
			{
				var soundAgentGo = new GameObject($"Sound Agent - {idx}");
				soundAgentGo.transform.SetParent(transform);
				soundAgentGo.transform.localScale = Vector3.one;
				var soundAgent = soundAgentGo.GetOrAddComponent<SoundAgent>();
				soundAgent.Init(this);
				soundAgent.ApplyAudioMixerGroup(m_audioMixerGroup);
				m_soundAgents.Add(soundAgent);
			}

			/// <summary>
			/// 播放声音。
			/// </summary>
			/// <param name="playSoundInfo">播放时的声音信息。</param>
			/// <param name="errorCode">播放过程中可能出现的错误码。</param>
			/// <returns>用于播放的声音代理。</returns>
			public SoundAgent PlaySound(PlaySoundInfo playSoundInfo, out EPlaySoundErrorCode? errorCode)
			{
				errorCode = null;
				SoundAgent candidateAgent = null; // 候选播放代理

				if (playSoundInfo is null) return null;

				var targetPriority = playSoundInfo.SoundParams.Priority;

				// 分两级候选，避免「同优先级替换」把已选出的严格更低优先级候选顶替掉
				//（那会变成停掉同优先级、保留更低优先级，与注释意图相反）：
				//   - lowerPriorityCandidate：严格更低优先级中优先级最低者（须扫描全部代理，不能提前 break）
				//   - samePriorityCandidate ：同优先级中 SetSoundAssetTime 最早者，仅在无任何更低优先级候选时兜底
				SoundAgent lowerPriorityCandidate = null;
				SoundAgent samePriorityCandidate  = null;

				// 遍历所有声音播放代理，找到合适的代理播放声音
				foreach (var soundAgent in m_soundAgents)
				{
					// 1.优先使用空闲代理，暂停和待播仍占用代理。
					if (!soundAgent.IsOccupied)
					{
						candidateAgent = soundAgent;
						break;
					}

					// 2.所有代理均被占用，则找到优先级较低的代理，将其设置为候选代理
					// 不移除 break：须扫描全部代理以选出优先级最低者替换，否则首个较低优先级代理会截断后续更高优先级的声音
					if (soundAgent.Priority < targetPriority)
					{
						if (lowerPriorityCandidate == null || soundAgent.Priority < lowerPriorityCandidate.Priority)
							lowerPriorityCandidate = soundAgent;
					}
					// 3.所有代理均被占用，且找不到优先级较低的代理，则判断声音组中的声音是否设置了允许被同优先级声音替换，如果允许，则使用同优先级的代理作为候选代理。
					else if (AllowBeReplacedBySamePriority && soundAgent.Priority == targetPriority)
					{
						if (samePriorityCandidate == null || soundAgent.SetSoundAssetTime < samePriorityCandidate.SetSoundAssetTime)
							samePriorityCandidate = soundAgent;
					}
				}

				// 更低优先级候选优先于同优先级替换：只有完全没有更低优先级候选时才允许同优先级替换
				if (candidateAgent == null)
					candidateAgent = lowerPriorityCandidate ?? samePriorityCandidate;

				if (!candidateAgent)
				{
					playSoundInfo.SoundAssetHandle?.Release(); // 未被任何代理接管，释放句柄
					errorCode = EPlaySoundErrorCode.IgnoredBecauseLowPriority;
					return null;
				}

				if (!candidateAgent.SetSoundAsset(playSoundInfo.SoundAsset, playSoundInfo.SoundAssetHandle))
				{
					// SetSoundAsset 内部已 Reset（释放旧句柄），新句柄未被接管，需释放
					playSoundInfo.SoundAssetHandle?.Release();
					errorCode = EPlaySoundErrorCode.SetSoundAssetFailure;
					return null;
				}

				candidateAgent.SerialId           = playSoundInfo.SerialId;
				candidateAgent.Time               = playSoundInfo.SoundParams.Time;
				candidateAgent.Loop               = playSoundInfo.SoundParams.Loop;
				candidateAgent.Pitch              = playSoundInfo.SoundParams.Pitch;
				candidateAgent.Priority           = playSoundInfo.SoundParams.Priority;
				candidateAgent.PanStereo          = playSoundInfo.SoundParams.PanStereo;
				candidateAgent.MaxDistance        = playSoundInfo.SoundParams.MaxDistance;
				candidateAgent.SpatialBlend       = playSoundInfo.SoundParams.SpatialBlend;
				candidateAgent.DopplerLevel       = playSoundInfo.SoundParams.DopplerLevel;
				candidateAgent.MuteInSoundGroup   = playSoundInfo.SoundParams.IsMute;
				candidateAgent.VolumeInSoundGroup = playSoundInfo.SoundParams.Volume;

				// 使用代理播放声音
				candidateAgent.Play(playSoundInfo.SoundAssetPath, playSoundInfo.SoundParams.FadeInSeconds, playSoundInfo.OnPlayEnd);
				return candidateAgent;
			}

			/// <summary>
			/// 空闲代理重置为序号 0，不能遮挡显式使用该序号的声音。
			/// </summary>
			/// <param name="serialId">声音序列编号。</param>
			/// <returns>持有该声音的代理。</returns>
			private SoundAgent FindOccupiedAgent(int serialId)
			{
				foreach (var soundAgent in m_soundAgents)
				{
					if (soundAgent.SerialId == serialId && soundAgent.IsOccupied) return soundAgent;
				}

				return null;
			}

			/// <summary>
			/// 停止播放声音。
			/// </summary>
			/// <param name="serialId">要停止播放声音的序列编号。</param>
			/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
			/// <returns>是否停止播放声音成功。</returns>
			public bool StopSound(int serialId, float fadeOutSeconds)
			{
				var soundAgent = FindOccupiedAgent(serialId);
				if (!soundAgent) return false;

				soundAgent.Stop(fadeOutSeconds);
				return true;
			}

			/// <summary>
			/// 暂停播放声音。
			/// </summary>
			/// <param name="serialId">要暂停播放声音的序列编号。</param>
			/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
			/// <returns>是否暂停播放声音成功。</returns>
			public bool PauseSound(int serialId, float fadeOutSeconds)
			{
				var soundAgent = FindOccupiedAgent(serialId);
				if (!soundAgent) return false;

				soundAgent.Pause(fadeOutSeconds);
				return true;
			}

			/// <summary>
			/// 恢复播放声音。
			/// </summary>
			/// <param name="serialId">要恢复播放声音的序列编号。</param>
			/// <param name="fadeInSeconds">声音淡入时间，以秒为单位。</param>
			/// <returns>是否恢复播放声音成功。</returns>
			public bool ResumeSound(int serialId, float fadeInSeconds)
			{
				var soundAgent = FindOccupiedAgent(serialId);
				if (!soundAgent) return false;

				soundAgent.Resume(fadeInSeconds);
				return true;
			}

			/// <summary>
			/// 同步组内所有声音代理的应用暂停状态。
			/// </summary>
			/// <param name="paused">应用是否暂停。</param>
			internal void SetApplicationPaused(bool paused)
			{
				foreach (var soundAgent in m_soundAgents)
				{
					if (soundAgent != null) soundAgent.SetApplicationPaused(paused);
				}
			}

			/// <summary>
			/// 停止所有已加载的声音。
			/// </summary>
			/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
			public void StopAllLoadedSounds(float fadeOutSeconds)
			{
				foreach (var soundAgent in m_soundAgents)
				{
					if (soundAgent.IsOccupied)
						soundAgent.Stop(fadeOutSeconds);
				}
			}

			/// <summary>
			/// 重置所有声音播放代理（释放句柄，含暂停/停止状态未播放的代理）。
			/// 供模块 OnDispose 使用，避免重启时暂停中 agent 的句柄/bundle 残留。
			/// </summary>
			public void ResetAllAgents()
			{
				foreach (var soundAgent in m_soundAgents)
				{
					if (soundAgent == null) continue; // Unity teardown 时 agent 组件可能已销毁
					soundAgent.Reset();
				}
			}
		}
	}
}