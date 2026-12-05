using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.FSM
{
	/// <summary>
	/// 有限状态机的数据变量部分：设置/获取/移除数据并负责池对象回收。
	/// </summary>
	public sealed partial class Fsm : IReference
	{
		/// <summary>
		/// 是否存在有限状态机数据。
		/// </summary>
		/// <param name="name">有限状态机数据名称。</param>
		/// <returns>有限状态机数据是否存在。</returns>
		public bool HasData(string name)
		{
			if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("[Fsm] 数据名称不能为空。");
			return m_dataDict != null && m_dataDict.ContainsKey(name);
		}

		/// <summary>
		/// 获取有限状态机数据。
		/// </summary>
		/// <typeparam name="TData">要获取的有限状态机数据的类型。</typeparam>
		/// <param name="name">有限状态机数据名称。</param>
		/// <returns>要获取的有限状态机数据。</returns>
		public TData GetData<TData>(string name)
		{
			return GetData(name) is TData data ? data : default;
		}

		/// <summary>
		/// 获取有限状态机数据。
		/// </summary>
		/// <param name="name">有限状态机数据名称。</param>
		/// <returns>要获取的有限状态机数据。</returns>
		public object GetData(string name)
		{
			if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("[Fsm] 数据名称不能为空。");
			return m_dataDict?.GetValueOrDefault(name);
		}

		/// <summary>
		/// 设置有限状态机数据。
		/// </summary>
		/// <typeparam name="TData">要设置的有限状态机数据的类型。</typeparam>
		/// <param name="name">有限状态机数据名称。</param>
		/// <param name="data">要设置的有限状态机数据。</param>
		public void SetData<TData>(string name, TData data)
		{
			SetData(name, (object)data);
		}

		/// <summary>
		/// 设置有限状态机数据。
		/// </summary>
		/// <param name="name">有限状态机数据名称。</param>
		/// <param name="data">要设置的有限状态机数据。</param>
		public void SetData(string name, object data)
		{
			if (string.IsNullOrEmpty(name))
			{
				FuLogger.LogError("需要设置的数据名称为空，已忽略本次设置");
				return;
			}

			m_dataDict ??= new Dictionary<string, object>(StringComparer.Ordinal);

			// 覆盖旧值时，仅回收池化对象；普通对象丢弃引用即可。
			// 必须排除「新旧为同一实例」：否则会把仍被本键持有的对象归还池，造成跨系统污染（同一实例被两个持有者复用）。
			// 还须排除「旧值仍被其它键引用」：SetData("A",x); SetData("B",x); SetData("A",y) 时 x 仍被键 B 持有，
			// 直接 Recycle 会造成 use-after-recycle —— 键 B 后续按 x 使用(数据已被 Clear 复位)，其回收时二次 Recycle 抛异常，
			// 并沿 Shutdown→ReferencePool.Recycle(this) 传播致 Fsm 回不了池。判定口径与 RemoveData 完全一致。
			if (m_dataDict.TryGetValue(name, out var oldData) && !ReferenceEquals(oldData, data) &&
				oldData is IReference reference && !IsReferencedByOtherDataKeys(name, reference))
				ReferencePool.Recycle(reference);

			m_dataDict[name] = data;
		}

		/// <summary>
		/// 移除有限状态机数据。
		/// </summary>
		/// <param name="name">有限状态机数据名称。</param>
		/// <returns>是否移除有限状态机数据成功。</returns>
		public bool RemoveData(string name)
		{
			if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("[Fsm] 需要移除的数据名称不能为空。");
			if (m_dataDict == null) return false;

			// 仅回收池化对象；普通对象丢弃引用即可。
			// 回收前必须先确认没有其它键仍引用同一实例：SetData("A",x); SetData("B",x); RemoveData("A") 时 x 仍被键 B 持有，
			// 直接 Recycle 会造成 use-after-recycle —— 键 B 后续按 x 使用(数据已被 Clear 复位)，其回收时二次 Recycle 抛异常，
			// 并沿 Shutdown→ReferencePool.Recycle(this) 传播致 Fsm 回不了池。
			if (m_dataDict.TryGetValue(name, out var oldData) && oldData is IReference reference && !IsReferencedByOtherDataKeys(name, reference))
				ReferencePool.Recycle(reference);

			return m_dataDict.Remove(name);
		}

		/// <summary>
		/// 判断指定池对象是否仍被除 <paramref name="excludedName"/> 之外的其它数据键引用（手写循环，避免 LINQ 分配）。
		/// </summary>
		/// <param name="excludedName">被排除的数据键（即当前正在移除的键）。</param>
		/// <param name="reference">待判定的池对象。</param>
		/// <returns>是否仍有其它键引用该对象。</returns>
		private bool IsReferencedByOtherDataKeys(string excludedName, IReference reference)
		{
			// 键比较走 StringComparison.Ordinal，与 m_dataDict 的 StringComparer.Ordinal 口径一致
			foreach (var (key, data) in m_dataDict)
			{
				if (string.Equals(key, excludedName, StringComparison.Ordinal)) continue;
				if (ReferenceEquals(data, reference)) return true;
			}

			return false;
		}

	}
}
