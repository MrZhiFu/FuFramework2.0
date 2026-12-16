using System;
using System.Collections.Generic;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.Save;
using Hotfix.Game.LocalData;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Save
{
	/// <summary>
	/// 引导进度存档实现：以两个 Id 列表（完成引导组/完成步骤）交给统一的 SaveService 保存到本地存档。
	/// </summary>
	public sealed class GuidePersistence : IGuidePersistence
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private readonly SaveService m_service;

		/// <summary>
		/// 已完成引导组 Id 缓存。
		/// </summary>
		private readonly List<int> m_completedGuideIds = new();

		/// <summary>
		/// 已完成步骤 Id 缓存。
		/// </summary>
		private readonly List<int> m_finishedSteps = new();

		/// <summary>
		/// 是否有尚未写盘的进度变更。
		/// </summary>
		private bool m_dirty;

		/// <summary>
		/// 构造并注册数据提供者。
		/// </summary>
		/// <param name="saveService">存档服务。</param>
		public GuidePersistence(SaveService saveService)
		{
			if (saveService == null)
				throw new ArgumentNullException(nameof(saveService), "[GuidePersistence] 存档服务不能为空");

			m_service = saveService;
			m_service.Register(SaveKeys.Guide, BuildDto, ApplyDto);
		}

		/// <summary>
		/// 读取存档进度并填出列表。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		/// <returns>存在有效存档且至少有一条进度时返回 true。</returns>
		public bool Load(out List<int> completedGuideIds, out List<int> finishedSteps)
		{
			m_completedGuideIds.Clear();
			m_finishedSteps.Clear();
			var dto = m_service.Load<GuideSave>(SaveKeys.Guide, out _);
			if (dto != null)
			{
				if (dto.CompletedGuideIds != null) m_completedGuideIds.AddRange(dto.CompletedGuideIds);
				if (dto.FinishedSteps != null) m_finishedSteps.AddRange(dto.FinishedSteps);
			}

			m_dirty = false;
			completedGuideIds = new List<int>(m_completedGuideIds);
			finishedSteps     = new List<int>(m_finishedSteps);
			return dto != null && (completedGuideIds.Count > 0 || finishedSteps.Count > 0);
		}

		/// <summary>
		/// 记录进度快照并标记待写盘。
		/// </summary>
		/// <param name="completedGuideIds">已完成的引导组 Id 列表。</param>
		/// <param name="finishedSteps">已完成的步骤 Id 列表。</param>
		public void MarkDirty(IReadOnlyCollection<int> completedGuideIds, IReadOnlyCollection<int> finishedSteps)
		{
			m_completedGuideIds.Clear();
			if (completedGuideIds != null)
			{
				foreach (var id in completedGuideIds) m_completedGuideIds.Add(id);
			}

			m_finishedSteps.Clear();
			if (finishedSteps != null)
			{
				foreach (var id in finishedSteps) m_finishedSteps.Add(id);
			}

			m_dirty = true;
			m_service.MarkDirty(SaveKeys.Guide);
		}

		/// <summary>
		/// 释放：有未保存的变更时先同步写入本地存档，再注销。
		/// </summary>
		public void Dispose()
		{
			if (m_dirty)
			{
				m_service.SaveSync(SaveKeys.Guide, BuildDto());
				m_dirty = false;
			}

			m_service.Unregister(SaveKeys.Guide);
		}

		/// <summary>
		/// 存档编辑器写回回调：重建缓存并刷新运行中的引导模块进度。
		/// </summary>
		/// <param name="dto">写回的存档数据（GuideSave）。</param>
		/// <returns>接受数据返回 true；非 GuideSave 返回 false。</returns>
		private bool ApplyDto(object dto)
		{
			if (dto is not GuideSave save) return false;
			var completed = save.CompletedGuideIds ?? new List<int>();
			var steps = save.FinishedSteps ?? new List<int>();
			MarkDirty(completed, steps);
			ModuleManager.GetModule<GuideModule>()?.ApplyProgress(completed, steps);
			return true;
		}

		/// <summary>
		/// 构建存档快照：新建列表，供后台线程安全序列化。
		/// </summary>
		/// <returns>引导进度数据快照。</returns>
		private object BuildDto()
		{
			return new GuideSave
			{
				CompletedGuideIds = new List<int>(m_completedGuideIds),
				FinishedSteps     = new List<int>(m_finishedSteps),
			};
		}
	}
}
