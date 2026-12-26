using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 按调用方提供的异步函数计算新值，批量更新按枚举顺序逐项执行。
/// </summary>
public static partial class IDictionaryExtensions
{
	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = await updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this NullableDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = await updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = await updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.ForeachAsync((KeyValuePair<TKey, TValue> item) => self.AddOrUpdateAsync(item.Key, item.Value, updateValueFactory), maxParallelCount: 1);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateAsync<TKey, TValue>(this NullableDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.ForeachAsync((KeyValuePair<TKey, TValue> item) => self.AddOrUpdateAsync(item.Key, item.Value, updateValueFactory), maxParallelCount: 1);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateAsync<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.ForeachAsync((KeyValuePair<TKey, TValue> item) => self.AddOrUpdateAsync(item.Key, item.Value, updateValueFactory), maxParallelCount: 1);
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, Func<TKey, Task<TValue>> addValueFactory, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return await self.AddOrUpdateAsync(key, await addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this NullableDictionary<TKey, TValue> self, TKey key, Func<TKey, Task<TValue>> addValueFactory, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return await self.AddOrUpdateAsync(key, await addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static async Task<TValue> AddOrUpdateAsync<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, TKey key, Func<TKey, Task<TValue>> addValueFactory, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return await self.AddOrUpdateAsync(key, await addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateToAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.AddOrUpdateAsync(self, updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateToAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, NullableDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.AddOrUpdateAsync(self, updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，异步计算新值。</param>
	/// <returns>全部键值对依次处理完毕时完成，任一更新异常会中止后续操作。</returns>
	public static Task AddOrUpdateToAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, NullableConcurrentDictionary<TKey, TValue> that, Func<TKey, TValue, Task<TValue>> updateValueFactory)
	{
		return that.AddOrUpdateAsync(self, updateValueFactory);
	}
}
