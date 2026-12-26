// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http;

/// <summary>
/// 测试
/// http://localhost:20001/game/api/test
/// </summary>
[HttpMessageMapping(typeof(TestHttpHandler))]
[HttpMessageResponse(typeof(HttpTestResponse))]
[Description("测试通讯接口。没有实际用途")]
public sealed class TestHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// 返回固定问候语，供调用方确认 HTTP 通信正常。
	/// </summary>
	/// <param name="ip">请求来源地址，此接口不使用。</param>
	/// <param name="url">请求路径，此接口不使用。</param>
	/// <param name="parameters">请求参数，此接口不使用。</param>
	/// <returns>包含固定文本 hello 的 JSON 成功响应。</returns>
	public override Task<string> Action(string ip, string url, Dictionary<string, object> parameters)
	{
		var response = new HttpTestResponse
		{
			Message = "hello",
		};
		return Task.FromResult(HttpJsonResult.SuccessString(response));
	}
}

/// <summary>
/// 通信测试接口的响应内容。
/// </summary>
public sealed class HttpTestResponse : HttpMessageResponseBase
{
	/// <summary>
	/// 供调用方核对的固定文本。
	/// </summary>
	[Description("返回信息")]
	public string Message { get; set; }
}
