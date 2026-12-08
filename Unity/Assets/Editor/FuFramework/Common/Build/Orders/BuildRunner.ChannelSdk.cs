using System.Collections.Generic;
using System.Text;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	public static partial class BuildRunner
	{
		/// <summary>
		/// 渠道 SDK 步骤实现：注入并把包路径 / 哈希 / 目标目录写入 state.Artifacts。
		/// </summary>
		/// <param name="state">构建状态。</param>
		/// <returns>成功返回 null，失败返回错误信息。</returns>
		private static string InjectChannelSdk(BuildState state)
		{
			var catalog = BuildBaseConfig.EnsureBaseConfig();
			var channel = catalog.FindChannel(state.Request.ChannelId);
			if (channel == null) return $"构建数据中不存在渠道：{state.Request.ChannelId}";

			// 旧 state.json（升级前创建、可能已在 player 之后）注入为时已晚：跳过，避免 manifest 记录未进包的 SDK。
			var playerStep = state.FindStep(BuildStepNames.Player);
			if (playerStep != null && playerStep.Status == BuildStepStatus.Done)
			{
				FuLogger.LogWarning("player 已完成，跳过渠道 SDK 注入。");
				return null;
			}

			if (!BuildChannelSdk.TryInject(channel, state.BuildId, out var result, out var error)) return error;

			state.Artifacts["sdkPackages"] = JoinSemicolon(result.ConfiguredPackages);
			state.Artifacts["sdkHashes"]   = JoinSdkHashes(result.ConfiguredPackages, result.Sha256);
			state.Artifacts["sdkTarget"]   = result.TargetAssetDir;
			return null;
		}

		/// <summary>
		/// 用分号连接字符串数组。
		/// </summary>
		/// <param name="values">字符串数组。</param>
		/// <returns>分号串；空数组返回空串。</returns>
		private static string JoinSemicolon(IReadOnlyList<string> values)
		{
			if (values == null || values.Count == 0) return string.Empty;
			var builder = new StringBuilder();
			for (var i = 0; i < values.Count; i++)
			{
				if (i > 0) builder.Append(';');
				builder.Append(values[i]);
			}

			return builder.ToString();
		}

		/// <summary>
		/// 把路径与哈希拼成 `path=sha256;...`。
		/// </summary>
		/// <param name="paths">包路径。</param>
		/// <param name="hashes">SHA256（与路径同序）。</param>
		/// <returns>分号串。</returns>
		private static string JoinSdkHashes(IReadOnlyList<string> paths,
		                                    IReadOnlyList<string> hashes)
		{
			if (paths == null || hashes == null || paths.Count == 0) return string.Empty;
			var count   = paths.Count < hashes.Count ? paths.Count : hashes.Count;
			var builder = new StringBuilder();
			for (var i = 0; i < count; i++)
			{
				if (i > 0) builder.Append(';');
				builder.Append(paths[i]).Append('=').Append(hashes[i]);
			}

			return builder.ToString();
		}
	}
}
