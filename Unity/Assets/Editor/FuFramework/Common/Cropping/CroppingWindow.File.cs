using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 防裁剪代码生成窗口 - 文件处理。
	/// 负责类型路径解析、保存目录选择与文件保存。
	/// </summary>
	public sealed partial class CroppingWindow
	{
		/// <summary>
		/// 更新类型信息
		/// </summary>
		private void UpdateTypeInfo()
		{
			if (m_dropdownOptions.Length == 0 || m_selectedDropdownIndex >= m_dropdownOptions.Length)
				return;

			var targetTypeName = m_dropdownOptions[m_selectedDropdownIndex];
			if (string.IsNullOrEmpty(targetTypeName) || targetTypeName == "Empty")
				return;

			try
			{
				var targetType = UtilityAOT.Assembly.GetType(targetTypeName);
				if (targetType != null)
				{
					m_currentTypeName      = targetTypeName;
					m_targetNamespace      = targetType.Namespace ?? "";
					m_currentTypeAssetPath = FindTypeAssetPath(targetType);
					m_customFileName       = GetDefaultFileName();
				}
			}
			catch (Exception ex)
			{
				FuLogger.LogWarning($"获取类型信息失败: {ex.Message}");
				m_currentTypeName      = "未知类型";
				m_targetNamespace      = "";
				m_currentTypeAssetPath = "Assets";
			}
		}

		/// <summary>
		/// 查找类型在Assets中的路径
		/// </summary>
		private string FindTypeAssetPath(System.Type targetType)
		{
			try
			{
				var typeName      = targetType.Name;
				var namespaceName = targetType.Namespace ?? "";

				// 方法1: 通过类型名称精确查找脚本文件
				var allScriptPaths = new List<string>();
				foreach (var guid in AssetDatabase.FindAssets($"t:Script {typeName}"))
				{
					var scriptPath = AssetDatabase.GUIDToAssetPath(guid);
					if (!string.IsNullOrEmpty(scriptPath) && scriptPath.EndsWith(".cs")) allScriptPaths.Add(scriptPath);
				}

				foreach (var scriptPath in allScriptPaths)
				{
					// 读取脚本文件内容，检查是否包含该类型
					var scriptContent = File.ReadAllText(scriptPath);
					if (scriptContent.Contains($"class {typeName}")  ||
					    scriptContent.Contains($"struct {typeName}") ||
					    scriptContent.Contains($"interface {typeName}"))
					{
						// 如果命名空间也匹配，则更精确
						if (string.IsNullOrEmpty(namespaceName) || scriptContent.Contains($"namespace {namespaceName}"))
						{
							return Path.GetDirectoryName(scriptPath)?.Replace("\\", "/");
						}
					}
				}

				// 方法2: 通过命名空间猜测路径
				if (!string.IsNullOrEmpty(namespaceName))
				{
					var namespacePath = namespaceName.Replace('.', '/');
					var possiblePaths = new[]
					{
						$"Assets/{namespacePath}",
						$"Assets/Scripts/{namespacePath}",
						$"Assets/{namespacePath}/Scripts",
						namespacePath
					};

					foreach (var path in possiblePaths)
					{
						if (AssetDatabase.IsValidFolder(path))
						{
							return path;
						}
					}

					// 如果文件夹不存在，但命名空间有效，创建对应的文件夹结构
					var assetsNamespacePath = $"Assets/{namespacePath}";
					return assetsNamespacePath;
				}

				// 方法3: 查找程序集对应的asmdef文件
				var assemblyName = targetType.Assembly.GetName().Name;
				var asmdefPaths  = new List<string>();
				foreach (var guid in AssetDatabase.FindAssets($"{assemblyName} t:AssemblyDefinitionAsset"))
				{
					var path = AssetDatabase.GUIDToAssetPath(guid);
					if (!string.IsNullOrEmpty(path)) asmdefPaths.Add(path);
				}

				if (asmdefPaths.Count > 0)
				{
					return Path.GetDirectoryName(asmdefPaths[0])?.Replace("\\", "/");
				}
			}
			catch (Exception ex)
			{
				FuLogger.LogWarning($"查找类型路径时出错: {ex.Message}");
			}

			return "Assets";
		}

		/// <summary>
		/// 重置到类型路径
		/// </summary>
		private void ResetToTypePath()
		{
			UpdateTypeInfo();
			ShowNotification(new GUIContent { text = "路径已重置到目标类型所在文件夹" });
		}

		/// <summary>
		/// 获取默认文件名
		/// </summary>
		private string GetDefaultFileName()
		{
			return CROPPING_CLASS_NAME + ".cs";
		}

		/// <summary>
		/// 获取保存目录
		/// </summary>
		private string GetSaveDirectory()
		{
			// 优先使用目标类型所在文件夹路径
			if (!string.IsNullOrEmpty(m_currentTypeAssetPath))
			{
				// 检查路径是否存在，如果不存在但启用了自动创建，则返回该路径
				if (m_autoCreateFolder || AssetDatabase.IsValidFolder(m_currentTypeAssetPath))
				{
					return m_currentTypeAssetPath;
				}
			}

			// 备用方案：使用Assets根目录
			return "Assets";
		}

		/// <summary>
		/// 浏览保存目录
		/// </summary>
		private void BrowseSaveDirectory()
		{
			var defaultPath     = GetSaveDirectory();
			var fullDefaultPath = defaultPath;

			if (defaultPath.StartsWith("Assets"))
			{
				fullDefaultPath = Path.Combine(Application.dataPath, defaultPath.Replace("Assets/", "").Replace("Assets", ""));
			}

			var selectedPath = EditorUtility.SaveFolderPanel("选择保存目录", fullDefaultPath, "");

			if (!string.IsNullOrEmpty(selectedPath))
			{
				// 转换为Assets相对路径
				if (selectedPath.StartsWith(Application.dataPath))
				{
					m_currentTypeAssetPath = "Assets" + selectedPath.Substring(Application.dataPath.Length);
				}
				else
				{
					// 如果不在Assets目录内，提示用户
					if (EditorUtility.DisplayDialog("路径警告",
					                                "选择的路径不在Assets目录内，这可能导致Unity无法识别文件。是否继续？", "继续", "取消"))
					{
						m_currentTypeAssetPath = selectedPath;
					}
				}
			}
		}

		/// <summary>
		/// 打开保存目录
		/// </summary>
		private void OpenSaveDirectory()
		{
			var directory = GetSaveDirectory();
			var fullPath  = directory;

			// 如果是Assets相对路径，转换为完整路径
			if (directory.StartsWith("Assets"))
			{
				fullPath = Path.Combine(Application.dataPath, directory.Replace("Assets/", "").Replace("Assets", ""));
			}

			if (Directory.Exists(fullPath))
			{
				EditorUtility.RevealInFinder(fullPath);
			}
			else if (m_autoCreateFolder)
			{
				// 如果启用了自动创建，显示将创建的路径
				ShowNotification(new GUIContent { text = "目录不存在，保存时将自动创建" });
			}
			else
			{
				ShowNotification(new GUIContent { text = "目录不存在" });
			}
		}

		/// <summary>
		/// 生成并保存文件
		/// </summary>
		private void GenerateAndSaveFile()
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

				// 更新类型信息（确保路径是最新的）
				UpdateTypeInfo();

				// 生成代码
				var code = GenerateCroppingCode(targetType);
				m_generatedText = code;

				// 确定文件名
				var fileName = string.IsNullOrEmpty(m_customFileName) ? GetDefaultFileName() : m_customFileName;
				if (!fileName.EndsWith(".cs"))
					fileName += ".cs";

				// 确定保存路径 - 使用目标类型所在文件夹
				var saveDirectory = GetSaveDirectory();
				var fullPath      = Path.Combine(saveDirectory, fileName).Replace("\\", "/");

				// 保存前检查类名冲突：同一命名空间已存在同名类会产生 CS0101
				var conflictingPath = FindConflictingScript(fullPath, m_targetNamespace);
				if (!string.IsNullOrEmpty(conflictingPath))
				{
					var namespaceLabel = string.IsNullOrEmpty(m_targetNamespace) ? "全局命名空间" : $"命名空间 {m_targetNamespace}";
					var overwrite = EditorUtility.DisplayDialog(
						"类名冲突",
						$"{namespaceLabel} 中已存在类 {CROPPING_CLASS_NAME}（{conflictingPath}）。\n继续保存会产生重复定义（CS0101）。\n是否覆盖该文件？",
						"覆盖", "取消");
					if (!overwrite) return;
					fullPath = conflictingPath;
				}
				else if (File.Exists(fullPath))
				{
					if (!EditorUtility.DisplayDialog("覆盖确认", $"文件已存在：\n{fullPath}\n是否覆盖？", "覆盖", "取消"))
						return;
				}

				// 确保目录存在
				if (m_autoCreateFolder)
				{
					var fullDirectory = saveDirectory;
					if (saveDirectory.StartsWith("Assets"))
					{
						fullDirectory = Path.Combine(Application.dataPath, saveDirectory.Replace("Assets/", "").Replace("Assets", ""));
					}

					if (!Directory.Exists(fullDirectory))
					{
						Directory.CreateDirectory(fullDirectory);
						FuLogger.LogInfo($"创建目录: {fullDirectory}");
					}
				}

				// 保存文件
				File.WriteAllText(fullPath, code, Encoding.UTF8);

				// 刷新Unity资产数据库
				AssetDatabase.Refresh();

				ShowNotification(new GUIContent { text = $"文件已保存到目标类型所在文件夹: {fullPath}" });
				FuLogger.LogInfo($"防裁剪代码文件已保存: {fullPath}");

				// 选中新创建的文件
				var relativePath = fullPath;
				if (fullPath.StartsWith(Application.dataPath))
				{
					relativePath = "Assets" + fullPath.Substring(Application.dataPath.Length);
				}

				var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(relativePath);
				if (asset != null)
				{
					Selection.activeObject = asset;
					EditorGUIUtility.PingObject(asset);
				}
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"保存文件时出错: {ex.Message}\n{ex.StackTrace}");
				ShowNotification(new GUIContent { text = "保存失败，请查看控制台日志" });
			}
		}
	}
}
