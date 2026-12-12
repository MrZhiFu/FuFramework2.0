using System;
using System.IO;
using AOT.Framework.Core.Log;
using Newtonsoft.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildUploader
	{
		/// <summary>
		/// 生成并上传远端更新配置 RemoteUpdateConfig.json（客户端启动第一跳）。
		/// 资源下载地址由环境 CDN 根 + 平台自动拼成含 {0} 占位的形式（运行期替换为 v{主.次}）。
		/// </summary>
		/// <param name="env">构建环境定义。</param>
		/// <param name="platform">平台编号。</param>
		/// <param name="appVersion">App 版本号。</param>
		/// <param name="grayVersion">灰度版本号；空表示清空灰度。</param>
		/// <param name="grayRatio">灰度比例。</param>
		/// <param name="graySalt">灰度盐值。</param>
		/// <param name="grayWhitelist">灰度白名单（分号/逗号分隔）。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string PublishRemoteUpdateConfig(BuildEnvironmentDefinition env, string platform, string appVersion,
		                                                string grayVersion, int grayRatio, string graySalt, string grayWhitelist)
		{
			if (string.IsNullOrEmpty(env.CdnRoot)) return "发布更新配置失败：环境缺少 CDN 根地址（CdnRoot）。";

			var cdnRoot = env.CdnRoot;
			if (!cdnRoot.EndsWith("/")) cdnRoot += "/";
			// 运行期用 string.Format(ResDownloadUrl, "v{主.次}") 替换 {0}，所以这里只写 {0}，不写 v{0}。
			var resUrl = $"{cdnRoot}{platform}/{{0}}/";

			// 备用地址独立配置；未填时回落到主地址（与旧行为一致）。
			var backupRoot = string.IsNullOrEmpty(env.ResDownloadBackupCdnRoot) ? cdnRoot : env.ResDownloadBackupCdnRoot;
			if (!backupRoot.EndsWith("/")) backupRoot += "/";
			var backupUrl = $"{backupRoot}{platform}/{{0}}/";

			var record = new RemoteUpdateConfigRecord
			{
				ForceUpdate          = env.ForceUpdate,
				ShowUpdateTips       = env.ShowUpdateTips,
				UpdateAnnouncement   = env.UpdateAnnouncement,
				AppDownloadUrl       = env.AppDownloadUrl,
				ResDownloadUrl       = resUrl,
				ResDownloadBackupUrl = backupUrl,
				GrayResVersion       = grayVersion ?? string.Empty,
				GrayRatio            = grayRatio,
				GraySalt             = graySalt ?? string.Empty,
				GrayWhitelist        = SplitWhitelist(grayWhitelist),
			};
			var json = JsonConvert.SerializeObject(record, Formatting.Indented);

			if (env.BundleUploadMode == EBundleUploadMode.LocalDirectory)
			{
				if (string.IsNullOrEmpty(env.BundleUploadTarget)) return "本地上传目标为空：请检查环境的 BundleUploadTarget。";
				var platformDir = Path.Combine(env.BundleUploadTarget, platform);
				try
				{
					Directory.CreateDirectory(platformDir);
					File.WriteAllText(Path.Combine(platformDir, REMOTE_CONFIG_FILE), json);
				}
				catch (Exception e)
				{
					return $"写入更新配置失败：{platformDir}（{e.Message}）";
				}

				FuLogger.LogInfo($"更新配置已写入：{Path.Combine(platformDir, REMOTE_CONFIG_FILE)}");
				return null;
			}

			var template = env.BundleUploadTarget;
			if (string.IsNullOrEmpty(template)) return "外部命令上传模式缺少命令模板（BundleUploadTarget 为空）。";

			// 临时文件保持 RemoteUpdateConfig.json 文件名，远端文件名才正确。
			var tempDir  = Path.Combine(Path.GetTempPath(), $"fubuild-update-config-{DateTime.Now.Ticks}");
			var tempPath = Path.Combine(tempDir, REMOTE_CONFIG_FILE);
			try
			{
				Directory.CreateDirectory(tempDir);
				File.WriteAllText(tempPath, json);
				// {target} 用平台目录（配置文件放在 {平台}/ 下，不在 v{主.次}/ 里）。
				var error = RunExternalCommand(template, tempPath, platform, platform, platform, appVersion);
				if (!string.IsNullOrEmpty(error)) return error;
			}
			catch (Exception e)
			{
				return $"上传更新配置失败：{e.Message}";
			}
			finally
			{
				try
				{
					if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
				}
				catch (Exception)
				{
					// 临时目录删除失败不影响发布结果。
				}
			}

			FuLogger.LogInfo($"更新配置已上传：{platform}/{REMOTE_CONFIG_FILE}");
			return null;
		}

	}
}
