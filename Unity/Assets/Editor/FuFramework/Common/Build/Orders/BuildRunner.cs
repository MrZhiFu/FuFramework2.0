using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 一次构建请求的执行结果。
	/// </summary>
	public enum EBuildRunResult
	{
		/// <summary>
		/// 构建完成。
		/// </summary>
		Succeeded,

		/// <summary>
		/// 构建失败。
		/// </summary>
		Failed,

		/// <summary>
		/// 已写入待续跑请求，等待域重载后由 Pending 机制继续。
		/// </summary>
		ReloadScheduled,
	}

	/// <summary>
	/// 构建请求执行器：校验请求 → 按步骤执行 → 记录 state.json 与 manifest。
	/// 支持 PkgOnly / PkgAndRes / ResOnly / EmptyPkg 范围、buildNumber 锁定构建号；渠道/平台/环境来自构建目录。
	/// </summary>
	public static partial class BuildRunner
	{
		/// <summary>
		/// 执行一份构建请求。
		/// </summary>
		/// <param name="request">构建请求。</param>
		/// <returns>执行结果。</returns>
		public static EBuildRunResult Run(BuildRequest request)
		{
			if (request == null)
			{
				FuLogger.LogError("构建请求为空。");
				return EBuildRunResult.Failed;
			}

			if (BuildProductHelper.HasPendingBuild())
			{
				FuLogger.LogError("已存在进行中的构建请求，拒绝重复触发。");
				return EBuildRunResult.Failed;
			}

			if (!ValidateRequest(request, out var platform, out var environment, out var channel, out var error))
			{
				FuLogger.LogError(error);
				return EBuildRunResult.Failed;
			}

			var target = platform.BuildTarget;
			if (EditorUserBuildSettings.activeBuildTarget != target)
			{
				FuLogger.LogError($"当前构建目标平台是 {EditorUserBuildSettings.activeBuildTarget}，请先切换到 {target} 平台。");
				return EBuildRunResult.Failed;
			}

			if (target == BuildTarget.Android && !BuildProductHelper.CheckAndroidBuildPrerequisites())
			{
				FuLogger.LogError("Android 构建预检未通过（Input Handling）。");
				return EBuildRunResult.Failed;
			}

			var buildId = BuildStateStore.Create(request, BuildManifestWriter.GetGitCommit());
			var state   = BuildStateStore.Load(buildId);
			state.Artifacts["channelName"] = channel.ChannelName;
			state.Artifacts["environment"] = environment.EnvironmentId;
			state.Artifacts["platform"]    = platform.PlatformId;
			BuildStateStore.Save(state);

			// EmptyPkg 的资源全部来自 CDN：先确认构建环境填了 CDN 根地址，
			// 否则产出的包必然在启动阶段因「CDN 根地址为空」失败。失败在 prepare 前落 state，不产半成品。
			if (IsScope(request.Scope, BuildRequest.SCOPE_EMPTY_PKG) &&
			    !BuildProductHelper.TryValidateEmptyPkgRuntimeConfig(environment, out var cdnError))
			{
				state.MarkFailed(BuildStepNames.Prepare, cdnError);
				BuildStateStore.Save(state);
				FuLogger.LogError(cdnError);
				return EBuildRunResult.Failed;
			}

			// 预检渠道 SDK 包：缺包 / 不可读在进入 prepare 前失败并落 state，不产半成品。
			if (!BuildChannelSdk.TryCheckPackages(channel.SdkPackages, channel.SdkPackageHashes, out var sdkError))
			{
				state.MarkFailed(BuildStepNames.Prepare, sdkError);
				BuildStateStore.Save(state);
				FuLogger.LogError(sdkError);
				return EBuildRunResult.Failed;
			}

			state.SetStep(BuildStepNames.Prepare, BuildStepStatus.Running);
			BuildStateStore.Save(state);

			var scopeDefines = BuildScopeDefines(channel.Defines, request.Scope);
			if (!BuildProductHelper.ApplyVariantSettings(target, request.Variant, buildId, scopeDefines,
				    out var original, out var reloadRequired, out var applyError))
			{
				state.MarkFailed(BuildStepNames.Prepare, applyError);
				BuildStateStore.Save(state);
				FuLogger.LogError(applyError);
				return EBuildRunResult.Failed;
			}

			state.SetStep(BuildStepNames.Prepare, BuildStepStatus.Done);
			BuildStateStore.Save(state);

			if (reloadRequired)
			{
				FuLogger.LogInfo($"构建请求 {buildId} 已应用变体设置，等待域重载后续跑。");
				return EBuildRunResult.ReloadScheduled;
			}

			return ExecuteRemaining(state, target, platform, original, true);
		}

		/// <summary>
		/// 从 state.json 继续一次未完成的构建（Pending 域重载路径调用）。
		/// </summary>
		/// <param name="buildId">构建编号。</param>
		/// <returns>执行结果。</returns>
		public static EBuildRunResult Resume(string buildId)
		{
			BuildState state;
			try
			{
				state = BuildStateStore.Load(buildId);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"读取构建状态失败：{e.Message}");
				return EBuildRunResult.Failed;
			}

			var prepareStep = state.FindStep(BuildStepNames.Prepare);
			if (prepareStep == null || prepareStep.Status != BuildStepStatus.Done)
			{
				FuLogger.LogError($"构建 {buildId} 的 prepare 未完成，无法续跑。");
				return EBuildRunResult.Failed;
			}

			var catalog  = BuildBaseConfig.EnsureBaseConfig();
			var platform = catalog.FindPlatform(state.Request.Platform);
			if (platform == null)
			{
				var error = $"构建状态中的平台不存在：{state.Request.Platform}";
				state.MarkFailed(BuildStepNames.Prepare, error);
				BuildStateStore.Save(state);
				FuLogger.LogError(error);
				return EBuildRunResult.Failed;
			}

			return ExecuteRemaining(state, platform.BuildTarget, platform, default, false);
		}

		/// <summary>
		/// 执行剩余步骤（已完成的步骤跳过）。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="target">目标平台。</param>
		/// <param name="platform">平台定义。</param>
		/// <param name="original">原始设置（仅无重载路径需要还原）。</param>
		/// <param name="restoreSettings">是否在结束时还原设置。</param>
		/// <returns>执行结果。</returns>
		private static EBuildRunResult ExecuteRemaining(BuildState state, BuildTarget target, BuildPlatformDefinition platform,
		                                                BuildProductHelper.BuildOriginalSettings original, bool restoreSettings)
		{
			var originalVersion            = PlayerSettings.bundleVersion;
			var originalAndroidVersionCode = PlayerSettings.Android.bundleVersionCode;
			var originalIosBuildNumber     = PlayerSettings.iOS.buildNumber;
			var buildNumberApplied         = false;
			var isResOnly    = IsScope(state.Request.Scope, BuildRequest.SCOPE_RES_ONLY);
			var isPkgOnly    = IsScope(state.Request.Scope, BuildRequest.SCOPE_PKG_ONLY);
			var isEmptyPkg   = IsScope(state.Request.Scope, BuildRequest.SCOPE_EMPTY_PKG);
			var buildsPlayer = !isResOnly;
			var outputKind   = ResolveOutputKind(state.Request, platform);
			var lockedNumber = state.Request.BuildNumber;
			try
			{
				if (!string.IsNullOrEmpty(state.Request.Version))
					PlayerSettings.bundleVersion = state.Request.Version;

				// 本次范围不适用的步骤标 skipped；Run 与 Resume 共用此处。
				if (isResOnly)
				{
					MarkSkipped(state, BuildStepNames.ChannelSdk);
					MarkSkipped(state, BuildStepNames.Player);
					BuildStateStore.Save(state);
				}

				// 未勾选上传/发布时把对应步骤标 skipped，state.json 里能直观看到「本次不产这一步」。
				if (!state.Request.Upload || !state.Request.Publish)
				{
					if (!state.Request.Upload) MarkSkipped(state, BuildStepNames.Upload);
					if (!state.Request.Publish) MarkSkipped(state, BuildStepNames.Publish);
					BuildStateStore.Save(state);
				}

				if (!RunStep(state, BuildStepNames.ChannelSdk, () => InjectChannelSdk(state)))
					return EBuildRunResult.Failed;

				// AOT 补充元数据步骤：热更步骤会复制这些文件；缺失或比当前代码旧时自动重新生成，避免资源包与主包不一致。
				if (!RunStep(state, BuildStepNames.Aot, () => RunAotStep(target)))
					return EBuildRunResult.Failed;

				if (!RunStep(state, BuildStepNames.Hotfix, () =>
					    BuildProductHelper.CompileAndCopyHotfixInternal() ? null : "热更产物准备失败"))
					return EBuildRunResult.Failed;

				if (!RunStep(state, BuildStepNames.Resource, () => BuildResourceStep(state, platform, isResOnly, isPkgOnly, isEmptyPkg)))
					return EBuildRunResult.Failed;

				// 请求锁定构建号时先写入 PlayerSettings，让下面的快照记录实际参与构建的值。
				if (buildsPlayer && lockedNumber > 0)
				{
					ApplyBuildNumber(target, lockedNumber);
					buildNumberApplied = true;
				}

				// 先快照版本信息：OnPostProcessBuild 会在构建成功后自增 versionCode，
				// manifest 必须记录实际参与构建的值，而不是自增后的值。
				// ResOnly 不出 Player，不记录 appVersion/buildNumber，避免误导。
				if (buildsPlayer)
				{
					state.Artifacts["appVersion"]  = PlayerSettings.bundleVersion;
					state.Artifacts["buildNumber"] = target == BuildTarget.Android
						? PlayerSettings.Android.bundleVersionCode.ToString()
						: target == BuildTarget.iOS ? PlayerSettings.iOS.buildNumber : string.Empty;
				}

				if (!RunStep(state, BuildStepNames.Player, () =>
				    {
					    var catalog = BuildBaseConfig.EnsureBaseConfig();
					    var channel = catalog.FindChannel(state.Request.ChannelId);
					    if (channel == null) return $"构建数据中不存在渠道：{state.Request.ChannelId}";

					    var group = BuildPipeline.GetBuildTargetGroup(target);
					    if (!BuildChannelIdentity.TryApplyChannelIdentity(channel, catalog, group, out var identityError))
						    return identityError;

					    var applicationId = string.IsNullOrEmpty(channel.ApplicationId)
						    ? PlayerSettings.GetApplicationIdentifier(group)
						    : channel.ApplicationId;
					    state.Artifacts["applicationId"]    = applicationId;
					    state.Artifacts["productName"]      = PlayerSettings.productName;
					    state.Artifacts["iconPath"]         = channel.IconPath ?? string.Empty;
					    state.Artifacts["signingProfileId"] = channel.SigningProfileId ?? string.Empty;
					    state.Artifacts["defines"]          = JoinDefines(channel.Defines);
					    BuildStateStore.Save(state);

					    // 生成启动期环境配置（CDN、网关和环境编号）；player 构建完成后删除，避免污染后续编辑器 Play。
					    var environment = catalog.FindEnvironment(state.Request.EnvironmentId);
					    if (environment == null) return $"构建数据中不存在环境：{state.Request.EnvironmentId}";

					    var buildPath = BuildPlayerPath(state.Request, platform, applicationId, outputKind);
					    var originalHttp = PlayerSettings.insecureHttpOption;
					    bool succeeded;
					    string error;
					    try
					    {
						    if (!BuildEnvironmentConfigWriter.TryWrite(environment, platform, out var environmentError)) return environmentError;
						    // 仅本次使用 HTTP 网关的开发包需要明文请求，避免真机在拉取目录时被 Unity 拦截。
						    if (EditorUserBuildSettings.development && originalHttp == InsecureHttpOption.NotAllowed &&
						        new Uri(environment.GatewayRoot.Trim()).Scheme == Uri.UriSchemeHttp)
						        PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;

						    succeeded = BuildProductHelper.BuildPlayerForRequest(target, outputKind, buildPath, out error);
					    }
					    finally
					    {
						    if (PlayerSettings.insecureHttpOption != originalHttp) PlayerSettings.insecureHttpOption = originalHttp;
						    BuildEnvironmentConfigWriter.Delete();
					    }

					    if (succeeded) state.Artifacts["playerPath"] = buildPath;
					    return succeeded ? null : error;
				    }))
					return EBuildRunResult.Failed;

				if (!RunStep(state, BuildStepNames.Manifest, () =>
				    {
					    if (isResOnly)
					    {
						    if (!state.Artifacts.TryGetValue("resourcePath", out var resourcePath) ||
						        string.IsNullOrEmpty(resourcePath))
							    return "缺少资源产物路径，无法写 manifest";
						    BuildManifestWriter.Write(resourcePath, state);
						    return null;
					    }

					    if (!state.Artifacts.TryGetValue("playerPath", out var playerPath) ||
					        string.IsNullOrEmpty(playerPath))
						    return "缺少 Player 产物路径，无法写 manifest";
					    BuildManifestWriter.Write(playerPath, state);
					    return null;
				    }))
					return EBuildRunResult.Failed;

				// 上传/发布在 manifest 之后执行：失败即构建失败，已产出的产物与状态保留，便于排查或手动补救。
				if (state.Request.Upload &&
				    !RunStep(state, BuildStepNames.Upload, () => RunUploadStep(state, platform.PlatformId)))
					return EBuildRunResult.Failed;

				if (state.Request.Publish &&
				    !RunStep(state, BuildStepNames.Publish, () => RunPublishStep(state, platform.PlatformId)))
					return EBuildRunResult.Failed;

				state.MarkSucceeded();
				BuildStateStore.Save(state);
				FuLogger.LogInfo($"构建请求完成：{state.BuildId}");
				return EBuildRunResult.Succeeded;
			}
			finally
			{
				// 无条件回滚渠道 SDK 注入，保证构建结束工程回到「无渠道 SDK」；异常不掩盖构建结果。
				try
				{
					BuildChannelSdk.Rollback(true);
				}
				catch (Exception e)
				{
					FuLogger.LogError($"回滚渠道 SDK 失败（不影响构建结果）：{e.Message}");
				}

				if (restoreSettings) BuildProductHelper.RestoreVariantSettings(original);
				PlayerSettings.bundleVersion = originalVersion;
				if (buildNumberApplied)
				{
					// 抵消 OnPostProcessBuild 自增，保持请求锁定值。
					ApplyBuildNumber(target, lockedNumber);
				}
				else if (buildsPlayer)
				{
					// 默认锁定策略：请求未给 buildNumber 时也抵消 OnPostProcessBuild 自增，
					// 工程与 APK 都沿用构建前值；发版/CI 必须显式给号。
					// 构建在 player 前失败时原值未被改写，这里是防御性还原。
					PlayerSettings.Android.bundleVersionCode = originalAndroidVersionCode;
					PlayerSettings.iOS.buildNumber           = originalIosBuildNumber;
				}
				BuildChannelIdentity.ApplyDefaultIdentity();
				// 身份恢复必须落盘，否则中断/完成后 ProjectSettings.asset 仍残留渠道包名/图标。
				AssetDatabase.SaveAssets();
			}
		}

		/// <summary>
		/// 执行一个步骤：已完成跳过，失败/异常写 state.json。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <param name="name">步骤名称。</param>
		/// <param name="action">步骤实现；成功返回 null，失败返回错误信息。</param>
		/// <returns>是否成功。</returns>
		private static bool RunStep(BuildState state, string name, Func<string> action)
		{
			var step = state.FindStep(name);
			if (step != null && (step.Status == BuildStepStatus.Done || step.Status == BuildStepStatus.Skipped)) return true;

			state.SetStep(name, BuildStepStatus.Running);
			BuildStateStore.Save(state);

			try
			{
				var error = action();
				if (!string.IsNullOrEmpty(error))
				{
					state.MarkFailed(name, error);
					BuildStateStore.Save(state);
					FuLogger.LogError($"构建步骤 {name} 失败：{error}");
					return false;
				}

				state.SetStep(name, BuildStepStatus.Done);
				BuildStateStore.Save(state);
				return true;
			}
			catch (Exception e)
			{
				state.MarkFailed(name, e.Message);
				BuildStateStore.Save(state);
				FuLogger.LogError($"构建步骤 {name} 异常：{e.Message}");
				return false;
			}
		}

		/// <summary>
		/// 清理路径段中的非法字符。
		/// </summary>
		/// <param name="value">原值。</param>
		/// <returns>可安全用作目录名的值。</returns>
		private static string SanitizePathSegment(string value)
		{
			if (string.IsNullOrEmpty(value)) return "_";
			var invalid = Path.GetInvalidFileNameChars();
			var chars   = value.ToCharArray();
			for (var i = 0; i < chars.Length; i++)
			{
				for (var j = 0; j < invalid.Length; j++)
				{
					if (chars[i] != invalid[j]) continue;
					chars[i] = '_';
					break;
				}
			}

			return new string(chars);
		}
	}
}
