using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Save;
using Hotfix.Framework.Sound;
using Hotfix.Game.LocalData;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Save
{
	/// <summary>
	/// 音效设置保存实现：按音效组记录音量和静音，写进本地存档。
	/// </summary>
	public sealed class SoundPersistence : ISoundPersistence
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private readonly SaveService m_service;

		/// <summary>
		/// 已保存的音效组设置，按音效组 ID 索引。
		/// </summary>
		private readonly Dictionary<int, SoundGroupSetting> m_groups = new();

		/// <summary>
		/// 是否有尚未确认落盘的变更（释放时据此同步落盘）。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 各音效组的配置默认音量（由 GetVolume 传入时缓存，供首次写入本组时补齐另一字段）。
		/// </summary>
		private readonly Dictionary<int, float> m_defaultVolumes = new();

		/// <summary>
		/// 各音效组的配置默认静音状态（由 GetMute 传入时缓存，供首次写入本组时补齐另一字段）。
		/// </summary>
		private readonly Dictionary<int, bool> m_defaultMutes = new();

		/// <summary>
		/// 构造音效设置保存实现：读取已有存档并注册数据提供者。
		/// </summary>
		/// <param name="saveService">存档服务。</param>
		public SoundPersistence(SaveService saveService)
		{
			if (saveService == null)
				throw new ArgumentNullException(nameof(saveService), "[SoundPersistence] 存档服务不能为空");

			m_service = saveService;

			var dto = m_service.Load<SoundSave>(SaveKeys.Sound, out _);
			if (dto?.Groups != null)
			{
				for (var i = 0; i < dto.Groups.Count; i++)
				{
					var group = dto.Groups[i];
					if (group == null) continue;
					m_groups[group.GroupId] = group;
				}
			}

			m_service.Register(SaveKeys.Sound, BuildDto, ApplyDto);
		}

		/// <summary>
		/// 读取音效组音量；未保存过时返回给定默认值。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="defaultValue">未保存时的默认音量。</param>
		/// <returns>音效组音量。</returns>
		public float GetVolume(int groupId, float defaultValue)
		{
			m_defaultVolumes[groupId] = defaultValue;
			return m_groups.TryGetValue(groupId, out var group) ? group.Volume : defaultValue;
		}

		/// <summary>
		/// 设置音效组音量；与已存值相同时不重复标脏。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="value">音量。</param>
		public void SetVolume(int groupId, float value)
		{
			if (!m_groups.TryGetValue(groupId, out var group))
			{
				// 首次写入本组时用已缓存的配置默认静音补齐另一字段，避免写成 proto 默认值 false
				var mute = m_defaultMutes.TryGetValue(groupId, out var defaultMute) && defaultMute;
				group = new SoundGroupSetting { GroupId = groupId, Volume = value, Mute = mute };
				m_groups[groupId] = group;
				m_dirty           = true;
				m_service.MarkDirty(SaveKeys.Sound);
				return;
			}

			if (Mathf.Approximately(group.Volume, value)) return;

			group.Volume = value;
			m_dirty      = true;
			m_service.MarkDirty(SaveKeys.Sound);
		}

		/// <summary>
		/// 读取音效组静音状态；未保存过时返回给定默认值。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="defaultValue">未保存时的默认静音状态。</param>
		/// <returns>是否静音。</returns>
		public bool GetMute(int groupId, bool defaultValue)
		{
			m_defaultMutes[groupId] = defaultValue;
			return m_groups.TryGetValue(groupId, out var group) ? group.Mute : defaultValue;
		}

		/// <summary>
		/// 设置音效组静音状态；与已存值相同时不重复标脏。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="value">是否静音。</param>
		public void SetMute(int groupId, bool value)
		{
			if (!m_groups.TryGetValue(groupId, out var group))
			{
				// 首次写入本组时用已缓存的配置默认音量补齐另一字段，避免写成 proto 默认值 0 导致下次静音
				var volume = m_defaultVolumes.TryGetValue(groupId, out var defaultVolume) ? defaultVolume : 0f;
				group = new SoundGroupSetting { GroupId = groupId, Volume = volume, Mute = value };
				m_groups[groupId] = group;
				m_dirty           = true;
				m_service.MarkDirty(SaveKeys.Sound);
				return;
			}

			if (group.Mute == value) return;

			group.Mute = value;
			m_dirty    = true;
			m_service.MarkDirty(SaveKeys.Sound);
		}

		/// <summary>
		/// 立即异步写盘全部音效组设置。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>写盘任务。</returns>
		public UniTask FlushAsync(CancellationToken token)
			=> m_service.SaveAsync(SaveKeys.Sound, BuildDto(), token);

		/// <summary>
		/// 释放时若有未确认落盘的变更则同步写盘，再注销数据提供者。
		/// </summary>
		public void Dispose()
		{
			if (m_dirty)
			{
				m_service.SaveSync(SaveKeys.Sound, BuildDto());
				m_dirty = false;
			}

			m_service.Unregister(SaveKeys.Sound);
		}

		/// <summary>
		/// 写回回调：用编辑后的音效数据重建持久化缓存，并让运行中的声音组重新读取音量/静音。
		/// </summary>
		/// <param name="dto">编辑后的音效数据（SoundSave）。</param>
		/// <returns>接受数据返回 true；非 SoundSave 返回 false。</returns>
		private bool ApplyDto(object dto)
		{
			if (dto is not SoundSave save) return false;

			m_groups.Clear();
			if (save.Groups != null)
			{
				for (var i = 0; i < save.Groups.Count; i++)
				{
					var group = save.Groups[i];
					if (group != null) m_groups[group.GroupId] = group;
				}
			}

			m_dirty = true;
			m_service.MarkDirty(SaveKeys.Sound);

			// 把新值刷回运行中的声音组（ApplyPersistence 只读持久化并刷新代理，不写盘）
			var soundModule = ModuleManager.GetModule<SoundModule>();
			var groups = soundModule?.GetAllSoundGroups();
			if (groups == null) return true;
			for (var i = 0; i < groups.Length; i++)
			{
				groups[i]?.ApplyPersistence();
			}

			return true;
		}

		/// <summary>
		/// 构建可供写盘的数据快照；每个音效组都新建对象，供后台线程安全序列化。
		/// </summary>
		/// <returns>音效设置数据快照。</returns>
		private object BuildDto()
		{
			var dto = new SoundSave();
			foreach (var pair in m_groups)
			{
				var source = pair.Value;
				dto.Groups.Add(new SoundGroupSetting
				{
					GroupId = source.GroupId,
					Volume  = source.Volume,
					Mute    = source.Mute
				});
			}

			return dto;
		}
	}
}
