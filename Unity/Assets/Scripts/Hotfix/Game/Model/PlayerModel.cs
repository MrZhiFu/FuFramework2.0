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
	/// 玩家运行时模型：等级/金币等；存档由 PlayerSave 承载。
	/// </summary>
	public sealed class PlayerModel : BaseModel
	{
		/// <summary>
		/// 存档绑定（加载、标脏、落盘）。
		/// </summary>
		private readonly SaveBinding<PlayerModel, PlayerSave> m_binding;

		/// <summary>
		/// 存档加载失败（损坏）标记：为 true 时不用默认值覆盖原档。
		/// </summary>
		private bool m_loadFailed;

		/// <summary>
		/// 角色 ID。
		/// </summary>
		public long RoleId { get; private set; }

		/// <summary>
		/// 玩家名。
		/// </summary>
		public string Name { get; private set; } = string.Empty;

		/// <summary>
		/// 等级。
		/// </summary>
		public int Level { get; private set; }

		/// <summary>
		/// 金币。
		/// </summary>
		public long Gold { get; private set; }

		/// <summary>
		/// 在线状态（纯运行时，不存档）。
		/// </summary>
		public bool IsOnline { get; set; }

		/// <summary>
		/// 构造并建立存档绑定。
		/// </summary>
		public PlayerModel()
		{
			var service = ModuleManager.GetModule<SaveModule>()?.Service;
			m_binding = new SaveBinding<PlayerModel, PlayerSave>(service, SaveKeys.Player, this, ToDto, Apply);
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
		/// 加金币。
		/// </summary>
		/// <param name="delta">变化量。</param>
		public void AddGold(long delta)
		{
			Gold += delta;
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
		/// 首次初始化：存档不存在时赋予默认等级。
		/// </summary>
		private void OnFirstInitData() => Level = 1;

		/// <summary>
		/// 把运行时模型转换为存档 DTO。
		/// </summary>
		/// <param name="model">玩家运行时模型。</param>
		/// <returns>存档 DTO。</returns>
		private static PlayerSave ToDto(PlayerModel model) => new()
		{
			RoleId = model.RoleId,
			Name   = model.Name,
			Level  = model.Level,
			Gold   = model.Gold,
		};

		/// <summary>
		/// 把存档 DTO 应用到运行时模型。
		/// </summary>
		/// <param name="model">玩家运行时模型。</param>
		/// <param name="dto">存档 DTO。</param>
		private static void Apply(PlayerModel model, PlayerSave dto)
		{
			model.RoleId = dto.RoleId;
			model.Name   = dto.Name ?? string.Empty;
			model.Level  = dto.Level;
			model.Gold   = dto.Gold;
		}
	}
}
