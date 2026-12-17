using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Audio;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;

namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 声音管理模块：配合资源管理模块完成声音资源加载/卸载，提供播放/暂停/停止控制与声音组管理。
	/// 边界：播放参数所有权按来源划分——模块自建参数由模块回收，调用方传入参数归调用方。
	/// </summary>
	public sealed partial class SoundModule : ModuleBase, ICancelAsync
	{

		/// <summary>
		/// 取消栅栏：内部 CTS + 在途计数 + 全部完成信号。每次 OnInit 重建（新生命周期 = 新 Token）。
		/// OnDispose 时 Cancel，在途音频/混音器加载随之取消；框架重启前经 CancelAllAsync 等待取消清理完成。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 取消令牌：模块销毁（OnDispose）后触发，在途操作观察它并中止。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 声音组字典，Key为声音组名称，Value为声音组对象
		/// </summary>
		private readonly Dictionary<string, SoundGroup> m_soundGroupDict = new();

		/// <summary>
		/// 记录正在加载的声音ID列表
		/// </summary>
		private readonly List<int> m_loadingSoundList = new();

		/// <summary>
		/// 记录在加载中但是需要释放的声音id集合，防止在加载声音过程中被停止播放的情况
		/// </summary>
		private readonly HashSet<int> m_loadingToReleaseSet = new();

		/// <summary>
		/// 由模块内部创建、所有权归模块的 SoundParams 集合。
		/// 用于区分参数来源：仅模块自身 Acquire 创建的参数由模块负责回收；
		/// 调用方传入的 SoundParams 所有权归调用方，模块不回收（避免回收调用方仍在复用的对象）。
		/// </summary>
		private readonly HashSet<SoundParams> m_ownedSoundParams = new();

		/// <summary>
		/// 由模块内部创建、所有权归模块的 SoundParams3D 集合（用途同 m_ownedSoundParams）。
		/// </summary>
		private readonly HashSet<SoundParams3D> m_ownedSoundParams3D = new();

		/// <summary>
		/// 资源管理模块
		/// </summary>
		private AssetModule m_assetModule;

		/// <summary>
		/// 事件管理模块
		/// </summary>
		private EventModule m_eventModule;

		/// <summary>
		/// 声音自增序列号(如果播放时指定，则使用指定的序列号，否则自动+1分配)
		/// </summary>
		private int m_serial;

		/// <summary>
		/// 混音器
		/// </summary>
		private AudioMixer m_audioMixer;

		/// <summary>
		/// 声音监听器
		/// </summary>
		private AudioListener m_audioListener;

		/// <summary>
		/// 音效设置持久化实现；由 Game 层在模块注册后经 SetPersistence 注入。
		/// </summary>
		private ISoundPersistence m_persistence;

		/// <summary>
		/// 获取声音组数量。
		/// </summary>
		public int SoundGroupCount => m_soundGroupDict.Count;

		/// <summary>
		/// 获取声音混响器。
		/// </summary>
		public AudioMixer AudioMixer => m_audioMixer;

		#region 声音组

		/// <summary>
		/// 是否存在指定声音组。
		/// </summary>
		/// <param name="groupName">声音组名称。</param>
		/// <returns>指定声音组是否存在。</returns>
		public bool HasSoundGroup(string groupName)
		{
			groupName.NotNullOrEmpty("[SoundModule]声音组名称");
			return m_soundGroupDict.ContainsKey(groupName);
		}

		/// <summary>
		/// 获取指定声音组。
		/// </summary>
		/// <param name="groupName">声音组名称。</param>
		/// <returns>要获取的声音组。</returns>
		public SoundGroup GetSoundGroup(string groupName)
		{
			groupName.NotNullOrEmpty("[SoundModule]声音组名称");
			return m_soundGroupDict.GetValueOrDefault(groupName);
		}

		/// <summary>
		/// 获取所有声音组。
		/// </summary>
		/// <returns>所有声音组。</returns>
		public SoundGroup[] GetAllSoundGroups()
		{
			var index   = 0;
			var results = new SoundGroup[m_soundGroupDict.Count];
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				results[index++] = soundGroup;
			}

			return results;
		}

		/// <summary>
		/// 获取所有声音组。
		/// </summary>
		/// <param name="results">所有声音组。</param>
		public void GetAllSoundGroups(List<SoundGroup> results)
		{
			results.NotNull(nameof(results));
			results.Clear();
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				results.Add(soundGroup);
			}
		}

		/// <summary>
		/// 注入声音组配置提供者并添加全部声音组（HotfixLauncher 在模块注册后调用）。
		/// </summary>
		/// <param name="provider">Game 层注入的配置提供者。</param>
		public void SetConfigProvider(ISoundConfigProvider provider)
		{
			var allRows = provider?.All;
			if (allRows == null || allRows.Length == 0)
			{
				FuLogger.LogFatal("声音组配置不存在或为空，SoundModule 初始化失败!");
				return;
			}

			foreach (var row in allRows)
			{
				if (AddSoundGroup(row)) continue;
				FuLogger.LogWarning($"添加声音组 '{row.Id}' 失败!");
			}
		}

		/// <summary>
		/// 增加声音组。
		/// </summary>
		/// <param name="row">声音组配置。</param>
		/// <returns>是否增加声音组成功。</returns>
		public bool AddSoundGroup(ISoundGroupConfig row)
		{
			row.NotNull(nameof(row));
			var groupName = row.Id.ToString();
			if (HasSoundGroup(groupName))
			{
				FuLogger.LogInfo($"声音组 '{groupName}' 已存在，不可重复添加!");
				return false;
			}

			var soundGroupGo = new GameObject($"Sound Group - {groupName}");
			soundGroupGo.transform.localScale = Vector3.one;

			// 声音组由模块持有、跨场景复用：LoadSceneMode.Single 会销毁场景内非常驻对象，
			// 不标记 DontDestroyOnLoad 则切场景后组与组内 agent 全部失效（模块持有的引用变成已销毁对象）。
			UnityEngine.Object.DontDestroyOnLoad(soundGroupGo);

			var soundGroup = soundGroupGo.GetOrAddComponent<SoundGroup>();
			soundGroup.Init(row, m_persistence);
			if (m_audioMixer != null) soundGroup.ApplyAudioMixer(m_audioMixer);
			m_soundGroupDict.Add(groupName, soundGroup);
			return true;
		}

		/// <summary>
		/// 注入音效设置持久化实现，并把已保存的音量/静音应用到已有音效组（不写盘）。
		/// </summary>
		/// <param name="persistence">音效设置持久化实现。</param>
		public void SetPersistence(ISoundPersistence persistence)
		{
			m_persistence = persistence;
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup == null) continue; // Unity teardown 时组对象可能已销毁
				soundGroup.SetPersistence(m_persistence);
			}
		}

		#endregion

		#region 停止播放声音

		/// <summary>
		/// 停止播放声音。
		/// </summary>
		/// <param name="serialId">要停止播放声音的序列编号。</param>
		/// <returns>是否停止播放声音成功。</returns>
		public bool StopSound(int serialId) => StopSound(serialId, 0);

		/// <summary>
		/// 停止播放声音。
		/// </summary>
		/// <param name="serialId">要停止播放声音的序列编号。</param>
		/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
		/// <returns>是否停止播放声音成功。</returns>
		public bool StopSound(int serialId, float fadeOutSeconds)
		{
			if (IsLoadingSound(serialId))
			{
				m_loadingToReleaseSet.Add(serialId);
				m_loadingSoundList.Remove(serialId);
				return true;
			}

			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup.StopSound(serialId, fadeOutSeconds))
					return true;
			}

			return false;
		}

		/// <summary>
		/// 停止所有已加载的声音。
		/// </summary>
		public void StopAllLoadedSounds() => StopAllLoadedSounds(0);

		/// <summary>
		/// 停止所有已加载的声音。
		/// </summary>
		/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
		public void StopAllLoadedSounds(float fadeOutSeconds)
		{
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				soundGroup.StopAllLoadedSounds(fadeOutSeconds);
			}
		}

		/// <summary>
		/// 停止所有正在加载的声音。
		/// </summary>
		public void StopAllLoadingSounds()
		{
			foreach (var serialId in m_loadingSoundList)
			{
				m_loadingToReleaseSet.Add(serialId);
			}

			m_loadingSoundList.Clear(); // 与 StopSound 对称：停止后不再占用加载列表，避免 IsLoadingSound 恒 true / serialId 残留
		}

		#endregion

		#region 暂停/恢复播放声音

		/// <summary>
		/// 暂停播放声音。
		/// </summary>
		/// <param name="serialId">要暂停播放声音的序列编号。</param>
		public void PauseSound(int serialId) => PauseSound(serialId, 0);

		/// <summary>
		/// 暂停播放声音。
		/// </summary>
		/// <param name="serialId">要暂停播放声音的序列编号。</param>
		/// <param name="fadeOutSeconds">声音淡出时间，以秒为单位。</param>
		public void PauseSound(int serialId, float fadeOutSeconds)
		{
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup.PauseSound(serialId, fadeOutSeconds)) return;
			}

			FuLogger.LogError($"找不到声音 '{serialId}'，已忽略本次暂停");
		}

		/// <summary>
		/// 恢复播放声音。
		/// </summary>
		/// <param name="serialId">要恢复播放声音的序列编号。</param>
		public void ResumeSound(int serialId) => ResumeSound(serialId, 0);

		/// <summary>
		/// 恢复播放声音。
		/// </summary>
		/// <param name="serialId">要恢复播放声音的序列编号。</param>
		/// <param name="fadeInSeconds">声音淡入时间，以秒为单位。</param>
		public void ResumeSound(int serialId, float fadeInSeconds)
		{
			foreach (var (_, soundGroup) in m_soundGroupDict)
			{
				if (soundGroup.ResumeSound(serialId, fadeInSeconds)) return;
			}

			FuLogger.LogError($"找不到声音 '{serialId}'，已忽略本次恢复");
		}

		#endregion
	}
}
