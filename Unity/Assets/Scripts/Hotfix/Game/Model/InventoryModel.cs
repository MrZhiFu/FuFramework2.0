using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using Hotfix.Framework.Model;
using Hotfix.Framework.Save;
using Hotfix.Game.LocalData;
using Hotfix.Game.Save;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Model
{
	/// <summary>
	/// 背包运行时模型：物品列表；存档由 InventorySave 承载。
	/// </summary>
	public sealed class InventoryModel : BaseModel
	{
		/// <summary>
		/// 存档绑定（加载、标脏、落盘）。
		/// </summary>
		private readonly SaveBinding<InventoryModel, InventorySave> m_binding;

		/// <summary>
		/// 背包物品列表。
		/// </summary>
		private readonly List<ItemSave> m_items = new();

		/// <summary>
		/// 存档加载失败（损坏）标记：为 true 时不用默认值覆盖原档。
		/// </summary>
		private bool m_loadFailed;

		/// <summary>
		/// 背包容量。
		/// </summary>
		public int Capacity { get; private set; }

		/// <summary>
		/// 物品数量。
		/// </summary>
		public int ItemCount => m_items.Count;

		/// <summary>
		/// 构造并建立存档绑定。
		/// </summary>
		public InventoryModel()
		{
			var service = ModuleManager.GetModule<SaveModule>()?.Service;
			m_binding = new SaveBinding<InventoryModel, InventorySave>(service, SaveKeys.Inventory, this, ToDto, Apply);
		}

		/// <summary>
		/// 初始化：加载存档或首次初始化。
		/// </summary>
		protected override void OnInitData()
		{
			if (m_binding.Load(out var status))
				return;

			if (status == ELoadStatus.Missing)
			{
				OnFirstInitData();
				return;
			}

			// Corrupt：保留原档，不写默认值
			m_loadFailed = true;
		}

		/// <summary>
		/// 添加物品。
		/// </summary>
		/// <param name="itemId">物品 ID。</param>
		/// <param name="count">数量。</param>
		public void AddItem(int itemId, int count)
		{
			m_items.Add(new ItemSave { ItemId = itemId, Count = count, Level = 1 });
			m_binding.MarkDirty();
		}

		/// <summary>
		/// 立即异步落盘。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>落盘任务。</returns>
		public UniTask FlushAsync(CancellationToken token) => m_binding.SaveAsync(token);

		/// <summary>
		/// 释放时同步落盘并解绑；加载失败时不落盘，避免覆盖损坏原档。
		/// </summary>
		protected override void OnDispose()
		{
			if (!m_loadFailed)
				m_binding.SaveSync();

			m_binding.Unregister();
			base.OnDispose();
		}

		/// <summary>
		/// 首次初始化：存档不存在时把容量置零。
		/// </summary>
		private void OnFirstInitData() => Capacity = 0;

		/// <summary>
		/// 把运行时模型转换为存档 DTO（物品逐项复制，供后台线程安全序列化）。
		/// </summary>
		/// <param name="model">背包运行时模型。</param>
		/// <returns>存档 DTO。</returns>
		private static InventorySave ToDto(InventoryModel model)
		{
			var dto = new InventorySave { Capacity = model.Capacity };
			for (var i = 0; i < model.m_items.Count; i++)
			{
				var src = model.m_items[i];
				if (src == null) continue;
				dto.Items.Add(new ItemSave { ItemId = src.ItemId, Count = src.Count, Level = src.Level });
			}

			return dto;
		}

		/// <summary>
		/// 把存档 DTO 应用到运行时模型。
		/// </summary>
		/// <param name="model">背包运行时模型。</param>
		/// <param name="dto">存档 DTO。</param>
		private static void Apply(InventoryModel model, InventorySave dto)
		{
			model.Capacity = dto.Capacity;
			model.m_items.Clear();
			if (dto.Items == null) return;
			for (var i = 0; i < dto.Items.Count; i++)
			{
				var item = dto.Items[i];
				if (item != null) model.m_items.Add(item);
			}
		}
	}
}
