using System;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 渠道身份应用与恢复：包名、应用名、Android/iOS 图标、Android 签名。
	/// 身份的应用时机是 player 步骤开始前；构建结束（含失败）恢复到 default 渠道。
	/// </summary>
	public static class BuildChannelIdentity
	{
		/// <summary>
		/// default 渠道编号。
		/// </summary>
		private const int DEFAULT_CHANNEL_ID = 0;

		/// <summary>
		/// Catalog 不可用时的兜底包名。
		/// </summary>
		private const string FALLBACK_APPLICATION_ID = "com.fustudio.frameworkDemo";

		/// <summary>
		/// Catalog 不可用时的兜底应用名。
		/// </summary>
		private const string FALLBACK_PRODUCT_NAME = "FuFrameworkDemo";

		/// <summary>
		/// 应用 default 渠道身份（编辑器启动与构建结束的基线）。任何失败只记录告警并回退内置身份，不向外抛异常。
		/// </summary>
		public static void ApplyDefaultIdentity()
		{
			try
			{
				var catalog = BuildBaseConfig.EnsureBaseConfig();

				var channel = catalog.FindChannel(DEFAULT_CHANNEL_ID);
				if (channel == null)
				{
					FuLogger.LogWarning("构建数据缺少 default 渠道，使用内置默认身份。");
					ApplyFallbackIdentity();
					return;
				}

				var applicationId = string.IsNullOrEmpty(channel.ApplicationId) ? FALLBACK_APPLICATION_ID : channel.ApplicationId;
				var productName   = string.IsNullOrEmpty(channel.ProductName) ? FALLBACK_PRODUCT_NAME : channel.ProductName;

				PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, applicationId);
				PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, applicationId);
				PlayerSettings.productName = productName;

				ApplyChannelIcons(BuildTargetGroup.Android, channel.IconPath);
				ApplyChannelIcons(BuildTargetGroup.iOS, channel.IconPath);

				if (!ApplySigningProfile(catalog, channel.SigningProfileId, false, out var signingError))
					FuLogger.LogWarning($"default 渠道签名未应用：{signingError}");
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"应用 default 渠道身份失败：{e.Message}");
				ApplyFallbackIdentity();
			}
		}

		/// <summary>
		/// 应用指定渠道身份。Android 渠道必须能解析出签名档案且密码环境变量齐全。
		/// </summary>
		/// <param name="channel">渠道定义。</param>
		/// <param name="catalog">构建数据。</param>
		/// <param name="group">目标构建分组。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		public static bool TryApplyChannelIdentity(BuildChannelDefinition channel, BuildBaseConfig catalog,
		                                            BuildTargetGroup group, out string error)
		{
			error = null;
			if (channel == null)
			{
				error = "渠道定义为空";
				return false;
			}

			var defaultChannel = catalog.FindChannel(DEFAULT_CHANNEL_ID);

			var applicationId = !string.IsNullOrEmpty(channel.ApplicationId)
				? channel.ApplicationId
				: defaultChannel != null && !string.IsNullOrEmpty(defaultChannel.ApplicationId)
					? defaultChannel.ApplicationId
					: PlayerSettings.GetApplicationIdentifier(group);
			if (string.IsNullOrEmpty(applicationId))
			{
				error = $"渠道 {channel.ChannelId} 无法确定包名";
				return false;
			}

			var productName = !string.IsNullOrEmpty(channel.ProductName)
				? channel.ProductName
				: defaultChannel != null && !string.IsNullOrEmpty(defaultChannel.ProductName)
					? defaultChannel.ProductName
					: PlayerSettings.productName;

			PlayerSettings.SetApplicationIdentifier(group, applicationId);
			PlayerSettings.productName = productName;

			if (!ApplyChannelIcons(group, channel.IconPath))
			{
				error = $"渠道 {channel.ChannelId} 的图标不存在：{channel.IconPath}";
				return false;
			}

			// 签名只对 Android 有意义；iOS 由 Xcode 侧决定。
			if (group == BuildTargetGroup.Android)
			{
				var profileId = !string.IsNullOrEmpty(channel.SigningProfileId)
					? channel.SigningProfileId
					: defaultChannel != null ? defaultChannel.SigningProfileId : string.Empty;
				if (!ApplySigningProfile(catalog, profileId, true, out error)) return false;
			}

			AssetDatabase.SaveAssets();
			return true;
		}

		/// <summary>
		/// 应用指定构建分组的图标（Android / iOS）；路径为空表示清空图标（恢复 default 基线）。
		/// 其他分组不做图标处理。
		/// </summary>
		/// <param name="group">构建分组。</param>
		/// <param name="iconPath">图标资产路径。</param>
		/// <returns>路径非空但资产不存在时返回 false。</returns>
		private static bool ApplyChannelIcons(BuildTargetGroup group, string iconPath)
		{
			if (group != BuildTargetGroup.Android && group != BuildTargetGroup.iOS) return true;

			var sizes = PlayerSettings.GetIconSizesForTargetGroup(group);
			var icons = new Texture2D[sizes.Length];
			if (!string.IsNullOrEmpty(iconPath))
			{
				var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
				if (texture == null) return false;
				for (var i = 0; i < icons.Length; i++)
				{
					icons[i] = texture;
				}
			}

			PlayerSettings.SetIconsForTargetGroup(group, icons);
			return true;
		}

		/// <summary>
		/// 应用签名档案：写入 keystore 路径、别名与密码。
		/// </summary>
		/// <param name="catalog">构建数据。</param>
		/// <param name="profileId">档案编号。</param>
		/// <param name="requirePasswords">是否要求密码环境变量必须有值（构建为 true，启动为 false）。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否成功。</returns>
		private static bool ApplySigningProfile(BuildBaseConfig catalog, string profileId, bool requirePasswords,
		                                        out string error)
		{
			error = null;
			if (string.IsNullOrEmpty(profileId))
			{
				error = "Android 渠道未配置签名档案编号";
				return false;
			}

			var profile = catalog.FindSigningProfile(profileId);
			if (profile == null)
			{
				error = $"找不到签名档案：{profileId}";
				return false;
			}

			if (string.IsNullOrEmpty(profile.KeystorePath) || string.IsNullOrEmpty(profile.Keyalias))
			{
				error = $"签名档案 {profileId} 缺少 keystorePath 或 keyalias";
				return false;
			}

			var keystorePass = ReadEnvironmentVariable(profile.KeystorePassEnv);
			var keyaliasPass = ReadEnvironmentVariable(profile.KeyaliasPassEnv);

			if (requirePasswords)
			{
				if (string.IsNullOrEmpty(keystorePass))
				{
					error = $"缺少签名密码环境变量：{profile.KeystorePassEnv}";
					return false;
				}

				if (string.IsNullOrEmpty(keyaliasPass))
				{
					error = $"缺少签名密码环境变量：{profile.KeyaliasPassEnv}";
					return false;
				}
			}

			PlayerSettings.Android.keystoreName = profile.KeystorePath;
			PlayerSettings.Android.keyaliasName = profile.Keyalias;
			PlayerSettings.Android.keystorePass = keystorePass ?? string.Empty;
			PlayerSettings.Android.keyaliasPass = keyaliasPass ?? string.Empty;
			return true;
		}

		/// <summary>
		/// 读取环境变量；变量名为空时返回 null。
		/// </summary>
		/// <param name="name">环境变量名。</param>
		/// <returns>变量值或 null。</returns>
		private static string ReadEnvironmentVariable(string name)
		{
			if (string.IsNullOrEmpty(name)) return null;
			return Environment.GetEnvironmentVariable(name);
		}

		/// <summary>
		/// Catalog 不可用时的兜底身份：只恢复包名与应用名，签名与图标保持当前值。
		/// </summary>
		private static void ApplyFallbackIdentity()
		{
			PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, FALLBACK_APPLICATION_ID);
			PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, FALLBACK_APPLICATION_ID);
			PlayerSettings.productName = FALLBACK_PRODUCT_NAME;
		}
	}
}
