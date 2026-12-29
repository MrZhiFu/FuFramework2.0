// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http;

/// <summary>
/// 热更新
/// http://localhost:20001/game/api/Reload?version=1.0.0
/// </summary>
[HttpMessageMapping(typeof(ReloadHttpHandler))]
[Description("热更新")]
public sealed class ReloadHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// 配置快照只换表，代码热更只换模块。返回实际生效的版本。
	/// </summary>
	/// <param name="ip">请求来源地址。</param>
	/// <param name="url">热更请求路径。</param>
	/// <param name="parameters">包含目标版本名的请求参数。</param>
	/// <returns>包含实际生效版本或失败原因的响应。</returns>
	public override async Task<string> Action(string ip, string url, Dictionary<string, object> parameters)
	{
		if (parameters.TryGetValue("config", out var snapshot))
		{
			var id = snapshot?.ToString();
			if (parameters.ContainsKey("version") || string.IsNullOrEmpty(id)) return HttpJsonResult.ParamErrorString();
			await ConfigComponent.Instance.LoadConfigAsync(ConfigComponent.DataDirectory(id),
				GlobalSettings.CurrentSetting.ShutdownToken, reload: true);
			return HttpJsonResult.SuccessString(id);
		}
		if (!parameters.TryGetValue("version", out var version) || version == null)
		{
			return HttpJsonResult.ParamErrorString();
		}
		var directory = version.ToString();
		if (string.IsNullOrWhiteSpace(directory) || directory is "." or ".." ||
			directory.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || directory.Contains('\\'))
		{
			return HttpJsonResult.ParamErrorString();
		}

		var loaded = await HotfixManager.LoadHotfixModule(null, directory);
		return loaded
			? HttpJsonResult.SuccessString(HotfixManager.CurrentVersion)
			: HttpJsonResult.FailString($"热更失败，当前版本 {HotfixManager.CurrentVersion}");
	}
}
