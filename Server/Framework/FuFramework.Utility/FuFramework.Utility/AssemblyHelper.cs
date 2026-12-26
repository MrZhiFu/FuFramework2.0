using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 在首次调用时已加载的程序集内查找可用类型。
/// </summary>
public static class AssemblyHelper
{
	/// <summary>
	/// 首次使用时已加载的程序集快照，供启动阶段扫描实现类。
	/// </summary>
	private static readonly Assembly[] sr_assemblies;

	/// <summary>
	/// 按调用方传入的完整名称缓存成功解析的类型。
	/// </summary>
	private static readonly ConcurrentDictionary<string, Type> sr_cachedTypes;

	/// <summary>
	/// 在首次查询前初始化类型索引并保留当时的程序集顺序。
	/// </summary>
	static AssemblyHelper()
	{
		sr_cachedTypes = new ConcurrentDictionary<string, Type>(StringComparer.Ordinal);
		sr_assemblies = AppDomain.CurrentDomain.GetAssemblies();
	}

	/// <summary>
	/// 获取已加载的程序集。
	/// </summary>
	/// <returns>已加载的程序集数组。</returns>
	public static Assembly[] GetAssemblies()
	{
		return sr_assemblies;
	}

	/// <summary>
	/// 获取已加载的程序集中的所有类型。
	/// </summary>
	/// <returns>已加载的程序集中的所有类型数组。</returns>
	public static Type[] GetTypes()
	{
		var list = new List<Type>();
		GetTypes(list);
		return list.ToArray();
	}

	/// <summary>
	/// 获取已加载的程序集中的所有类型，并将结果添加到指定的列表中。
	/// </summary>
	/// <param name="results">用于存储结果的列表。</param>
	public static void GetTypes(List<Type> results)
	{
		ArgumentNullException.ThrowIfNull(results);
		results.Clear();
		foreach (var assembly in sr_assemblies)
		{
			results.AddRange(assembly.GetTypes());
		}
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型。
	/// </summary>
	/// <param name="typeName">要获取的类型名。</param>
	/// <returns>已加载的程序集中的指定类型，如果未找到则返回 null。</returns>
	public static Type GetType(string typeName)
	{
		ArgumentException.ThrowIfNullOrEmpty(typeName);
		if (sr_cachedTypes.TryGetValue(typeName, out var value))
		{
			return value;
		}
		value = Type.GetType(typeName);
		if (value != null)
		{
			sr_cachedTypes.TryAdd(typeName, value);
			return value;
		}
		foreach (var assembly in sr_assemblies)
		{
			value = Type.GetType(typeName + ", " + assembly.FullName);
			if (value != null)
			{
				sr_cachedTypes.TryAdd(typeName, value);
				return value;
			}
		}
		return null;
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型的子类实例化列表。
	/// </summary>
	/// <typeparam name="T">指定类型。</typeparam>
	/// <returns>指定类型的子类实例化列表。</returns>
	public static List<T> GetRuntimeImplementTypeNamesInstance<T>()
	{
		var runtimeImplementTypeNames = GetRuntimeImplementTypeNames(typeof(T));
		var list = new List<T>(runtimeImplementTypeNames.Count);
		foreach (var item in runtimeImplementTypeNames)
		{
			list.Add((T)Activator.CreateInstance(item));
		}
		return list;
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型的子类列表。
	/// </summary>
	/// <typeparam name="T">指定类型。</typeparam>
	/// <returns>指定类型的子类列表。</returns>
	public static List<Type> GetRuntimeImplementTypeNames<T>()
	{
		return GetRuntimeImplementTypeNames(typeof(T));
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型的子类列表，并过滤出具有指定特性的类型。
	/// </summary>
	/// <typeparam name="T">指定类型。</typeparam>
	/// <typeparam name="TAttribute">指定自定义的特性标记。</typeparam>
	/// <returns>指定类型的子类列表，且这些类型具有指定的特性。</returns>
	public static List<Type> GetRuntimeImplementTypeNames<T, TAttribute>() where TAttribute : Attribute
	{
		var types = GetRuntimeImplementTypeNames(typeof(T));
		types.RemoveAll(static type => type.GetCustomAttribute<TAttribute>() == null);
		return types;
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型的子类列表，并返回它们的全名。
	/// </summary>
	/// <param name="type">指定类型。</param>
	/// <returns>指定类型的子类列表的全名。</returns>
	public static List<string> GetRuntimeTypeNames(Type type)
	{
		var list = new List<string>();
		foreach (var runtimeImplementTypeName in GetRuntimeImplementTypeNames(type))
		{
			list.Add(runtimeImplementTypeName.FullName);
		}
		return list;
	}

	/// <summary>
	/// 获取已加载的程序集中的指定类型的子类列表。
	/// </summary>
	/// <param name="type">指定类型。</param>
	/// <returns>指定类型的子类列表。</returns>
	public static List<Type> GetRuntimeImplementTypeNames(Type type)
	{
		var list = new List<Type>();
		foreach (var candidate in GetTypes())
		{
			if (!candidate.IsAbstract && candidate.IsClass && (candidate.IsSubclassOf(type) || candidate.IsImplWithInterface(type)))
			{
				list.Add(candidate);
			}
		}
		return list;
	}
}
