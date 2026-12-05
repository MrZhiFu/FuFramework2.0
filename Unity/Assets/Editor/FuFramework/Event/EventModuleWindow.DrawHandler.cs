#if UNITY_EDITOR
using AOT.Framework.Core.Log;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Event.Editor
{
	/// <summary>
	/// 事件调试面板的订阅明细绘制分部类。
	/// 职责：按事件 ID 分组折叠绘制 handler 行，提供搜索过滤与「代码定位」跳转源码。
	/// 与主体绘制（EventModuleWindow.cs）、广播统计（EventModuleWindow.DrawBroadcast.cs）、
	/// 待分发队列（EventModuleWindow.DrawQueue.cs）分离。
	/// </summary>
	public sealed partial class EventModuleWindow
	{
		#region 订阅明细

		/// <summary>
		/// 绘制订阅明细段
		/// </summary>
		private void DrawHandlerSection()
		{
			var foldoutOldColor = GUI.color;
			GUI.color            = Color.cyan;
			m_handlerSectionOpen = EditorGUILayout.Foldout(m_handlerSectionOpen, $"订阅明细（{m_handlerGroups.Count} 个事件 ID）", true);
			GUI.color            = foldoutOldColor;
			if (!m_handlerSectionOpen) return;

			EditorGUILayout.BeginVertical("box");
			foreach (var group in m_handlerGroups)
			{
				DrawHandlerGroup(group);
			}

			if (m_handlerGroups.Count == 0)
			{
				EditorGUILayout.HelpBox("当前无任何事件订阅", MessageType.Info);
			}

			EditorGUILayout.EndVertical();
		}

		/// <summary>
		/// 绘制单个事件 ID 的订阅组
		/// </summary>
		/// <param name="group">订阅分组</param>
		private void DrawHandlerGroup(HandlerGroup group)
		{
			// 搜索过滤：事件 ID 或组内任一 handler 匹配才展示
			if (!MatchSearch(group)) return;

			if (!m_groupFoldoutStates.TryGetValue(group.m_EventId, out var isOpen))
			{
				isOpen                                = true;
				m_groupFoldoutStates[group.m_EventId] = true;
			}

			m_groupFoldoutStates[group.m_EventId] = EditorGUILayout.Foldout(isOpen, $"{group.m_EventId}  ({group.Rows.Count} 个 handler)", true);
			if (!m_groupFoldoutStates[group.m_EventId]) return;

			EditorGUILayout.BeginVertical("box");
			foreach (var row in group.Rows)
			{
				DrawHandlerRow(row);
			}

			EditorGUILayout.EndVertical();

			EditorGUILayout.Separator();
		}

		/// <summary>
		/// 绘制单个 handler 行：方法名 | 所属类型 | 静态/实例 | 目标对象类型 | [代码定位]
		/// </summary>
		private void DrawHandlerRow(HandlerRow row)
		{
			EditorGUILayout.BeginHorizontal();

			GUILayout.Label(row.m_MethodName, GUILayout.MinWidth(180));
			DrawColumnSeparator();
			GUILayout.Label(row.m_DeclaringTypeFullName, GUILayout.MinWidth(200));
			DrawColumnSeparator();
			GUILayout.Label(row.m_IsStatic ? "静态" : $"实例({row.m_TargetTypeName})", GUILayout.MinWidth(120));
			GUILayout.FlexibleSpace();

			if (GUILayout.Button("代码定位", GUILayout.Width(70)))
			{
				OpenHandlerSource(row.m_Method);
			}

			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 判断订阅组是否命中搜索过滤：事件 ID、方法名或所属类型名任一包含即命中（大小写不敏感）
		/// </summary>
		private bool MatchSearch(HandlerGroup group)
		{
			if (string.IsNullOrEmpty(m_searchFilter)) return true;

			if (group.m_EventId.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase)) return true;

			foreach (var row in group.Rows)
			{
				if (row.m_MethodName.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase)) return true;
				if (row.m_DeclaringTypeFullName.Contains(m_searchFilter, StringComparison.OrdinalIgnoreCase)) return true;
			}

			return false;
		}

		/// <summary>
		/// 跳转到 handler 方法源码：
		///     1. 按所属类名收集全部候选脚本文件（分部类会有多个，文件名精确一致者优先），
		///        逐文件扫描「声明形态」的方法行——C# 分部类不允许重复声明同一方法，方法声明在且仅在
		///        唯一一个分部文件中，故声明行命中即唯一真身；
		///     2. 无声明行命中时退化为首个含「方法名(」出现的文件行（重载/同名的近似场景）；
		///     3. 再退化仅打开首个候选文件，找不到任何候选文件时告警。
		/// 说明：曾评估 Mono.Cecil 读调试符号精确映射，但 Unity 安装目录自带 DLL 对 asmdef 程序集不可见
		/// （仅经典 Editor 文件夹自动引用），改造 asmdef 引用方式会影响其它预编译引用，故不采用。
		/// </summary>
		/// <param name="method">handler 方法元数据</param>
		private static void OpenHandlerSource(MethodInfo method)
		{
			if (method == null) return;

			var declaringTypeName = method.DeclaringType?.Name ?? string.Empty;
			var candidatePaths    = FindScriptAssetsByClassName(SimplifyTypeName(declaringTypeName));
			if (candidatePaths.Count == 0)
			{
				FuLogger.LogWarning($"[事件调试]未找到方法 '{method.DeclaringType?.FullName}.{method.Name}' 对应的源文件.");
				return;
			}

			// 声明行正则：方法名同行前方需存在访问/函数修饰符，天然排除调用点（xxx.m_MethodName(、var a = m_MethodName( 等）
			var declarationPattern = new Regex(
			                                   @"\b(public|private|protected|internal|static|async|override|virtual|sealed|new)\b[^;{=]*\b" + Regex.Escape(method.Name) + @"\s*\(",
			                                   RegexOptions.Compiled);

			string declarationPath = null;
			var    declarationLine = 0;
			string occurrencePath  = null;
			var    occurrenceLine  = 0;

			foreach (var candidatePath in candidatePaths)
			{
				ScanMethodInFile(candidatePath, method.Name, declarationPattern, out var lineDeclaration, out var lineFirstOccurrence);

				// 声明行命中即唯一真身（分部类不可重复声明），立即采用
				if (lineDeclaration > 0)
				{
					declarationPath = candidatePath;
					declarationLine = lineDeclaration;
					break;
				}

				// 首个含方法名出现的文件记为次选
				if (occurrencePath == null && lineFirstOccurrence > 0)
				{
					occurrencePath = candidatePath;
					occurrenceLine = lineFirstOccurrence;
				}
			}

			if (TryOpenAtLine(declarationPath, declarationLine)) return;
			if (TryOpenAtLine(occurrencePath,  occurrenceLine)) return;

			// 找不到任何行级定位：仅打开首个候选文件
			var fallbackAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(candidatePaths[0]);
			if (fallbackAsset != null)
			{
				AssetDatabase.OpenAsset(fallbackAsset);
				return;
			}

			FuLogger.LogWarning($"[事件调试]未找到方法 '{method.DeclaringType?.FullName}.{method.Name}' 对应的源文件.");
		}

		/// <summary>
		/// 按资产路径打开文件并定位到指定行（行号无效时仅打开文件），资产不存在返回 false
		/// </summary>
		private static bool TryOpenAtLine(string assetPath, int lineNumber)
		{
			if (string.IsNullOrEmpty(assetPath) || lineNumber <= 0) return false;

			var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
			if (asset == null) return false;

			AssetDatabase.OpenAsset(asset, lineNumber);
			return true;
		}

		/// <summary>
		/// 剥离类型名中的泛型元数（如 Queue`1 的 `1）与嵌套分隔，得到可与文件名/简单名比对的形态
		/// </summary>
		private static string SimplifyTypeName(string name)
		{
			if (string.IsNullOrEmpty(name)) return name;
			var backtick = name.IndexOf('`');
			var simple   = backtick >= 0 ? name.Substring(0, backtick) : name;
			var plus     = simple.IndexOf('+');
			return plus >= 0 ? simple.Substring(plus + 1) : simple;
		}

		/// <summary>
		/// 按类名在工程内收集候选脚本资产（分部类可能对应多个文件）：
		/// 文件名与类名精确一致的排在最前，其余模糊命中（如 WinBase.EventRegister.cs）按 FindAssets 顺序跟随
		/// </summary>
		private static List<string> FindScriptAssetsByClassName(string className)
		{
			var paths = new List<string>();
			if (string.IsNullOrEmpty(className)) return paths;

			var guids = AssetDatabase.FindAssets($"t:Script {className}");
			foreach (var guid in guids)
			{
				var path = AssetDatabase.GUIDToAssetPath(guid);
				if (string.IsNullOrEmpty(path)) continue;

				if (Path.GetFileNameWithoutExtension(path) == className) paths.Insert(0, path);
				else paths.Add(path);
			}

			return paths;
		}

		/// <summary>
		/// 扫描单个源文件：输出「声明形态的方法行」与「方法名( 首次出现行」（均 1 起始，未找到为 0）
		/// </summary>
		private static void ScanMethodInFile(string assetPath, string methodName, Regex declarationPattern, out int declarationLine, out int firstOccurrenceLine)
		{
			declarationLine     = 0;
			firstOccurrenceLine = 0;

			try
			{
				var lines = File.ReadAllLines(Path.GetFullPath(assetPath));
				var token = methodName + "(";
				for (var i = 0; i < lines.Length; i++)
				{
					// 首次出现行：方法名后紧跟左括号
					if (firstOccurrenceLine == 0 && lines[i].Contains(token)) firstOccurrenceLine = i + 1;

					// 声明形态行：命中修饰符前缀正则
					if (declarationLine == 0 && declarationPattern.IsMatch(lines[i])) declarationLine = i + 1;

					if (declarationLine > 0 && firstOccurrenceLine > 0) return;
				}
			}
			catch (Exception)
			{
				// 读文件失败按「未找到」处理，由调用方降级
			}
		}

		#endregion
	}
}
#endif
