using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildBaseConfigWindow
	{
		/// <summary>
		/// 绘制渠道列表。
		/// </summary>
		private void DrawChannels()
		{
			m_channelsExpanded = BuildEditorGui.DrawFoldoutHeader(m_channelsExpanded, "渠道");
			if (!m_channelsExpanded) return;

			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			EditorGUILayout.HelpBox("default 渠道（编号 0）是编辑器启动与构建结束的身份基线，不能删除。", MessageType.Info);
			EditorGUILayout.HelpBox(
				"渠道 SDK：路径相对仓库根（绝对路径也支持）；zip 根内容会逐个解压到 Assets/Plugins/Android/ChannelSDK/，同名后者覆盖；构建结束 / 编辑器退出 / 启动时自动回滚。真实 SDK 不入库，只有测试 SDK 与 README 入库。",
				MessageType.Info);

			for (var i = 0; i < channels.arraySize; i++)
			{
				var element = channels.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_channelId");
				var name    = element.FindPropertyRelative("m_channelName").stringValue;
				if (string.IsNullOrEmpty(name)) name = id.intValue.ToString();

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				if (s_channelFoldoutStyle == null)
					s_channelFoldoutStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
				element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, $"渠道 {i} - {name}", true, s_channelFoldoutStyle);
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteChannelIndex = i;
				EditorGUILayout.EndHorizontal();

				if (element.isExpanded)
				{
					// 图标放在渠道卡片顶部；路径字段仍在下方可直接编辑，这里提供对象选择器回写路径。
					var iconProp    = element.FindPropertyRelative("m_iconPath");
					var currentIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconProp.stringValue);
					EditorGUILayout.BeginHorizontal();
					EditorGUILayout.LabelField("图标选择", GUILayout.Width(EditorGUIUtility.labelWidth));
					var pickedIcon = (Texture2D)EditorGUILayout.ObjectField(currentIcon, typeof(Texture2D), false,
						GUILayout.Width(54f), GUILayout.Height(54f));
					EditorGUILayout.EndHorizontal();
					if (pickedIcon != currentIcon)
						iconProp.stringValue = pickedIcon == null ? string.Empty : AssetDatabase.GetAssetPath(pickedIcon);

					EditorGUILayout.LabelField(new GUIContent("Channel Id（只读）", "渠道编号，自动生成、全链路唯一；0 是 default 渠道（不能删除）"), new GUIContent(id.intValue.ToString()));
					DrawChannelField(element, "m_channelName", "Channel Name");
					DrawChannelField(element, "m_applicationId", "Application Id");
					DrawChannelField(element, "m_productName", "Product Name");
					DrawSigningProfileField(element);
					DrawSdkPackagesField(element);
					DrawSdkPackageHashesField(element);
					DrawValidPlatformsField(element);
					DrawChannelField(element, "m_defines",
						"Defines（该渠道额外启用的脚本宏，如 CHANNEL_HUAWEI）", true);
				}

				EditorGUILayout.EndVertical();
				if (i < channels.arraySize - 1) EditorGUILayout.Space(16f);
			}

			if (BuildEditorGui.DrawGreenButton("添加渠道")) m_addChannel = true;
		}

		/// <summary>
		/// 带字段说明的渠道字段标签宽度。
		/// </summary>
		private const float CHANNEL_HINT_LABEL_WIDTH = 420f;

		/// <summary>
		/// 渠道标题用的加粗折叠样式；静态字段不会被 EditorWindow 序列化。
		/// </summary>
		private static GUIStyle s_channelFoldoutStyle;

		/// <summary>
		/// 平台/环境标题用的加粗折叠样式。
		/// </summary>
		private static GUIStyle s_itemFoldoutStyle;

		/// <summary>
		/// 获取平台/环境标题的加粗折叠样式。
		/// </summary>
		/// <returns>折叠样式。</returns>
		private static GUIStyle ItemFoldoutStyle()
		{
			if (s_itemFoldoutStyle == null)
				s_itemFoldoutStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
			return s_itemFoldoutStyle;
		}

		/// <summary>
		/// 绘制渠道的单个字段。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		/// <param name="propertyName">字段名。</param>
		/// <param name="label">显示标签；可带括号说明。</param>
		/// <param name="wideLabel">是否临时加宽标签列以容纳说明。</param>
		private static void DrawChannelField(SerializedProperty element, string propertyName, string label, bool wideLabel = false)
		{
			var previousLabelWidth = EditorGUIUtility.labelWidth;
			if (wideLabel) EditorGUIUtility.labelWidth = CHANNEL_HINT_LABEL_WIDTH;

			var property = element.FindPropertyRelative(propertyName);
			EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);

			EditorGUIUtility.labelWidth = previousLabelWidth;
		}

		/// <summary>
		/// 绘制签名档案下拉：只允许选择已有的签名档案编号，空值表示沿用 default 渠道。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSigningProfileField(SerializedProperty element)
		{
			var signingId = element.FindPropertyRelative("m_signingProfileId");
			var profiles  = m_serializedBaseConfig.FindProperty("m_signingProfiles");

			var options = new string[profiles.arraySize + 1];
			options[0] = "(无)";
			var index = 0;
			for (var i = 0; i < profiles.arraySize; i++)
			{
				var profileId = profiles.GetArrayElementAtIndex(i).FindPropertyRelative("m_profileId").stringValue;
				options[i + 1] = profileId;
				if (string.Equals(signingId.stringValue, profileId, StringComparison.Ordinal)) index = i + 1;
			}

			var newIndex = EditorGUILayout.Popup(new GUIContent("Signing Profile Id", "空=使用 default 渠道的签名档案"),
				index, options);
			if (newIndex == index) return;

			Undo.RecordObject(m_baseConfig, "修改渠道签名档案");
			signingId.stringValue = newIndex == 0 ? string.Empty : options[newIndex];
			m_channelListChanged = true;
		}

		/// <summary>
		/// 绘制允许平台勾选：勾选表示限制到这些平台，全部不勾表示不限平台。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawValidPlatformsField(SerializedProperty element)
		{
			var valid     = element.FindPropertyRelative("m_validPlatforms");
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");

			EditorGUILayout.LabelField("Valid Platforms（勾选=仅允许这些平台；全不勾=不限）", EditorStyles.boldLabel);
			if (platforms.arraySize == 0)
			{
				EditorGUILayout.LabelField("(构建数据中没有平台)", EditorStyles.miniLabel);
				return;
			}

			EditorGUI.indentLevel++;
			for (var i = 0; i < platforms.arraySize; i++)
			{
				var platformId = platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_platformId").stringValue;
				var has        = ListContains(valid, platformId);
				var newHas     = EditorGUILayout.ToggleLeft(platformId, has);
				if (newHas == has) continue;

				Undo.RecordObject(m_baseConfig, "修改渠道允许平台");
				SetListContains(valid, platformId, newHas);
				m_channelListChanged = true;
			}
			EditorGUI.indentLevel--;
		}

		/// <summary>
		/// 判断字符串列表属性是否包含指定值。
		/// </summary>
		/// <param name="list">字符串列表属性。</param>
		/// <param name="value">要查找的值。</param>
		/// <returns>是否包含。</returns>
		private static bool ListContains(SerializedProperty list, string value)
		{
			for (var i = 0; i < list.arraySize; i++)
			{
				if (string.Equals(list.GetArrayElementAtIndex(i).stringValue, value, StringComparison.Ordinal)) return true;
			}

			return false;
		}

		/// <summary>
		/// 按包含状态增删字符串列表项。
		/// </summary>
		/// <param name="list">字符串列表属性。</param>
		/// <param name="value">要增删的值。</param>
		/// <param name="enabled">true 添加，false 删除。</param>
		private static void SetListContains(SerializedProperty list, string value, bool enabled)
		{
			var index = -1;
			for (var i = 0; i < list.arraySize; i++)
			{
				if (!string.Equals(list.GetArrayElementAtIndex(i).stringValue, value, StringComparison.Ordinal)) continue;
				index = i;
				break;
			}

			if (enabled)
			{
				if (index >= 0) return;
				list.InsertArrayElementAtIndex(list.arraySize);
				list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = value;
				return;
			}

			if (index >= 0) list.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 绘制渠道 SDK 包列表：每行支持文本编辑与 zip 文件选择。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSdkPackagesField(SerializedProperty element)
		{
			var packages = element.FindPropertyRelative("m_sdkPackages");
			var hashes   = element.FindPropertyRelative("m_sdkPackageHashes");

			EditorGUILayout.Space(8f);
			EditorGUILayout.BeginHorizontal();
			var foldoutRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight, GUILayout.Width(16f));
			packages.isExpanded = EditorGUI.Foldout(foldoutRect, packages.isExpanded, GUIContent.none, true);
			EditorGUILayout.LabelField("Sdk Packages（原生 SDK 的 zip 路径，相对仓库根或绝对路径；构建时解压注入）",
				EditorStyles.boldLabel, GUILayout.Width(Mathf.Max(200f, EditorGUIUtility.currentViewWidth - 100f)));
			GUILayout.Label(packages.arraySize.ToString(), EditorStyles.miniLabel, GUILayout.Width(40f));
			EditorGUILayout.EndHorizontal();

			if (!packages.isExpanded) return;

			for (var i = 0; i < packages.arraySize; i++)
			{
				var item = packages.GetArrayElementAtIndex(i);
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.PropertyField(item, GUIContent.none);
				if (GUILayout.Button("选择…", GUILayout.Width(64f))) PickSdkPackage(item);
				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("+", GUILayout.Width(22f))) AddSdkPackage(packages, hashes);
			using (new EditorGUI.DisabledScope(packages.arraySize == 0))
			{
				if (GUILayout.Button("−", GUILayout.Width(22f)))
					DeleteSdkPackage(packages, hashes, packages.arraySize - 1);
			}
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 绘制渠道 SDK 哈希列表，并提供「按 SDK 包计算并填入」按钮。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void DrawSdkPackageHashesField(SerializedProperty element)
		{
			DrawChannelField(element, "m_sdkPackageHashes",
				"Sdk Package Hashes（与包同序的 SHA-256；空=不锁定，非空时数量必须与包一致）", true);

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("按 SDK 包计算并填入哈希", GUILayout.Width(200f)))
				ComputeSdkPackageHashes(element);
			EditorGUILayout.EndHorizontal();
		}

		/// <summary>
		/// 按当前 SDK 包顺序计算 SHA-256 并整体写回哈希列表；任一包缺失或无效时一项都不写。
		/// 只改内存副本，仍需点「保存」才落盘。
		/// </summary>
		/// <param name="element">渠道元素属性。</param>
		private void ComputeSdkPackageHashes(SerializedProperty element)
		{
			var packages = element.FindPropertyRelative("m_sdkPackages");
			var hashes   = element.FindPropertyRelative("m_sdkPackageHashes");

			var pathList = new List<string>(packages.arraySize);
			for (var i = 0; i < packages.arraySize; i++)
				pathList.Add(packages.GetArrayElementAtIndex(i).stringValue);

			if (!BuildChannelSdk.TryValidate(pathList, null, out _, out var computed, out var error))
			{
				EditorUtility.DisplayDialog("计算渠道 SDK 哈希失败", error, "确定");
				return;
			}

			Undo.RecordObject(m_baseConfig, "计算渠道 SDK 哈希");
			hashes.arraySize = computed.Length;
			for (var i = 0; i < computed.Length; i++)
				hashes.GetArrayElementAtIndex(i).stringValue = computed[i];
			m_channelListChanged = true;
		}

		/// <summary>
		/// 选择 zip 文件并写入对应列表项；仓库内路径存相对路径，仓库外存绝对路径。
		/// </summary>
		/// <param name="item">SDK 包列表项。</param>
		private void PickSdkPackage(SerializedProperty item)
		{
			var startDirectory = BuildChannelSdk.RepositoryRoot;
			if (!string.IsNullOrEmpty(item.stringValue))
			{
				try
				{
					var directory = Path.GetDirectoryName(BuildChannelSdk.ResolvePackagePath(item.stringValue));
					if (!string.IsNullOrEmpty(directory)) startDirectory = directory;
				}
				catch (Exception)
				{
					// 路径非法时回退到仓库根，不中断窗口绘制。
				}
			}

			var selected = EditorUtility.OpenFilePanel("选择渠道 SDK 包", startDirectory, "zip");
			if (string.IsNullOrEmpty(selected)) return;

			Undo.RecordObject(m_baseConfig, "选择渠道 SDK 包");
			item.stringValue = ToStoredPath(selected);
			m_channelListChanged = true;
		}

		/// <summary>
		/// 追加一个空的 SDK 包；若哈希列表与包列表原本对齐，同步追加空哈希。
		/// </summary>
		/// <param name="packages">SDK 包数组属性。</param>
		/// <param name="hashes">哈希数组属性。</param>
		private void AddSdkPackage(SerializedProperty packages, SerializedProperty hashes)
		{
			Undo.RecordObject(m_baseConfig, "添加渠道 SDK 包");
			var aligned = hashes.arraySize == packages.arraySize;
			packages.InsertArrayElementAtIndex(packages.arraySize);
			packages.GetArrayElementAtIndex(packages.arraySize - 1).stringValue = string.Empty;

			if (aligned)
			{
				hashes.InsertArrayElementAtIndex(hashes.arraySize);
				hashes.GetArrayElementAtIndex(hashes.arraySize - 1).stringValue = string.Empty;
			}

			m_channelListChanged = true;
		}

		/// <summary>
		/// 删除指定下标的 SDK 包；若哈希列表与包列表原本对齐，同步删除对应哈希。
		/// </summary>
		/// <param name="packages">SDK 包数组属性。</param>
		/// <param name="hashes">哈希数组属性。</param>
		/// <param name="index">要删除的下标。</param>
		private void DeleteSdkPackage(SerializedProperty packages, SerializedProperty hashes, int index)
		{
			if (index < 0 || index >= packages.arraySize) return;

			Undo.RecordObject(m_baseConfig, "删除渠道 SDK 包");
			if (hashes.arraySize == packages.arraySize) hashes.DeleteArrayElementAtIndex(index);
			packages.DeleteArrayElementAtIndex(index);
			m_channelListChanged = true;
		}

		/// <summary>
		/// 把选择器返回的绝对路径转成存储形式：仓库内为相对路径，仓库外保留绝对路径。
		/// </summary>
		/// <param name="absolutePath">绝对路径。</param>
		/// <returns>存储路径。</returns>
		private static string ToStoredPath(string absolutePath)
		{
			var fullPath = Path.GetFullPath(absolutePath);
			var root     = Path.GetFullPath(BuildChannelSdk.RepositoryRoot);
			if (!root.EndsWith(Path.DirectorySeparatorChar.ToString())) root += Path.DirectorySeparatorChar;

			return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
				? fullPath.Substring(root.Length).Replace('\\', '/')
				: fullPath;
		}

		/// <summary>
		/// 新增一个渠道并填入空默认值。
		/// </summary>
		private void AddChannel()
		{
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			channels.InsertArrayElementAtIndex(channels.arraySize);
			var element = channels.GetArrayElementAtIndex(channels.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_channelId").intValue = NextChannelId(channels);
			element.FindPropertyRelative("m_channelName").stringValue = "newChannel";
			element.FindPropertyRelative("m_applicationId").stringValue = string.Empty;
			element.FindPropertyRelative("m_productName").stringValue = string.Empty;
			element.FindPropertyRelative("m_iconPath").stringValue = string.Empty;
			element.FindPropertyRelative("m_signingProfileId").stringValue = string.Empty;
			element.FindPropertyRelative("m_sdkPackages").arraySize = 0;
			element.FindPropertyRelative("m_sdkPackageHashes").arraySize = 0;
			element.FindPropertyRelative("m_validPlatforms").arraySize = 0;
			element.FindPropertyRelative("m_defines").arraySize = 0;
		}

		/// <summary>
		/// 删除指定下标的渠道；default 渠道拒绝删除。
		/// </summary>
		/// <param name="index">渠道下标。</param>
		private void DeleteChannel(int index)
		{
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			if (index < 0 || index >= channels.arraySize) return;
			var id = channels.GetArrayElementAtIndex(index).FindPropertyRelative("m_channelId").intValue;
			if (id == 0)
			{
				EditorUtility.DisplayDialog("无法删除", "default 渠道（编号 0）是身份基线，不能删除。", "确定");
				return;
			}

			// 渠道可能被历史构建请求 JSON 引用，删除前一律确认。
			if (!EditorUtility.DisplayDialog("删除渠道", $"渠道 {id} 可能被历史请求引用，确定删除？", "删除", "取消"))
				return;

			// 引用类型元素第一次删除只会置空，需再删一次才真正移除。
			var sizeBefore = channels.arraySize;
			channels.DeleteArrayElementAtIndex(index);
			if (channels.arraySize == sizeBefore) channels.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 计算下一个渠道编号。
		/// </summary>
		/// <param name="channels">渠道数组属性。</param>
		/// <returns>未被使用的最大编号 + 1。</returns>
		private static int NextChannelId(SerializedProperty channels)
		{
			var next = 0;
			for (var i = 0; i < channels.arraySize; i++)
			{
				var id = channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_channelId").intValue;
				if (id >= next) next = id + 1;
			}

			return next;
		}

	}
}
