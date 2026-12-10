using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 构建步骤名称常量。
	/// </summary>
	public static class BuildStepNames
	{
		/// <summary>
		/// 准备：校验请求、应用变体设置。
		/// </summary>
		public const string Prepare = "prepare";

		/// <summary>
		/// 注入渠道 SDK（AAR/JAR/Manifest）。
		/// </summary>
		public const string ChannelSdk = "channelSdk";

		/// <summary>
		/// 检查/重新生成 AOT 补充元数据：缺失或比当前代码旧时自动重新生成。
		/// </summary>
		public const string Aot = "aot";

		/// <summary>
		/// 编译热更 DLL 并复制产物。
		/// </summary>
		public const string Hotfix = "hotfix";

		/// <summary>
		/// 构建资源包。
		/// </summary>
		public const string Resource = "resource";

		/// <summary>
		/// 构建 Player。
		/// </summary>
		public const string Player = "player";

		/// <summary>
		/// 写 manifest。
		/// </summary>
		public const string Manifest = "manifest";

		/// <summary>
		/// 上传资源目录（bundle 与清单，不含版本指针（线上版本号））。
		/// </summary>
		public const string Upload = "upload";

		/// <summary>
		/// 发布：上传版本指针（线上版本号，即更新 DefaultPackage.version）。
		/// </summary>
		public const string Publish = "publish";
	}

	/// <summary>
	/// 步骤状态字符串常量（直接写进 state.json，便于人读）。
	/// </summary>
	public static class BuildStepStatus
	{
		/// <summary>
		/// 未开始。
		/// </summary>
		public const string Pending = "pending";

		/// <summary>
		/// 进行中。
		/// </summary>
		public const string Running = "running";

		/// <summary>
		/// 已完成。
		/// </summary>
		public const string Done = "done";

		/// <summary>
		/// 失败。
		/// </summary>
		public const string Failed = "failed";

		/// <summary>
		/// 不适用（本次构建范围不产出该步骤）。
		/// </summary>
		public const string Skipped = "skipped";
	}

	/// <summary>
	/// 单步构建状态。
	/// </summary>
	public sealed class BuildStepState
	{
		/// <summary>
		/// 步骤名称。
		/// </summary>
		[JsonProperty("name")]
		public string Name { get; set; } = string.Empty;

		/// <summary>
		/// 步骤状态（pending / running / done / failed / skipped）。
		/// </summary>
		[JsonProperty("status")]
		public string Status { get; set; } = BuildStepStatus.Pending;

		/// <summary>
		/// 失败信息或备注。
		/// </summary>
		[JsonProperty("message")]
		public string Message { get; set; } = string.Empty;
	}

	/// <summary>
	/// 一次构建的完整状态，写入 Logs/{buildId}/state.json。
	/// </summary>
	public sealed class BuildState
	{
		/// <summary>
		/// 构建编号。
		/// </summary>
		[JsonProperty("buildId")]
		public string BuildId { get; set; } = string.Empty;

		/// <summary>
		/// 构建请求。
		/// </summary>
		[JsonProperty("request")]
		public BuildRequest Request { get; set; }

		/// <summary>
		/// 构建开始时的 git 提交。
		/// </summary>
		[JsonProperty("gitCode")]
		public string GitCode { get; set; } = string.Empty;

		/// <summary>
		/// 整体状态（running / succeeded / failed）。
		/// </summary>
		[JsonProperty("status")]
		public string Status { get; set; } = "running";

		/// <summary>
		/// 当前步骤。
		/// </summary>
		[JsonProperty("currentStep")]
		public string CurrentStep { get; set; } = string.Empty;

		/// <summary>
		/// 各步骤状态。
		/// </summary>
		[JsonProperty("steps")]
		public List<BuildStepState> Steps { get; set; } = new();

		/// <summary>
		/// 产物：playerPath / resourceVersion 等。
		/// </summary>
		[JsonProperty("artifacts")]
		public Dictionary<string, string> Artifacts { get; set; } = new();

		/// <summary>
		/// 最近一次失败原因。
		/// </summary>
		[JsonProperty("lastError")]
		public string LastError { get; set; } = string.Empty;

		/// <summary>
		/// 开始时间。
		/// </summary>
		[JsonProperty("startedAt")]
		public string StartedAt { get; set; } = string.Empty;

		/// <summary>
		/// 结束时间。
		/// </summary>
		[JsonProperty("finishedAt")]
		public string FinishedAt { get; set; } = string.Empty;

		/// <summary>
		/// 按名称查找步骤。
		/// </summary>
		/// <param name="name">步骤名称。</param>
		/// <returns>步骤状态；不存在时返回 null。</returns>
		public BuildStepState FindStep(string name)
		{
			for (var i = 0; i < Steps.Count; i++)
			{
				if (Steps[i].Name == name) return Steps[i];
			}

			return null;
		}

		/// <summary>
		/// 按名称设置步骤状态。
		/// </summary>
		/// <param name="name">步骤名称。</param>
		/// <param name="status">状态。</param>
		/// <param name="message">备注或失败原因。</param>
		public void SetStep(string name, string status, string message = "")
		{
			var step = FindStep(name);
			if (step == null)
			{
				step = new BuildStepState { Name = name };
				Steps.Add(step);
			}

			step.Status  = status;
			step.Message = message;
			CurrentStep  = name;
		}

		/// <summary>
		/// 把整体状态标记为失败，并记录最近错误。
		/// </summary>
		/// <param name="stepName">失败步骤。</param>
		/// <param name="error">错误信息。</param>
		public void MarkFailed(string stepName, string error)
		{
			SetStep(stepName, BuildStepStatus.Failed, error);
			Status     = "failed";
			LastError  = error;
			FinishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
		}

		/// <summary>
		/// 把整体状态标记为成功。
		/// </summary>
		public void MarkSucceeded()
		{
			Status     = "succeeded";
			FinishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
		}
	}
}
