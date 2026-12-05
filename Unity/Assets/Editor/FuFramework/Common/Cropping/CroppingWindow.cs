using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 防裁剪代码生成窗口。
	/// 功能：
	///     1. 用于生成防裁剪代码，防止代码被裁剪。
	/// </summary>
	public sealed partial class CroppingWindow : EditorWindow
	{
		/// <summary>
		/// 生成的防裁剪类名称（默认名，保存前会检测同名冲突）。
		/// </summary>
		private const string CROPPING_CLASS_NAME = "CroppingClassDefine";

		/// <summary>
		/// 类型下拉框选项数组。
		/// </summary>
		private string[] m_dropdownOptions = { "Empty" };

		/// <summary>
		/// 忽略的类型数组。
		/// </summary>
		private readonly string[] m_ignoredTypes =
		{
			"UnityEngine".ToLower(),
			"UnityEditor".ToLower(),
			"Mono".ToLower(),
			"System".ToLower(),
			"dnlib".ToLower(),
			"Hotfix".ToLower(),
			"Unity.Baselib".ToLower(),
			".Editor".ToLower(),
			"JetBrains".ToLower(),
			"NUnit".ToLower()
		};

		/// <summary>
		/// 类型下拉框选择索引。
		/// </summary>
		private int m_selectedDropdownIndex;

		/// <summary>
		/// 搜索文本框文本。
		/// </summary>
		private string m_searchText = string.Empty;

		/// <summary>
		/// 生成的代码文本。
		/// </summary>
		private string m_generatedText = string.Empty;

		/// <summary>
		/// 搜索缓存字典。key: 类型名，value: 类型信息数组（包含类型名和类型路径）】
		/// </summary>
		private readonly Dictionary<string, string[]> m_searchCache = new();

		/// <summary>
		/// 是否包含嵌套类型。
		/// </summary>
		private bool m_includeNestedTypes = true;

		/// <summary>
		/// 是否包含泛型类型。
		/// </summary>
		private bool m_includeGenericTypes = true;

		/// <summary>
		/// 是否包含私有类型。
		/// </summary>
		private bool m_includePrivateTypes = false;

		/// <summary>
		/// 自定义文件名。
		/// </summary>
		private string m_customFileName = "";

		/// <summary>
		/// 是否自动创建文件夹（如不存在）。
		/// </summary>
		private bool m_autoCreateFolder = true;

		/// <summary>
		/// 滚动条位置
		/// </summary>
		private Vector2 m_scrollPosition = Vector2.zero;

		/// <summary>
		/// 当前选择的类型名
		/// </summary>
		private string m_currentTypeName = "";

		/// <summary>
		/// 当前选择的类型路径
		/// </summary>
		private string m_currentTypeAssetPath = "";

		/// <summary>
		/// 目标命名空间
		/// </summary>
		private string m_targetNamespace = "";


		[MenuItem("FuFramework/代码防裁剪工具", false, FuMenuPriority.TOOL_CROPPING)]
		public static void ShowWindow()
		{
			var window = GetWindow<CroppingWindow>("Cropping");
			window.minSize = new Vector2(800,  600);
			window.maxSize = new Vector2(1200, 800);
			window.Show();
		}

		private void OnGUI()
		{
			DrawToolbar();
			DrawOptions();
			DrawFileOptions();
			DrawContentArea();
		}

		/// <summary>
		/// 绘制工具栏
		/// </summary>
		private void DrawToolbar()
		{
			GUILayout.BeginHorizontal(EditorStyles.toolbar);
			{
				GUILayout.Label("查询类型:", EditorStyles.label, GUILayout.Width(100));
				m_searchText = EditorGUILayout.TextField(m_searchText, EditorStyles.toolbarTextField, GUILayout.Width(400));

				if (GUILayout.Button("查询", EditorStyles.toolbarButton, GUILayout.Width(100)))
				{
					SearchTypes();
				}

				GUILayout.FlexibleSpace();

				if (GUILayout.Button("清除缓存", EditorStyles.toolbarButton, GUILayout.Width(120)))
				{
					m_searchCache.Clear();
					ShowNotification(new GUIContent { text = "缓存已清除" });
				}
			}
			GUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制选项区域
		/// </summary>
		private void DrawOptions()
		{
			GUILayout.Space(5);

			// 类型选择行
			GUILayout.BeginHorizontal();
			{
				GUILayout.Label("类型选择:", EditorStyles.label, GUILayout.Width(100));
				var newDropdownIndex = EditorGUILayout.Popup(m_selectedDropdownIndex, m_dropdownOptions, EditorStyles.toolbarDropDown, GUILayout.Width(400));
				if (!newDropdownIndex.Equals(m_selectedDropdownIndex))
				{
					m_selectedDropdownIndex = newDropdownIndex;
					UpdateTypeInfo();
				}

				GUILayout.FlexibleSpace();

				if (GUILayout.Button("生成", EditorStyles.toolbarButton, GUILayout.Width(100)))
				{
					GenerateCode();
				}
			}
			GUILayout.EndHorizontal();

			// 选项行
			GUILayout.BeginHorizontal();
			{
				GUILayout.Label("生成选项:", EditorStyles.label, GUILayout.Width(100));

				m_includeNestedTypes  = EditorGUILayout.ToggleLeft("包含嵌套类型", m_includeNestedTypes,  GUILayout.Width(120));
				m_includeGenericTypes = EditorGUILayout.ToggleLeft("包含泛型类型", m_includeGenericTypes, GUILayout.Width(120));
				m_includePrivateTypes = EditorGUILayout.ToggleLeft("包含私有类型", m_includePrivateTypes, GUILayout.Width(120));

				GUILayout.FlexibleSpace();
			}
			GUILayout.EndHorizontal();

			GUILayout.Space(10);
		}

		/// <summary>
		/// 绘制文件选项区域
		/// </summary>
		private void DrawFileOptions()
		{
			GUILayout.BeginVertical(GUI.skin.box);
			{
				GUILayout.Label("文件生成选项", EditorStyles.boldLabel);

				GUILayout.BeginHorizontal();
				{
					GUILayout.Label("目标类型:", EditorStyles.label, GUILayout.Width(100));
					EditorGUILayout.LabelField(string.IsNullOrEmpty(m_currentTypeName) ? "未选择" : m_currentTypeName, EditorStyles.textField);
					GUILayout.FlexibleSpace();
				}
				GUILayout.EndHorizontal();

				if (!string.IsNullOrEmpty(m_targetNamespace))
				{
					GUILayout.BeginHorizontal();
					{
						GUILayout.Label("命名空间:", EditorStyles.label, GUILayout.Width(100));
						EditorGUILayout.LabelField(m_targetNamespace, EditorStyles.textField);
						GUILayout.FlexibleSpace();
					}
					GUILayout.EndHorizontal();
				}

				GUILayout.BeginHorizontal();
				{
					GUILayout.Label("文件名称:", EditorStyles.label, GUILayout.Width(100));
					m_customFileName = EditorGUILayout.TextField(m_customFileName, GUILayout.Width(300));
					if (GUILayout.Button("使用默认", GUILayout.Width(60)))
					{
						m_customFileName = GetDefaultFileName();
					}
				}
				GUILayout.EndHorizontal();

				GUILayout.BeginHorizontal();
				{
					GUILayout.Label("保存路径:", EditorStyles.label, GUILayout.Width(100));
					EditorGUILayout.LabelField(GetSaveDirectory(), EditorStyles.textField);
					if (GUILayout.Button("浏览", GUILayout.Width(60)))
					{
						BrowseSaveDirectory();
					}

					if (GUILayout.Button("重置路径", GUILayout.Width(60)))
					{
						ResetToTypePath();
					}
				}
				GUILayout.EndHorizontal();

				m_autoCreateFolder = EditorGUILayout.ToggleLeft("自动创建文件夹（如不存在）", m_autoCreateFolder);

				GUILayout.BeginHorizontal();
				{
					GUILayout.FlexibleSpace();
					if (GUILayout.Button("生成并保存文件", GUILayout.Width(120)))
					{
						GenerateAndSaveFile();
					}

					if (GUILayout.Button("打开所在文件夹", GUILayout.Width(120)))
					{
						OpenSaveDirectory();
					}
				}
				GUILayout.EndHorizontal();
			}
			GUILayout.EndVertical();

			GUILayout.Space(10);
		}

		/// <summary>
		/// 绘制内容区域
		/// </summary>
		private void DrawContentArea()
		{
			GUILayout.Label("生成的防裁剪代码:", EditorStyles.boldLabel);

			m_scrollPosition = EditorGUILayout.BeginScrollView(m_scrollPosition, GUILayout.ExpandHeight(true));
			{
				var textAreaStyle = new GUIStyle(EditorStyles.textArea)
				{
					wordWrap = true,
					fontSize = 12
				};

				m_generatedText = EditorGUILayout.TextArea(m_generatedText, textAreaStyle, GUILayout.ExpandHeight(true));
			}
			EditorGUILayout.EndScrollView();

			// 底部统计信息
			if (!string.IsNullOrEmpty(m_generatedText))
			{
				var lineCount = m_generatedText.Split('\n').Length;
				GUILayout.Label($"生成完成，共 {lineCount} 行代码", EditorStyles.helpBox);
			}
		}

		/// <summary>
		/// 定期重绘，确保通知信息正常显示
		/// </summary>
		private void OnInspectorUpdate()
		{
			Repaint();
		}
	}
}
