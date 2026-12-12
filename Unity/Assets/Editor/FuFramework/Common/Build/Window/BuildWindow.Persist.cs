using System;
using AOT.Framework.Core.Log;
using Newtonsoft.Json;
using UnityEditor;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 单窗口构建入口——上次选择的读写、默认值构造与失效值夹紧。
	/// </summary>
	public sealed partial class BuildWindow
	{
		/// <summary>
		/// 回滚面板灰度参数键。
		/// </summary>
		private const string ROLLBACK_GRAY_RATIO_KEY     = "FuFramework.Build.Window.RollbackGrayRatio";
		private const string ROLLBACK_GRAY_SALT_KEY      = "FuFramework.Build.Window.RollbackGraySalt";
		private const string ROLLBACK_GRAY_WHITELIST_KEY = "FuFramework.Build.Window.RollbackGrayWhitelist";
		private const string ROLLBACK_GRAY_ENV_KEY       = "FuFramework.Build.Window.RollbackGrayEnvironment";

		/// <summary>
		/// 从 EditorPrefs 读取上次选择；JSON 解析失败或数据失效时回退默认值并夹紧。
		/// </summary>
		private void LoadRequest()
		{
			var json    = EditorPrefs.GetString(REQUEST_PREFS_KEY, string.Empty);
			BuildRequest request = null;
			if (!string.IsNullOrEmpty(json))
			{
				try
				{
					request = JsonConvert.DeserializeObject<BuildRequest>(json);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"读取上次构建参数失败，已回退默认值：{e.Message}");
				}
			}

			m_request = request ?? CreateDefaultRequest();
			ClampRequest();

			m_rollbackGrayEnvironment = EditorPrefs.GetString(ROLLBACK_GRAY_ENV_KEY, string.Empty);
			m_rollbackGrayRatio       = EditorPrefs.GetInt(ROLLBACK_GRAY_RATIO_KEY, 0);
			m_rollbackGraySalt        = EditorPrefs.GetString(ROLLBACK_GRAY_SALT_KEY, string.Empty);
			m_rollbackGrayWhitelist   = EditorPrefs.GetString(ROLLBACK_GRAY_WHITELIST_KEY, string.Empty);
			if (!string.Equals(m_rollbackGrayEnvironment, m_request.EnvironmentId, StringComparison.Ordinal))
			{
				m_rollbackGrayEnvironment = m_request.EnvironmentId;
				m_rollbackGrayRatio       = 0;
				m_rollbackGraySalt        = string.Empty;
				m_rollbackGrayWhitelist   = string.Empty;
			}
		}

		/// <summary>
		/// 把当前请求以 JSON 文本写入 EditorPrefs。
		/// </summary>
		private void SaveRequest()
		{
			EditorPrefs.SetInt(ROLLBACK_GRAY_RATIO_KEY, m_rollbackGrayRatio);
			EditorPrefs.SetString(ROLLBACK_GRAY_SALT_KEY, m_rollbackGraySalt ?? string.Empty);
			EditorPrefs.SetString(ROLLBACK_GRAY_WHITELIST_KEY, m_rollbackGrayWhitelist ?? string.Empty);
			EditorPrefs.SetString(ROLLBACK_GRAY_ENV_KEY, m_rollbackGrayEnvironment ?? string.Empty);
			if (m_request == null) return;
			EditorPrefs.SetString(REQUEST_PREFS_KEY, m_request.ToJson());
		}

		/// <summary>
		/// 创建首次打开时的默认请求：Android / dev / test / 渠道 0 / PkgAndRes / 平台默认产物 / Builds / 空版本 / 构建号 0。
		/// </summary>
		/// <returns>默认构建请求。</returns>
		private BuildRequest CreateDefaultRequest()
		{
			var platform = m_baseConfig.FindPlatform("Android");
			return new BuildRequest
			{
				Platform      = "Android",
				Variant       = "dev",
				EnvironmentId = "test",
				ChannelId     = 0,
				Scope         = BuildRequest.SCOPE_PKG_AND_RES,
				OutputKind    = DefaultOutputKindForPlatform(platform),
				OutputRoot    = "Builds",
				Version       = PlayerSettings.bundleVersion,
				BuildNumber   = 0,
			};
		}

		/// <summary>
		/// 把请求中失效的取值夹紧到当前构建数据可用的范围。
		/// </summary>
		private void ClampRequest()
		{
			if (m_baseConfig == null) ReloadAssets();

			var platform = m_baseConfig.FindPlatform(m_request.Platform);
			if (platform == null && m_baseConfig.Platforms.Count > 0)
			{
				platform           = m_baseConfig.Platforms[0];
				m_request.Platform = platform.PlatformId;
			}

			if (m_modeConfig.FindMode(m_request.Variant) == null)
			{
				if (!string.IsNullOrEmpty(m_request.Variant))
					FuLogger.LogWarning($"上次选择的构建模式 {m_request.Variant} 已不存在，已回退到 {BuildModeConfig.MODE_DEV}。");
				m_request.Variant = BuildModeConfig.MODE_DEV;
			}

			if (m_baseConfig.FindEnvironment(m_request.EnvironmentId) == null)
				m_request.EnvironmentId = DefaultEnvironmentId();

			ClampChannel(platform);
			ClampScope();
			ClampOutputKind(platform);

			if (m_request.BuildNumber < 0) m_request.BuildNumber = 0;
			if (string.IsNullOrEmpty(m_request.OutputRoot)) m_request.OutputRoot = "Builds";
			if (string.IsNullOrEmpty(m_request.Version)) m_request.Version = PlayerSettings.bundleVersion;
		}

		/// <summary>
		/// 把渠道夹紧到当前平台允许的渠道；没有可用渠道时退回 0。
		/// </summary>
		/// <param name="platform">当前平台定义。</param>
		private void ClampChannel(BuildPlatformDefinition platform)
		{
			var channel = m_baseConfig.FindChannel(m_request.ChannelId);
			if (channel != null && IsChannelValidForPlatform(channel, platform)) return;

			for (var i = 0; i < m_baseConfig.Channels.Count; i++)
			{
				if (!IsChannelValidForPlatform(m_baseConfig.Channels[i], platform)) continue;
				m_request.ChannelId = m_baseConfig.Channels[i].ChannelId;
				return;
			}

			m_request.ChannelId = 0;
		}

		/// <summary>
		/// 把构建范围夹紧到合法值，默认 PkgAndRes。
		/// </summary>
		private void ClampScope()
		{
			if (!IsValidScope(m_request.Scope)) m_request.Scope = BuildRequest.SCOPE_PKG_AND_RES;
		}

		/// <summary>
		/// 把产物形态夹紧到当前平台允许的值。
		/// </summary>
		/// <param name="platform">当前平台定义。</param>
		private void ClampOutputKind(BuildPlatformDefinition platform)
		{
			if (platform == null) return;
			if (!string.IsNullOrEmpty(m_request.OutputKind) &&
			    IsOutputKindAllowed(platform.BuildTarget, m_request.OutputKind)) return;

			m_request.OutputKind = DefaultOutputKindForPlatform(platform);
		}

		/// <summary>
		/// 计算平台默认产物形态：直接取平台定义中的产物形态。
		/// </summary>
		/// <param name="platform">平台定义（可为空）。</param>
		/// <returns>产物形态名称。</returns>
		private static string DefaultOutputKindForPlatform(BuildPlatformDefinition platform)
		{
			return platform == null ? nameof(EBuildOutputKind.Apk) : platform.OutputKind.ToString();
		}

		/// <summary>
		/// 默认环境编号：优先 test，其次第一个环境。
		/// </summary>
		/// <returns>环境编号。</returns>
		private string DefaultEnvironmentId()
		{
			if (m_baseConfig.FindEnvironment("test") != null) return "test";
			return m_baseConfig.Environments.Count > 0 ? m_baseConfig.Environments[0].EnvironmentId : "test";
		}

		/// <summary>
		/// 判断渠道是否允许某平台（空 ValidPlatforms 表示不限平台）。
		/// </summary>
		/// <param name="channel">渠道定义。</param>
		/// <param name="platform">平台定义（可为空）。</param>
		/// <returns>是否允许。</returns>
		private static bool IsChannelValidForPlatform(BuildChannelDefinition channel, BuildPlatformDefinition platform)
		{
			if (channel == null) return false;
			var valid = channel.ValidPlatforms;
			if (valid == null || valid.Count == 0) return true;
			if (platform == null) return true;

			for (var i = 0; i < valid.Count; i++)
			{
				if (string.Equals(valid[i], platform.PlatformId, StringComparison.OrdinalIgnoreCase)) return true;
			}

			return false;
		}

		/// <summary>
		/// 判断构建范围是否合法（四种之一，大小写不敏感）。
		/// </summary>
		/// <param name="scope">构建范围。</param>
		/// <returns>是否合法。</returns>
		private static bool IsValidScope(string scope)
		{
			return string.Equals(scope, BuildRequest.SCOPE_PKG_ONLY, StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(scope, BuildRequest.SCOPE_PKG_AND_RES, StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(scope, BuildRequest.SCOPE_RES_ONLY, StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(scope, BuildRequest.SCOPE_EMPTY_PKG, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// 判断产物形态是否与平台匹配（空表示跟随默认，视为合法）。
		/// </summary>
		/// <param name="target">Unity 构建目标。</param>
		/// <param name="outputKind">产物形态。</param>
		/// <returns>是否合法。</returns>
		private static bool IsOutputKindAllowed(BuildTarget target, string outputKind)
		{
			var value = outputKind?.Trim();
			if (string.IsNullOrEmpty(value)) return true;

			if (target == BuildTarget.Android)
				return string.Equals(value, nameof(EBuildOutputKind.Apk), StringComparison.OrdinalIgnoreCase) ||
				       string.Equals(value, nameof(EBuildOutputKind.Aab), StringComparison.OrdinalIgnoreCase);
			if (target == BuildTarget.StandaloneWindows64)
				return string.Equals(value, nameof(EBuildOutputKind.Exe), StringComparison.OrdinalIgnoreCase);
			return string.Equals(value, nameof(EBuildOutputKind.Directory), StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// 是否为开发版变体。
		/// </summary>
		/// <param name="variant">变体名。</param>
		/// <returns>是否 dev。</returns>
		private static bool IsDev(string variant) =>
			string.Equals(variant, "dev", StringComparison.OrdinalIgnoreCase);

		/// <summary>
		/// 是否为正式版变体。
		/// </summary>
		/// <param name="variant">变体名。</param>
		/// <returns>是否 release。</returns>
		private static bool IsRelease(string variant) =>
			string.Equals(variant, "release", StringComparison.OrdinalIgnoreCase);
	}
}
