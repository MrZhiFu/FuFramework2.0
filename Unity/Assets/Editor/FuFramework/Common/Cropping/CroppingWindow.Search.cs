using System;
using System.Collections.Generic;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 防裁剪代码生成窗口 - 类型搜索。
	/// 负责类型搜索、程序集类型枚举与过滤。
	/// </summary>
	public sealed partial class CroppingWindow
	{
		/// <summary>
		/// 搜索类型
		/// </summary>
		private void SearchTypes()
		{
			if (string.IsNullOrWhiteSpace(m_searchText))
			{
				ShowNotification(new GUIContent { text = "搜索内容不能为空" });
				return;
			}

			try
			{
				// 检查缓存
				var cacheKey = m_searchText.ToLower();
				if (m_searchCache.TryGetValue(cacheKey, out var options))
				{
					m_dropdownOptions = options;
					ShowNotification(new GUIContent { text = $"从缓存加载 {m_dropdownOptions.Length} 个类型" });
					return;
				}

				// 逐个程序集收集类型，单个程序集加载失败不影响其它程序集
				var failedAssemblies = new List<string>();
				var result           = new List<string>();
				var searchLower      = m_searchText.ToLower();

				var assemblies = AppDomain.CurrentDomain.GetAssemblies();
				foreach (var assembly in assemblies)
				{
					var types = GetAssemblyTypes(assembly, out var partialLoad);
					if (partialLoad) failedAssemblies.Add(assembly.GetName().Name);

					foreach (var type in types)
					{
						if (type.FullName == null) continue;
						var fullName = type.FullName.ToLower();

						// 过滤掉忽略的类型（m_ignoredTypes 字段初始化时已转为小写）
						var isIgnored = false;
						foreach (var ignoredType in m_ignoredTypes)
						{
							if (!fullName.Contains(ignoredType)) continue;
							isIgnored = true;
							break;
						}

						if (isIgnored) continue;

						if (fullName.Contains(searchLower))
							result.Add(type.FullName);
					}
				}

				result.Sort();
				m_dropdownOptions = result.ToArray();

				// 有程序集部分加载失败时不写缓存，避免把不完整的结果当成定论
				if (failedAssemblies.Count == 0)
				{
					m_searchCache[cacheKey] = m_dropdownOptions;
					ShowNotification(new GUIContent { text = $"找到 {m_dropdownOptions.Length} 个匹配类型" });
				}
				else
				{
					FuLogger.LogWarning($"以下程序集部分类型加载失败，结果可能不完整: {string.Join(", ", failedAssemblies)}");
					ShowNotification(new GUIContent { text = $"找到 {m_dropdownOptions.Length} 个匹配类型（{failedAssemblies.Count} 个程序集加载失败，结果可能不完整）" });
				}

				// 更新类型信息
				if (m_dropdownOptions.Length > 0)
				{
					m_selectedDropdownIndex = 0;
					UpdateTypeInfo();
				}
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"搜索类型时出错: {ex.Message}");
				ShowNotification(new GUIContent { text = "搜索失败，请查看控制台日志" });
			}
		}

		/// <summary>
		/// 在已加载程序集中查找类型（Editor 侧反射，防裁剪窗口专用）。
		/// </summary>
		/// <param name="fullName">类型全名</param>
		/// <returns>找到的类型；未找到返回 null</returns>
		private static System.Type FindType(string fullName)
		{
			if (string.IsNullOrEmpty(fullName)) return null;

			var type = System.Type.GetType(fullName);
			if (type != null) return type;

			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				type = assembly.GetType(fullName);
				if (type != null) return type;
			}

			return null;
		}

		/// <summary>
		/// 判断是否应该包含该类型
		/// </summary>
		private bool ShouldIncludeType(System.Type type)
		{
			if (type.FullName == null) return false;

			// 过滤掉忽略的类型
			var fullName = type.FullName.ToLower();
			foreach (var ignoredType in m_ignoredTypes)
			{
				if (fullName.Contains(ignoredType.ToLower())) return false;
			}

			// 根据选项过滤
			if (type.IsNestedPrivate && !m_includePrivateTypes) return false;
			if (type.IsNested        && !m_includeNestedTypes) return false;
			if (type.IsGenericType   && !m_includeGenericTypes) return false;

			return !type.FullName.Contains("PrivateImplementationDetails");
		}

		/// <summary>
		/// 获取指定程序集的类型，遇到 ReflectionTypeLoadException 时用已成功加载的类型继续。
		/// </summary>
		/// <param name="assembly">目标程序集</param>
		/// <param name="partialLoad">是否发生部分类型加载失败</param>
		/// <returns>可用的类型数组</returns>
		private static Type[] GetAssemblyTypes(System.Reflection.Assembly assembly, out bool partialLoad)
		{
			partialLoad = false;
			try
			{
				return assembly.GetTypes();
			}
			catch (System.Reflection.ReflectionTypeLoadException ex)
			{
				// 部分类型加载失败：用成功的类型继续，并标记为部分加载
				partialLoad = true;
				var loaded = ex.Types;
				if (loaded == null) return Array.Empty<Type>();

				var result = new List<Type>(loaded.Length);
				foreach (var type in loaded)
				{
					if (type != null) result.Add(type);
				}

				return result.ToArray();
			}
			catch (Exception)
			{
				// 其它无法加载的程序集：标记后跳过，避免整个查询失败
				partialLoad = true;
				return Array.Empty<Type>();
			}
		}
	}
}
