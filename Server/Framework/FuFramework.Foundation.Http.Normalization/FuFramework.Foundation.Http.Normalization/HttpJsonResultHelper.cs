using System;
using System.Text.Json;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Http.Normalization;

/// <summary>
/// 将 HTTP 响应和其中嵌套的 JSON 文本解码成业务对象。
/// </summary>
public static class HttpJsonResultHelper
{
	/// <summary>
	/// 只有外层成功且内层数据可用时才报告成功。
	/// </summary>
	/// <param name="jsonResult">包含响应码与数据文本的完整响应。</param>
	/// <returns>保留服务端错误码或解码后的业务数据。</returns>
	public static HttpJsonResultData<T> ToHttpJsonResultData<T>(this string jsonResult) where T : class, new()
	{
		var result = new HttpJsonResultData<T>();
		if (string.IsNullOrEmpty(jsonResult)) return result;

		try
		{
			var response = JsonSerializer.Deserialize<HttpJsonResult>(jsonResult);
			if (response == null) return result;

			result.Code = response.Code;
			if (response.Code != 0) return result;

			result.Data = string.IsNullOrEmpty(response.Data) ? new T() : JsonSerializer.Deserialize<T>(response.Data);
			result.IsSuccess = result.Data != null;
		}
		catch (Exception error) when (error is JsonException or NotSupportedException)
		{
			return result;
		}

		return result;
	}
}
