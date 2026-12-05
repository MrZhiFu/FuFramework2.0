using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 防裁剪代码生成窗口 - 代码生成。
	/// 负责防裁剪代码生成与同名类冲突检测。
	/// </summary>
	public sealed partial class CroppingWindow
	{
		/// <summary>
		/// 生成防裁剪代码
		/// </summary>
		private void GenerateCode()
		{
			if (m_dropdownOptions.Length == 0 || m_selectedDropdownIndex >= m_dropdownOptions.Length)
			{
				ShowNotification(new GUIContent { text = "没有可用的类型数据" });
				return;
			}

			var targetTypeName = m_dropdownOptions[m_selectedDropdownIndex];

			if (string.IsNullOrEmpty(targetTypeName) || targetTypeName == "Empty")
			{
				ShowNotification(new GUIContent { text = "请选择有效的类型" });
				return;
			}

			try
			{
				var targetType = UtilityAOT.Assembly.GetType(targetTypeName);
				if (targetType == null)
				{
					ShowNotification(new GUIContent { text = $"找不到类型: {targetTypeName}" });
					return;
				}

				m_generatedText = GenerateCroppingCode(targetType);
				ShowNotification(new GUIContent { text = "代码生成完成" });
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"生成防裁剪代码时出错: {ex.Message}\n{ex.StackTrace}");
				ShowNotification(new GUIContent { text = "生成失败，请查看控制台日志" });
				m_generatedText = $"// 生成错误: {ex.Message}";
			}
		}

		/// <summary>
		/// 生成防裁剪代码内容
		/// </summary>
		private string GenerateCroppingCode(System.Type targetType)
		{
			// 获取类型所在的程序集的所有类型（部分加载失败时用可用类型），并根据全名排序
			var types = GetAssemblyTypes(targetType.Assembly, out var partialLoad);
			Array.Sort(types, (a, b) => string.CompareOrdinal(a?.FullName, b?.FullName));

			var sb            = new StringBuilder();
			var assemblyName  = targetType.Assembly.GetName().Name;
			var namespaceName = targetType.Namespace ?? "";

			sb.AppendLine("// ===================================================");
			sb.AppendLine("// 防裁剪代码 - 自动生成");
			sb.AppendLine("// 程序集: "  + assemblyName);
			if (partialLoad)
				sb.AppendLine("// 注意: 该程序集有部分类型加载失败，生成结果可能不完整");
			sb.AppendLine("// 生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
			sb.AppendLine("// 保存位置: " + GetSaveDirectory());
			sb.AppendLine("// ===================================================");
			sb.AppendLine();
			sb.AppendLine("using UnityEngine;");
			sb.AppendLine();

			// 添加命名空间（与目标类型保持一致）
			if (!string.IsNullOrEmpty(namespaceName))
			{
				sb.AppendLine("// ReSharper disable once CheckNamespace");
				sb.AppendLine($"namespace {namespaceName}");
				sb.AppendLine("{");
			}

			sb.AppendLine("    /// <summary>");
			sb.AppendLine("    /// 防裁剪类定义");
			sb.AppendLine("    /// 防止 IL2CPP 代码裁剪时移除重要类型");
			sb.AppendLine("    /// 自动生成于目标类型所在文件夹");
			sb.AppendLine("    /// </summary>");
			sb.AppendLine("    public static class " + CROPPING_CLASS_NAME);
			sb.AppendLine("    {");
			sb.AppendLine("        /// <summary>");
			sb.AppendLine("        /// 防止代码裁剪的方法");
			sb.AppendLine("        /// 在场景加载前执行，确保所有需要的类型都被保留");
			sb.AppendLine("        /// </summary>");
			sb.AppendLine("        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]");
			sb.AppendLine("        private static void PreventCodeStripping()");
			sb.AppendLine("        {");

			var validTypeCount = 0;

			// 遍历所有类型，写入类型防裁剪代码
			foreach (var type in types)
			{
				if (!ShouldIncludeType(type)) continue;

				var typeName = FormatTypeName(type);
				if (string.IsNullOrEmpty(typeName)) continue;

				// 根据是否在命名空间内调整缩进
				var indent = string.IsNullOrEmpty(namespaceName) ? "        " : "            ";
				sb.AppendLine($"{indent}_ = typeof({typeName});");
				validTypeCount++;
			}

			if (validTypeCount == 0)
			{
				var indent = string.IsNullOrEmpty(namespaceName) ? "        " : "            ";
				sb.AppendLine($"{indent}// 没有找到需要防裁剪的类型");
			}

			sb.AppendLine("        }");
			sb.AppendLine("    }");

			// 关闭命名空间
			if (!string.IsNullOrEmpty(namespaceName))
			{
				sb.AppendLine("}");
			}

			return sb.ToString();
		}

		/// <summary>
		/// 格式化类型名称，生成用于 typeof 的全局限定名称。
		/// </summary>
		/// <param name="type">目标类型</param>
		/// <returns>可用于 typeof 的全局限定类型名；无法生成时返回空字符串</returns>
		private string FormatTypeName(System.Type type)
		{
			var fullName = type.FullName;
			if (string.IsNullOrEmpty(fullName)) return string.Empty;

			// 嵌套类型在 FullName 里用 + 分隔，C# 源码里用 . 访问
			fullName = fullName.Replace('+', '.');

			// 编译器生成类型（如 <>c__DisplayClass）无法在源码里写出，直接跳过
			if (fullName.Contains("<>")) return string.Empty;

			// 泛型参数占位：按反引号后的 arity 展开成 <> / <,> / <,,> ...
			var builder = new StringBuilder(fullName.Length + 8);
			for (var i = 0; i < fullName.Length; i++)
			{
				var ch = fullName[i];
				if (ch != '`')
				{
					builder.Append(ch);
					continue;
				}

				var digitStart = i + 1;
				var digitEnd   = digitStart;
				while (digitEnd < fullName.Length && fullName[digitEnd] >= '0' && fullName[digitEnd] <= '9')
					digitEnd++;

				if (digitEnd == digitStart)
				{
					builder.Append(ch);
					continue;
				}

				if (!int.TryParse(fullName.Substring(digitStart, digitEnd - digitStart), out var arity) || arity <= 0)
				{
					builder.Append(ch);
					continue;
				}

				builder.Append('<');
				for (var k = 1; k < arity; k++) builder.Append(',');
				builder.Append('>');
				i = digitEnd - 1;
			}

			// 加 global:: 前缀，避免在目标命名空间内被同名子命名空间抢先解析
			return "global::" + builder;
		}

		/// <summary>
		/// 查找项目中与目标文件冲突的同名类（同一命名空间）。
		/// </summary>
		/// <param name="fullPath">即将保存的文件路径</param>
		/// <param name="namespaceName">目标命名空间，空表示全局</param>
		/// <returns>冲突脚本路径；没有冲突返回空字符串</returns>
		private string FindConflictingScript(string fullPath, string namespaceName)
		{
			var guids = AssetDatabase.FindAssets(CROPPING_CLASS_NAME + " t:Script");
			foreach (var guid in guids)
			{
				var path = AssetDatabase.GUIDToAssetPath(guid);
				if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs")) continue;
				if (path.Replace("\\", "/") == fullPath) continue;

				string content;
				try
				{
					content = File.ReadAllText(path);
				}
				catch (Exception)
				{
					continue;
				}

				if (!content.Contains("class " + CROPPING_CLASS_NAME)) continue;

				// 命名空间必须一致才算冲突
				if (string.IsNullOrEmpty(namespaceName))
				{
					if (content.Contains("namespace ")) continue;
				}
				else
				{
					if (!content.Contains("namespace " + namespaceName)) continue;
				}

				return path.Replace("\\", "/");
			}

			return string.Empty;
		}
	}
}
