using System;
using AOT.Framework.ModuleSetting.Runtime;
using UnityEditor;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public sealed partial class BuildBaseConfigWindow
	{
		/// <summary>
		/// 绘制平台列表。
		/// </summary>
		private void DrawPlatforms()
		{
			m_platformsExpanded = BuildEditorGui.DrawFoldoutHeader(m_platformsExpanded, "平台");
			if (!m_platformsExpanded) return;

			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");

			for (var i = 0; i < platforms.arraySize; i++)
			{
				var element = platforms.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_platformId").stringValue;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, $"平台 {i} - {id}", true, ItemFoldoutStyle());
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deletePlatformIndex = i;
				EditorGUILayout.EndHorizontal();

				if (element.isExpanded)
				{
					var platformIdProperty = element.FindPropertyRelative("m_platformId");
					EditorGUILayout.LabelField(new GUIContent("Platform Id", "平台编号由 Build Target 自动生成，必须与运行时 PlatformName 一致（Android/iOS/Windows/WebGL/MacOs），不可手改"), new GUIContent(platformIdProperty.stringValue));
					if (!IsRuntimePlatformId(platformIdProperty.stringValue))
						EditorGUILayout.HelpBox($"平台编号 {platformIdProperty.stringValue} 与运行时平台名不一致，构建出的包可能找不到 CDN 资源；重新切换 Build Target 可自动修正。", MessageType.Warning);

					var buildTargetProperty = element.FindPropertyRelative("m_buildTarget");
					var previousPlatformId  = platformIdProperty.stringValue;
					EditorGUI.BeginChangeCheck();
					EditorGUILayout.PropertyField(buildTargetProperty);
					if (EditorGUI.EndChangeCheck())
					{
						var newPlatformId = MakeUniquePlatformId(platforms, i, PlatformIdForTarget((BuildTarget)buildTargetProperty.intValue));
						platformIdProperty.stringValue = newPlatformId;
						if (!string.Equals(previousPlatformId, newPlatformId, StringComparison.Ordinal))
							ReplaceChannelPlatformReference(previousPlatformId, newPlatformId);
					}

					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_outputKind"));

					// Adapter 用于区分同一 BuildTarget 下的不同打包方式（当前只有 WebGL 系：WebGL / 微信 / 抖音），仅 WebGL 目标显示。
					if (element.FindPropertyRelative("m_buildTarget").intValue == (int)BuildTarget.WebGL)
						EditorGUILayout.PropertyField(element.FindPropertyRelative("m_adapter"));

					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_downloadingMaxNum"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_failedTryAgainNum"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_asyncSystemMaxSlicePerFrame"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_encryptResources"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_encryptSaves"));
				}

				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加平台")) m_addPlatform = true;

			// 资源加密属于平台构建配置的一部分：放进「平台」折叠区，随平台一起收起。
			EditorGUILayout.Space(10f);
			DrawResourceEncryption();
			EditorGUILayout.Space(10f);
			DrawSaveEncryption();
		}

		/// <summary>
		/// 绘制资源加密配置：密钥由所有启用加密的平台共用。
		/// </summary>
		private void DrawResourceEncryption()
		{
			EditorGUILayout.LabelField("资源加密", EditorStyles.boldLabel);
			var envProperty = m_serializedBaseConfig.FindProperty("m_resourceEncryptionKeyEnv");
			if (envProperty != null && string.IsNullOrEmpty(envProperty.stringValue))
				envProperty.stringValue = BuildBaseConfig.DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV;
			if (envProperty != null)
				EditorGUILayout.PropertyField(envProperty, new GUIContent("资源加密密钥环境变量", envProperty.tooltip));

			var anyEncrypt = false;
			var platforms   = m_serializedBaseConfig.FindProperty("m_platforms");
			for (var i = 0; i < platforms.arraySize; i++)
			{
				var encrypt = platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_encryptResources");
				if (encrypt != null && encrypt.boolValue) anyEncrypt = true;
			}

			if (!anyEncrypt)
			{
				EditorGUILayout.HelpBox("当前没有平台启用资源加密。启用后密钥从环境变量读取，不写入资产。", MessageType.Info);
				return;
			}

			var envName = envProperty == null ? string.Empty : envProperty.stringValue;
			if (string.IsNullOrEmpty(envName)) envName = BuildBaseConfig.DEFAULT_RESOURCE_ENCRYPTION_KEY_ENV;
			var value = System.Environment.GetEnvironmentVariable(envName);
			if (string.IsNullOrEmpty(value))
			{
				EditorGUILayout.HelpBox($"已启用资源加密，但环境变量 {envName} 未设置。请在构建机/CI 设置该环境变量（Base64 32 字节）。", MessageType.Warning);
			}
			else if (!AOT.Launch.Encryption.ResourceEncryption.TryParseKey(value, out _, out var error))
			{
				EditorGUILayout.HelpBox($"环境变量 {envName} 已设置但无效：{error}", MessageType.Warning);
			}
			else
			{
				EditorGUILayout.HelpBox($"环境变量 {envName} 已设置且有效（密钥值不在窗口显示）。密钥随客户端下发，属于混淆级防护。", MessageType.Info);
			}
		}

		/// <summary>
		/// 绘制本地存档加密配置：密钥由所有启用存档加密的平台共用（环境变量读取，不写入资产）。
		/// </summary>
		private void DrawSaveEncryption()
		{
			EditorGUILayout.LabelField("存档加密", EditorStyles.boldLabel);
			var envProperty = m_serializedBaseConfig.FindProperty("m_saveEncryptionKeyEnv");
			if (envProperty != null && string.IsNullOrEmpty(envProperty.stringValue))
				envProperty.stringValue = BuildBaseConfig.DEFAULT_SAVE_ENCRYPTION_KEY_ENV;
			if (envProperty != null)
				EditorGUILayout.PropertyField(envProperty, new GUIContent("存档加密密钥环境变量", envProperty.tooltip));

			var anyEncrypt = false;
			var platforms   = m_serializedBaseConfig.FindProperty("m_platforms");
			for (var i = 0; i < platforms.arraySize; i++)
			{
				var encrypt = platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_encryptSaves");
				if (encrypt != null && encrypt.boolValue) anyEncrypt = true;
			}

			if (!anyEncrypt)
			{
				EditorGUILayout.HelpBox("当前没有平台启用存档加密。启用后密钥从环境变量读取，不写入资产。", MessageType.Info);
				return;
			}

			var envName = envProperty == null ? string.Empty : envProperty.stringValue;
			if (string.IsNullOrEmpty(envName)) envName = BuildBaseConfig.DEFAULT_SAVE_ENCRYPTION_KEY_ENV;
			var value = System.Environment.GetEnvironmentVariable(envName);
			if (string.IsNullOrWhiteSpace(value))
			{
				EditorGUILayout.HelpBox($"已启用存档加密，但环境变量 {envName} 未设置。请在构建机/CI 设置该环境变量（建议使用足够长的随机密钥）。", MessageType.Warning);
			}
			else
			{
				EditorGUILayout.HelpBox($"环境变量 {envName} 已设置（密钥值不在窗口显示）。密钥随客户端下发，属于混淆级防护；启用后需保持稳定，换密钥会导致旧档无法解密。", MessageType.Info);
			}
		}

		/// <summary>
		/// 绘制环境列表。
		/// </summary>
		private void DrawEnvironments()
		{
			m_environmentsExpanded = BuildEditorGui.DrawFoldoutHeader(m_environmentsExpanded, "环境");
			if (!m_environmentsExpanded) return;

			var environments = m_serializedBaseConfig.FindProperty("m_environments");

			for (var i = 0; i < environments.arraySize; i++)
			{
				var element = environments.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_environmentId").stringValue;
				var name    = element.FindPropertyRelative("m_displayName").stringValue;
				if (string.IsNullOrEmpty(name)) name = id;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, $"环境 {i} - {name}", true, ItemFoldoutStyle());
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteEnvironmentIndex = i;
				EditorGUILayout.EndHorizontal();

				if (element.isExpanded)
				{
					if (IsDuplicateEnvironmentId(environments, i, id))
						EditorGUILayout.HelpBox($"环境编号 {id} 与其他环境重复；构建请求按编号查找只会命中第一个。", MessageType.Warning);

					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_environmentId"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_displayName"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_cdnRoot"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_selectionPolicy"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_bundleUploadMode"));
					DrawUploadTargetField(element);
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_forceUpdate"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_showUpdateTips"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_updateAnnouncement"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_appDownloadUrl"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_resDownloadBackupCdnRoot"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_bundlePurgeCommand"));
				}

				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加环境")) m_addEnvironment = true;
		}

		/// <summary>
		/// 绘制上传目标输入框：为空时按上传方式叠加灰色示例占位，提示该填什么。
		/// </summary>
		/// <param name="element">环境序列化元素。</param>
		private static void DrawUploadTargetField(SerializedProperty element)
		{
			var targetProperty = element.FindPropertyRelative("m_bundleUploadTarget");
			var modeProperty   = element.FindPropertyRelative("m_bundleUploadMode");

			var rect  = EditorGUILayout.GetControlRect();
			var label = new GUIContent(targetProperty.displayName, targetProperty.tooltip);

			EditorGUI.BeginChangeCheck();
			var value = EditorGUI.TextField(rect, label, targetProperty.stringValue);
			if (EditorGUI.EndChangeCheck()) targetProperty.stringValue = value;

			// 有值或正在输入时不叠加占位，避免盖住光标与已输入文本。
			if (!string.IsNullOrEmpty(targetProperty.stringValue) || EditorGUIUtility.editingTextField) return;

			var placeholder   = UploadTargetPlaceholder((EBundleUploadMode)modeProperty.enumValueIndex);
			var hintWidth     = Mathf.Max(0f, rect.width - EditorGUIUtility.labelWidth - 4f);
			var hintRect      = new Rect(rect.x + EditorGUIUtility.labelWidth + 2f, rect.y, hintWidth, rect.height);
			var previousColor = GUI.color;
			GUI.color = new Color(1f, 1f, 1f, 0.45f);
			GUI.Label(hintRect, placeholder, EditorStyles.label);
			GUI.color = previousColor;

			// 外部命令模式的占位符较多，放在字段下方用固定宽度展示，避免 tooltip 按屏幕宽度乱折行。
			if ((EBundleUploadMode)modeProperty.enumValueIndex == EBundleUploadMode.ExternalCommand)
			{
				EditorGUILayout.HelpBox(
					"占位符：{file} 单个文件路径；{source} 资源目录；{target} 平台/v主.次；" +
					"{platform} 平台；{version} 完整 App 版本；{app} 主.次。\n" +
					"示例：ossutil cp \"{file}\" oss://bucket/CDN/{target}/",
					MessageType.None);
			}
		}

		/// <summary>
		/// 按上传方式返回上传目标的灰色示例文本。
		/// </summary>
		/// <param name="mode">上传方式。</param>
		/// <returns>示例文本。</returns>
		private static string UploadTargetPlaceholder(EBundleUploadMode mode)
		{
			switch (mode)
			{
				case EBundleUploadMode.LocalDirectory:
					return "例如 D:/cdn 或 //nas/cdn";
				case EBundleUploadMode.ExternalCommand:
					return "例如 ossutil cp \"{file}\" oss://bucket/CDN/{target}/";
				default:
					return "（先选择上传方式）";
			}
		}

		/// <summary>
		/// 新增一个平台并填入默认值。
		/// </summary>
		private void AddPlatform()
		{
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");
			platforms.InsertArrayElementAtIndex(platforms.arraySize);
			var element = platforms.GetArrayElementAtIndex(platforms.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_buildTarget").intValue  = (int)BuildTarget.Android;
			element.FindPropertyRelative("m_platformId").stringValue = MakeUniquePlatformId(platforms, platforms.arraySize - 1, PlatformIdForTarget(BuildTarget.Android));
			element.FindPropertyRelative("m_outputKind").intValue   = (int)EBuildOutputKind.Apk;
			element.FindPropertyRelative("m_adapter").stringValue   = string.Empty;
			element.FindPropertyRelative("m_downloadingMaxNum").intValue = GameSetting.DEFAULT_DOWNLOADING_MAX_NUM;
			element.FindPropertyRelative("m_failedTryAgainNum").intValue = GameSetting.DEFAULT_FAILED_TRY_AGAIN_NUM;
			element.FindPropertyRelative("m_asyncSystemMaxSlicePerFrame").intValue = GameSetting.DEFAULT_ASYNC_SYSTEM_MAX_SLICE_PER_FRAME;
			element.FindPropertyRelative("m_encryptResources").boolValue = false;
		}

		/// <summary>
		/// 删除指定下标的平台。
		/// </summary>
		/// <param name="index">平台下标。</param>
		private void DeletePlatform(int index)
		{
			var platforms = m_serializedBaseConfig.FindProperty("m_platforms");
			if (index < 0 || index >= platforms.arraySize) return;

			var platformId = platforms.GetArrayElementAtIndex(index).FindPropertyRelative("m_platformId").stringValue;
			var referenced = CountChannelPlatformReferences(platformId);
			var message = referenced > 0
				? $"平台 {platformId} 仍被 {referenced} 个渠道的 Valid Platforms 引用，删除后这些引用会变成无效编号。确定删除？"
				: $"确定删除平台 {platformId}？";
			if (!EditorUtility.DisplayDialog("删除平台", message, "删除", "取消")) return;

			// 引用类型元素第一次删除只会置空，需再删一次才真正移除。
			var sizeBefore = platforms.arraySize;
			platforms.DeleteArrayElementAtIndex(index);
			if (platforms.arraySize == sizeBefore) platforms.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 新增一个环境并填入默认值。
		/// </summary>
		private void AddEnvironment()
		{
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			environments.InsertArrayElementAtIndex(environments.arraySize);
			var element = environments.GetArrayElementAtIndex(environments.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_environmentId").stringValue   = NextEnvironmentId(environments);
			element.FindPropertyRelative("m_displayName").stringValue     = "新环境";
			element.FindPropertyRelative("m_cdnRoot").stringValue         = string.Empty;
			element.FindPropertyRelative("m_selectionPolicy").intValue    = (int)EBuildSelectionPolicy.Fixed;
			element.FindPropertyRelative("m_bundleUploadMode").intValue   = (int)EBundleUploadMode.None;
			element.FindPropertyRelative("m_bundleUploadTarget").stringValue = string.Empty;
			element.FindPropertyRelative("m_forceUpdate").boolValue       = false;
			element.FindPropertyRelative("m_showUpdateTips").boolValue    = true;
			element.FindPropertyRelative("m_updateAnnouncement").stringValue = string.Empty;
			element.FindPropertyRelative("m_appDownloadUrl").stringValue  = string.Empty;
			element.FindPropertyRelative("m_resDownloadBackupCdnRoot").stringValue = string.Empty;
			element.FindPropertyRelative("m_bundlePurgeCommand").stringValue = string.Empty;
		}

		/// <summary>
		/// 删除指定下标的环境。
		/// </summary>
		/// <param name="index">环境下标。</param>
		private void DeleteEnvironment(int index)
		{
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			if (index < 0 || index >= environments.arraySize) return;

			var sizeBefore = environments.arraySize;
			environments.DeleteArrayElementAtIndex(index);
			if (environments.arraySize == sizeBefore) environments.DeleteArrayElementAtIndex(index);
		}

		/// <summary>
		/// 按 BuildTarget 生成与运行时 PlatformName 一致的平台编号（未知目标回退枚举名）。
		/// </summary>
		/// <param name="target">Unity 构建目标。</param>
		/// <returns>平台编号。</returns>
		private static string PlatformIdForTarget(BuildTarget target)
		{
			switch (target)
			{
				case BuildTarget.Android:            return "Android";
				case BuildTarget.iOS:                return "iOS";
				case BuildTarget.StandaloneWindows64: return "Windows";
				case BuildTarget.StandaloneOSX:      return "MacOs";
				case BuildTarget.WebGL:              return "WebGL";
				default:                             return target.ToString();
			}
		}

		/// <summary>
		/// 判断平台编号是否与运行时 PlatformName 之一一致。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <returns>是否一致。</returns>
		private static bool IsRuntimePlatformId(string platformId)
		{
			return string.Equals(platformId, "Android", StringComparison.Ordinal)
			       || string.Equals(platformId, "iOS", StringComparison.Ordinal)
			       || string.Equals(platformId, "Windows", StringComparison.Ordinal)
			       || string.Equals(platformId, "WebGL", StringComparison.Ordinal)
			       || string.Equals(platformId, "MacOs", StringComparison.Ordinal);
		}

		/// <summary>
		/// 保证平台编号在同一列表内唯一；重名时追加数字后缀。
		/// </summary>
		/// <param name="platforms">平台数组属性。</param>
		/// <param name="selfIndex">当前平台元素下标（跳过自身）。</param>
		/// <param name="baseId">基础编号。</param>
		/// <returns>唯一的平台编号。</returns>
		private static string MakeUniquePlatformId(SerializedProperty platforms, int selfIndex, string baseId)
		{
			var candidate = baseId;
			var suffix    = 2;
			while (true)
			{
				var exists = false;
				for (var i = 0; i < platforms.arraySize; i++)
				{
					if (i == selfIndex) continue;
					if (platforms.GetArrayElementAtIndex(i).FindPropertyRelative("m_platformId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				candidate = baseId + suffix;
				suffix++;
			}
		}

		/// <summary>
		/// 判断环境编号是否与前面的环境重复。
		/// </summary>
		/// <param name="environments">环境数组属性。</param>
		/// <param name="index">当前环境下标。</param>
		/// <param name="id">环境编号。</param>
		/// <returns>是否与前项重复。</returns>
		private static bool IsDuplicateEnvironmentId(SerializedProperty environments, int index, string id)
		{
			if (string.IsNullOrEmpty(id)) return false;
			for (var i = 0; i < index; i++)
			{
				if (string.Equals(environments.GetArrayElementAtIndex(i).FindPropertyRelative("m_environmentId").stringValue, id,
				                  StringComparison.Ordinal))
					return true;
			}

			return false;
		}

		/// <summary>
		/// 把渠道 Valid Platforms 里的旧平台编号替换为新编号；新编号已存在时删除旧项，避免重复。
		/// </summary>
		/// <param name="oldId">旧平台编号。</param>
		/// <param name="newId">新平台编号。</param>
		private void ReplaceChannelPlatformReference(string oldId, string newId)
		{
			if (string.IsNullOrEmpty(oldId) || string.Equals(oldId, newId, StringComparison.Ordinal)) return;

			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			for (var i = 0; i < channels.arraySize; i++)
			{
				var valid  = channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_validPlatforms");
				var hasNew = ListContains(valid, newId);
				for (var j = valid.arraySize - 1; j >= 0; j--)
				{
					if (!string.Equals(valid.GetArrayElementAtIndex(j).stringValue, oldId, StringComparison.Ordinal)) continue;
					if (hasNew)
					{
						valid.DeleteArrayElementAtIndex(j);
					}
					else
					{
						valid.GetArrayElementAtIndex(j).stringValue = newId;
						hasNew = true;
					}
				}
			}
		}

		/// <summary>
		/// 统计渠道 Valid Platforms 中引用指定平台编号的渠道数。
		/// </summary>
		/// <param name="platformId">平台编号。</param>
		/// <returns>引用渠道数。</returns>
		private int CountChannelPlatformReferences(string platformId)
		{
			var count    = 0;
			var channels = m_serializedBaseConfig.FindProperty("m_channels");
			for (var i = 0; i < channels.arraySize; i++)
			{
				if (ListContains(channels.GetArrayElementAtIndex(i).FindPropertyRelative("m_validPlatforms"), platformId)) count++;
			}

			return count;
		}

		/// <summary>
		/// 生成不重复的环境编号。
		/// </summary>
		/// <param name="environments">环境数组属性。</param>
		/// <returns>环境编号。</returns>
		private static string NextEnvironmentId(SerializedProperty environments)
		{
			var suffix = environments.arraySize;
			while (true)
			{
				var candidate = $"environment{suffix}";
				var exists    = false;
				for (var i = 0; i < environments.arraySize; i++)
				{
					if (environments.GetArrayElementAtIndex(i).FindPropertyRelative("m_environmentId").stringValue != candidate) continue;
					exists = true;
					break;
				}

				if (!exists) return candidate;
				suffix++;
			}
		}

	}
}
