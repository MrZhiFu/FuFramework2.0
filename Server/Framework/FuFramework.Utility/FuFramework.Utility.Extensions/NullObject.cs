using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 表示可为空的对象。
/// </summary>
/// <typeparam name="T">对象的类型。</typeparam>
/// <param name="item">作为字典键或参与排序的原始值，可为空。</param>
public readonly record struct NullObject<T>(T item) : IComparable, IComparable<T>
{
	/// <summary>
	/// 使用元素类型默认值的包装对象。
	/// </summary>
	public static NullObject<T> Null => default;

	/// <summary>
	/// 比较当前对象与另一个对象。
	/// </summary>
	/// <param name="value">要比较的对象。</param>
	/// <returns>一个整数，指示当前对象与 <paramref name="value" /> 的相对顺序。</returns>
	public int CompareTo(object value)
	{
		if (value is NullObject<T> wrapped) return CompareTo(wrapped.item);
		if (value is T other) return CompareTo(other);
		if (value == null) return item is null ? 0 : 1;
		throw new ArgumentException("[NullObject] 只能比较同类型的值或包装对象。", nameof(value));
	}

	/// <summary>
	/// 比较当前对象与同一类型的另一个对象。
	/// </summary>
	/// <param name="other">要比较的对象。</param>
	/// <returns>一个整数，指示当前对象与 <paramref name="other" /> 的相对顺序。</returns>
	public int CompareTo(T other)
	{
		if (item is null) return other is null ? 0 : -1;
		if (other is null) return 1;
		if (item is IComparable<T> or IComparable) return Comparer<T>.Default.Compare(item, other);
		return string.CompareOrdinal(item.ToString(), other.ToString());
	}

	/// <summary>
	/// 将 <see cref="T:FuFramework.Utility.Extensions.NullObject`1" /> 隐式转换为类型 <typeparamref name="T" />。
	/// </summary>
	/// <param name="nullObject">要转换的 <see cref="T:FuFramework.Utility.Extensions.NullObject`1" /> 实例。</param>
	/// <returns>包装对象中的实际值。</returns>
	public static implicit operator T(NullObject<T> nullObject)
	{
		return nullObject.item;
	}

	/// <summary>
	/// 将类型 <typeparamref name="T" /> 隐式转换为 <see cref="T:FuFramework.Utility.Extensions.NullObject`1" />。
	/// </summary>
	/// <param name="item">要转换的值。</param>
	/// <returns>包含该值的包装对象。</returns>
	public static implicit operator NullObject<T>(T item)
	{
		return new NullObject<T>(item);
	}

	/// <summary>
	/// 返回对象的字符串表示形式。
	/// </summary>
	/// <returns>对象的字符串表示形式，如果对象为 null，则返回 "NULL"。</returns>
	public override string ToString()
	{
		if (item == null)
		{
			return "NULL";
		}
		return item.ToString();
	}
}
