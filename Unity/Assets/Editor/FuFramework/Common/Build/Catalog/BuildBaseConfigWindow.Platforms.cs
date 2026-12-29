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
						ResetCommandVisibility();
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
			if (!m_environmentsExpanded)
			{
				ResetCommandVisibility();
				return;
			}

			var environments = m_serializedBaseConfig.FindProperty("m_environments");

			for (var i = 0; i < environments.arraySize; i++)
			{
				var element = environments.GetArrayElementAtIndex(i);
				var id      = element.FindPropertyRelative("m_environmentId").stringValue;
				var name    = element.FindPropertyRelative("m_displayName").stringValue;
				if (string.IsNullOrEmpty(name)) name = id;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				var expanded = EditorGUILayout.Foldout(element.isExpanded, $"环境 {i} - {name}", true, ItemFoldoutStyle());
				if (expanded != element.isExpanded)
				{
					ResetCommandVisibility();
					element.isExpanded = expanded;
				}
				if (GUILayout.Button("删除", GUILayout.Width(60f))) m_deleteEnvironmentIndex = i;
				EditorGUILayout.EndHorizontal();

				if (element.isExpanded)
				{
					if (IsDuplicateEnvironmentId(environments, i, id))
						EditorGUILayout.HelpBox($"环境编号 {id} 与其他环境重复；构建请求按编号查找只会命中第一个。", MessageType.Warning);

					EditorGUI.BeginChangeCheck();
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_environmentId"));
					if (EditorGUI.EndChangeCheck()) ResetCommandVisibility();
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_displayName"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_cdnRoot"));
					var gateway = element.FindPropertyRelative("m_gatewayRoot");
					EditorGUILayout.PropertyField(gateway, new GUIContent("网关根地址", "仅填写协议、域名或 IP 和端口。不要填写 /directory、路径或密钥。"));
					if (string.IsNullOrWhiteSpace(gateway.stringValue))
						EditorGUILayout.HelpBox("出客户端包前请配置该环境的网关入口。", MessageType.Warning);
					else if (!EnvironmentConfig.TryNormalizeGatewayRoot(gateway.stringValue, id, true, out var root))
						EditorGUILayout.HelpBox("网关地址无效。请填写根地址，例如 https://game.example.com。", MessageType.Error);
					else if (new Uri(root).IsLoopback)
						EditorGUILayout.HelpBox("回环地址指向运行游戏的设备。真机联调请填写设备可达的网关地址。", MessageType.Warning);
					var modeProperty = element.FindPropertyRelative("m_bundleUploadMode");
					var previousMode = (EBundleUploadMode)modeProperty.intValue;
					EditorGUI.BeginChangeCheck();
					EditorGUILayout.PropertyField(modeProperty);
					if (EditorGUI.EndChangeCheck()) OnUploadModeChanged(i, element, previousMode);
					DrawUploadTargetField(element);
					if (i < m_uploadDrafts.Count && m_uploadDrafts[i].id == id)
						EditorGUILayout.HelpBox("保存时只保留当前上传方式的目标。", MessageType.Info);
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_forceUpdate"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_showUpdateTips"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_updateAnnouncement"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_appDownloadUrl"));
					EditorGUILayout.PropertyField(element.FindPropertyRelative("m_resDownloadBackupCdnRoot"));
					DrawPurgeCommandField(element);
				}

				EditorGUILayout.EndVertical();
			}

			if (BuildEditorGui.DrawGreenButton("添加环境")) m_addEnvironment = true;
		}

		/// <summary>
		/// 新增一个平台并填入默认值。
		/// </summary>
		private void AddPlatform()
		{
			ResetCommandVisibility();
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
			ResetCommandVisibility();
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
			ResetCommandVisibility();
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			environments.InsertArrayElementAtIndex(environments.arraySize);
			var element = environments.GetArrayElementAtIndex(environments.arraySize - 1);
			element.isExpanded = true;
			element.FindPropertyRelative("m_environmentId").stringValue   = NextEnvironmentId(environments);
			element.FindPropertyRelative("m_displayName").stringValue     = "新环境";
			element.FindPropertyRelative("m_cdnRoot").stringValue         = string.Empty;
			element.FindPropertyRelative("m_gatewayRoot").stringValue     = string.Empty;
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
			ResetCommandVisibility();
			var environments = m_serializedBaseConfig.FindProperty("m_environments");
			if (index < 0 || index >= environments.arraySize) return;

			if (index < m_uploadDrafts.Count) m_uploadDrafts.RemoveAt(index);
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
