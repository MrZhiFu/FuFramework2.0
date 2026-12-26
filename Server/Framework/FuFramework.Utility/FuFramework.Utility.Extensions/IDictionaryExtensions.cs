using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 提供字典逐项合并、按键补值和遍历操作。
/// </summary>
public static partial class IDictionaryExtensions
{
	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	public static void AddOrUpdate<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		foreach (var item in that)
		{
			self[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	public static void AddOrUpdate<TKey, TValue>(this NullableDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		foreach (var item in that)
		{
			self[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	public static void AddOrUpdate<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		foreach (var item in that)
		{
			self[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValueFactory(key, self[key]);
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则用指定值替换旧值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValue">键已存在时写入的新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, TValue addValue, TValue updateValue)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValue;
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则用指定值替换旧值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValue">键已存在时写入的新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableDictionary<TKey, TValue> self, TKey key, TValue addValue, TValue updateValue)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValue;
		}

		return self[key];
	}

	/// <summary>
	/// 键不存在时插入，否则用指定值替换旧值。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValue">键不存在时写入的初始值。</param>
	/// <param name="updateValue">键已存在时写入的新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, TKey key, TValue addValue, TValue updateValue)
	{
		if (!self.TryAdd(key, addValue))
		{
			self[key] = updateValue;
		}

		return self[key];
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdate<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		foreach (var item in that)
		{
			self.AddOrUpdate(item.Key, item.Value, updateValueFactory);
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdate<TKey, TValue>(this NullableDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		foreach (var item in that)
		{
			self.AddOrUpdate(item.Key, item.Value, updateValueFactory);
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="that">提供待写入键值对的源字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdate<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		foreach (var item in that)
		{
			self.AddOrUpdate(item.Key, item.Value, updateValueFactory);
		}
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
	{
		return self.AddOrUpdate(key, addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableDictionary<TKey, TValue> self, TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
	{
		return self.AddOrUpdate(key, addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 键不存在时插入，否则根据原值计算更新结果。
	/// </summary>
	/// <param name="self">接收新增和更新操作的字典。</param>
	/// <param name="key">用于查找现有值或写入新值的键。</param>
	/// <param name="addValueFactory">按键计算候选初值的函数，即使键已存在也会调用。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	/// <returns>完成本次新增或更新后从该键读取的值。</returns>
	public static TValue AddOrUpdate<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
	{
		return self.AddOrUpdate(key, addValueFactory(key), updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		that.AddOrUpdate(self);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this NullableDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		foreach (var item in self)
		{
			that[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时使用源字典的值。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this NullableConcurrentDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that)
	{
		foreach (var item in self)
		{
			that[item.Key] = item.Value;
		}
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this IDictionary<TKey, TValue> self, IDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		that.AddOrUpdate(self, updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this IDictionary<TKey, TValue> self, NullableDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		that.AddOrUpdate(self, updateValueFactory);
	}

	/// <summary>
	/// 按源字典顺序逐项合并，键冲突时根据目标字典的旧值更新。
	/// </summary>
	/// <param name="self">提供待写入键值对的源字典。</param>
	/// <param name="that">接收新增和更新操作的目标字典。</param>
	/// <param name="updateValueFactory">接收冲突键和目标字典原值，计算新值。</param>
	public static void AddOrUpdateTo<TKey, TValue>(this IDictionary<TKey, TValue> self, NullableConcurrentDictionary<TKey, TValue> that, Func<TKey, TValue, TValue> updateValueFactory)
	{
		that.AddOrUpdate(self, updateValueFactory);
	}

	/// <summary>
	/// 已有值时直接返回，缺失时写入新值。
	/// </summary>
	/// <param name="self">要查找和补充的字典。</param>
	/// <param name="key">要查找的键。</param>
	/// <param name="addValueFactory">只有缺少此键时才调用的取值函数。</param>
	/// <returns>原有的值或本次补入的值。</returns>
	public static TValue GetOrAdd<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, Func<TValue> addValueFactory)
	{
		if (!self.ContainsKey(key))
		{
			self[key] = addValueFactory();
		}

		return self[key];
	}

	/// <summary>
	/// 已有值时直接返回，缺失时写入新值。
	/// </summary>
	/// <param name="self">要查找和补充的字典。</param>
	/// <param name="key">要查找的键。</param>
	/// <param name="addValue">缺少此键时插入的值。</param>
	/// <returns>原有的值或本次补入的值。</returns>
	public static TValue GetOrAdd<TKey, TValue>(this Dictionary<TKey, TValue> self, TKey key, TValue addValue)
	{
		if (!self.TryAdd(key, addValue))
		{
			return self[key];
		}

		return addValue;
	}

	/// <summary>
	/// 已有值时直接返回，缺失时写入新值。
	/// </summary>
	/// <param name="self">要查找和补充的字典。</param>
	/// <param name="key">要查找的键。</param>
	/// <param name="addValueFactory">只有缺少此键时才调用的取值函数。</param>
	/// <returns>原有的值或本次补入的值。</returns>
	public static async Task<TValue> GetOrAddAsync<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey key, Func<Task<TValue>> addValueFactory)
	{
		if (!self.ContainsKey(key))
		{
			self[key] = await addValueFactory();
		}

		return self[key];
	}

	/// <summary>
	/// 只在字典可写且键尚未使用时添加数据。
	/// </summary>
	/// <param name="dictionary">接收新增项的字典。</param>
	/// <param name="key">要登记的键。</param>
	/// <param name="value">首次登记时保存的值。</param>
	/// <returns>是否写入了新键。</returns>
	private static bool TryAdd<TKey, TValue>(this IDictionary<TKey, TValue> dictionary, TKey key, TValue value) where TKey : notnull
	{
		ArgumentNullException.ThrowIfNull(dictionary);
		if (dictionary.IsReadOnly || dictionary.ContainsKey(key)) return false;

		dictionary.Add(key, value);
		return true;
	}

	/// <summary>
	/// 对字典中的每一对键和值执行操作。
	/// </summary>
	/// <param name="dic">提供键值对的源字典。</param>
	/// <param name="action">接收当前键和值的处理函数。</param>
	public static void ForEach<TKey, TValue>(this IDictionary<TKey, TValue> dic, Action<TKey, TValue> action)
	{
		foreach (var item in dic)
		{
			action(item.Key, item.Value);
		}
	}

	/// <summary>
	/// 对字典中的每一对键和值执行异步操作。
	/// </summary>
	/// <param name="dic">提供键值对的源字典。</param>
	/// <param name="action">接收当前键和值的处理函数。</param>
	/// <returns>所有已启动的处理函数退出时完成。</returns>
	public static Task ForEachAsync<TKey, TValue>(this IDictionary<TKey, TValue> dic, Func<TKey, TValue, Task> action)
	{
		return dic.ForeachAsync((KeyValuePair<TKey, TValue> x) => action(x.Key, x.Value));
	}
}
