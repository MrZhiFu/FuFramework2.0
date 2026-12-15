using System;
using System.Collections.Generic;
using Hotfix.Framework.Core;
using Hotfix.Framework.RedDot;
using Hotfix.Framework.Save;
using Hotfix.Game.LocalData;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Save
{
	/// <summary>
	/// 红点已读保存实现：记录哪些红点被点过，下次启动时恢复已读状态。
	/// </summary>
	public sealed class RedDotPersistence : IRedDotPersistence
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private readonly SaveService m_service;

		/// <summary>
		/// 已读红点键缓存。
		/// </summary>
		private readonly List<int> m_readKeys = new();

		/// <summary>
		/// 是否有尚未写盘的已读键变更。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 构造红点已读保存实现并注册数据提供者。
		/// </summary>
		/// <param name="saveService">存档服务。</param>
		public RedDotPersistence(SaveService saveService)
		{
			if (saveService == null)
				throw new ArgumentNullException(nameof(saveService), "[RedDotPersistence] 存档服务不能为空");

			m_service = saveService;
			m_service.Register(SaveKeys.RedDot, BuildDto, ApplyDto);
		}

		/// <summary>
		/// 读取存档中的已读键列表，并清除未落盘标记。
		/// </summary>
		/// <returns>已读红点键列表。</returns>
		public IReadOnlyList<int> Load()
		{
			m_readKeys.Clear();
			var dto = m_service.Load<RedDotSave>(SaveKeys.RedDot, out _);
			if (dto?.ReadKeys != null)
			{
				for (var i = 0; i < dto.ReadKeys.Count; i++)
					m_readKeys.Add(dto.ReadKeys[i]);
			}

			m_dirty = false;
			return new List<int>(m_readKeys);
		}

		/// <summary>
		/// 记录最新的已读键集合并标记待写盘。
		/// </summary>
		/// <param name="readKeys">已读红点键集合。</param>
		public void MarkDirty(IReadOnlyCollection<int> readKeys)
		{
			if (readKeys == null)
				throw new ArgumentNullException(nameof(readKeys), "[RedDotPersistence] 已读键集合不能为空");

			m_readKeys.Clear();
			foreach (var key in readKeys)
				m_readKeys.Add(key);

			m_dirty = true;
			m_service.MarkDirty(SaveKeys.RedDot);
		}

		/// <summary>
		/// 释放时若有未落盘变更则同步写盘，再注销数据提供者。
		/// </summary>
		public void Dispose()
		{
			if (m_dirty)
			{
				m_service.SaveSync(SaveKeys.RedDot, BuildDto());
				m_dirty = false;
			}

			m_service.Unregister(SaveKeys.RedDot);
		}

		/// <summary>
		/// 写回回调：用编辑后的已读键重建缓存，并通知红点模块即时更新运行时已读状态。
		/// </summary>
		/// <param name="dto">编辑后的红点数据（RedDotSave）。</param>
		/// <returns>接受数据返回 true；非 RedDotSave 返回 false。</returns>
		private bool ApplyDto(object dto)
		{
			if (dto is not RedDotSave save) return false;

			var readKeys = save.ReadKeys ?? new List<int>();
			MarkDirty(readKeys);
			ModuleManager.GetModule<RedDotModule>()?.ApplyReadState(readKeys);
			return true;
		}

		/// <summary>
		/// 构建当前已读键的数据快照。
		/// </summary>
		/// <returns>红点已读数据快照。</returns>
		private object BuildDto() => new RedDotSave { ReadKeys = new List<int>(m_readKeys) };
	}
}
