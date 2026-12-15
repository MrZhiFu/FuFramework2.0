using System;
using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 把运行时 Model 与存档 DTO 绑在一起：加载、标脏、异步/同步落盘。
	/// </summary>
	/// <typeparam name="TModel">运行时数据对象类型。</typeparam>
	/// <typeparam name="TDto">存档 DTO 类型。</typeparam>
	public sealed class SaveBinding<TModel, TDto> where TModel : class
	                                              where TDto : class, new()
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		private readonly SaveService m_service;

		/// <summary>
		/// 存档键。
		/// </summary>
		private readonly string m_key;

		/// <summary>
		/// 运行时数据对象。
		/// </summary>
		private readonly TModel m_owner;

		/// <summary>
		/// 运行时数据对象到 DTO 的转换委托。
		/// </summary>
		private readonly Func<TModel, TDto> m_toDto;

		/// <summary>
		/// 把 DTO 应用到运行时数据对象的委托。
		/// </summary>
		private readonly Action<TModel, TDto> m_apply;

		/// <summary>
		/// 是否已向存档服务注册提供者。
		/// </summary>
		private bool m_registered;

		/// <summary>
		/// 构造绑定；SaveService 由调用方注入，避免与 SaveModule 循环依赖。
		/// </summary>
		/// <param name="service">存档服务。</param>
		/// <param name="key">存档键。</param>
		/// <param name="owner">运行时数据对象。</param>
		/// <param name="toDto">运行时数据对象到 DTO 的转换委托。</param>
		/// <param name="apply">把 DTO 应用到运行时数据对象的委托。</param>
		public SaveBinding(SaveService service, string key, TModel owner, Func<TModel, TDto> toDto, Action<TModel, TDto> apply)
		{
			SaveFileStore.ValidateKey(key, "SaveBinding");

			if (service == null)
				throw new ArgumentNullException(nameof(service), "[SaveBinding] 存档服务不能为空");
			if (owner == null)
				throw new ArgumentNullException(nameof(owner), "[SaveBinding] 运行时数据对象不能为空");
			if (toDto == null)
				throw new ArgumentNullException(nameof(toDto), "[SaveBinding] DTO 转换委托不能为空");
			if (apply == null)
				throw new ArgumentNullException(nameof(apply), "[SaveBinding] DTO 应用委托不能为空");

			m_service = service;
			m_key     = key;
			m_owner   = owner;
			m_toDto   = toDto;
			m_apply   = apply;
		}

		/// <summary>
		/// 从磁盘加载并应用到 Model；无档返回 false。
		/// </summary>
		/// <returns>是否成功加载并应用存档。</returns>
		public bool Load() => Load(out _);

		/// <summary>
		/// 从磁盘加载并应用到 Model；无档或损坏返回 false，并给出读取状态。
		/// </summary>
		/// <param name="status">读取结果状态。</param>
		/// <returns>是否成功加载并应用存档。</returns>
		public bool Load(out ELoadStatus status)
		{
			var dto = m_service.Load<TDto>(m_key, out status);
			if (dto == null)
				return false;

			m_apply(m_owner, dto);
			return true;
		}

		/// <summary>
		/// 标记脏，等待框架落盘。
		/// </summary>
		public void MarkDirty()
		{
			EnsureRegistered();
			m_service.MarkDirty(m_key);
		}

		/// <summary>
		/// 立即异步落盘。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>写盘任务。</returns>
		public UniTask SaveAsync(CancellationToken token)
		{
			EnsureRegistered();
			return m_service.SaveAsync(m_key, m_toDto(m_owner), token);
		}

		/// <summary>
		/// 立即同步落盘（退出/暂停兜底）。
		/// </summary>
		public void SaveSync()
		{
			EnsureRegistered();
			m_service.SaveSync(m_key, m_toDto(m_owner));
		}

		/// <summary>
		/// 解除注册；Model 销毁时调用。
		/// </summary>
		public void Unregister()
		{
			if (!m_registered) return;

			m_service.Unregister(m_key);
			m_registered = false;
		}

		/// <summary>
		/// 首次使用时向存档服务注册数据提供者与写回回调（写回供调试面板手动修改用）。
		/// </summary>
		private void EnsureRegistered()
		{
			if (m_registered) return;

			m_service.Register(m_key, () => m_toDto(m_owner), dto =>
			{
				m_apply(m_owner, (TDto)dto);
				return true;
			});
			m_registered = true;
		}
	}
}
