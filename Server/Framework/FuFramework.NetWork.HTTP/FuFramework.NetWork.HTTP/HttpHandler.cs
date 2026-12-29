using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Http.Normalization;
using FuFramework.Foundation.Json;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;
using FuFramework.ProtoBuf.Net;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;
using Microsoft.AspNetCore.Http;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.HTTP;

/// <summary>
/// HTTP处理器，用于处理HTTP请求
/// </summary>
public static class HttpHandler
{
	/// <summary>
	/// 普通接口和框架错误统一使用 UTF-8 JSON。
	/// </summary>
	private const string JSON_CONTENT_TYPE = "application/json; charset=utf-8";

	/// <summary>
	/// 客户端二进制信封对应的请求及响应媒体类型。
	/// </summary>
	internal const string PROTOBUF_CONTENT_TYPE = "application/x-protobuf";

	/// <summary>
	/// 宿主进程提供游戏服管理令牌的环境变量名。
	/// </summary>
	private const string ADMIN_TOKEN_VARIABLE = "FU_GAME_ADMIN_TOKEN";

	/// <summary>
	/// 内部管理服务调用游戏服时传递令牌的请求头名。
	/// </summary>
	private const string ADMIN_TOKEN_HEADER = "X-Fu-Admin";

	/// <summary>
	/// 处理HTTP请求
	/// </summary>
	/// <param name="context">HTTP上下文</param>
	/// <param name="baseHandler">基础HTTP处理器工厂方法</param>
	/// <param name="aopHandlerTypes">AOP处理器列表，可选</param>
	/// <returns>接口处理及响应内容全部写出时完成。</returns>
	public static async Task HandleRequest(HttpContext context, Func<string, BaseHttpHandler> baseHandler, List<IHttpAopHandler> aopHandlerTypes = null)
	{
		var ip = context.Connection.RemoteIpAddress?.ToString();
		var url = context.Request.PathBase + context.Request.Path;
		var command = context.Request.Path.ToString().Substring(GlobalSettings.CurrentSetting.HttpUrl.Length);
		var logHeader = $"[HTTPServer] 请求编号[{context.TraceIdentifier}]，来源[{ip}]，路径[{url}]";
		context.Response.ContentType = JSON_CONTENT_TYPE;
		var token = context.RequestAborted;
		try
		{
			var candidate = baseHandler(command);
			if (!await CheckAccessAsync(context, candidate, token)) return;

			var parameters = new Dictionary<string, object>();
			foreach (var item in context.Request.Query)
				parameters.Add(item.Key, item.Value.ToString());

			var isProtoBuf = string.Equals(context.Request.ContentType, PROTOBUF_CONTENT_TYPE, StringComparison.OrdinalIgnoreCase);
			MessageObject message = null;
			if (isProtoBuf)
				message = await ReadProtoBufAsync(context.Request, token);
			else if (!await ReadJsonAsync(context, parameters, token))
				return;

			var handler = ResolveHandler(context, command, candidate, aopHandlerTypes, parameters, out var error);
			if (handler == null)
			{
				if (error != null) await context.Response.WriteAsync(error, token);
				return;
			}

			var stopwatch = Stopwatch.StartNew();
			if (isProtoBuf)
			{
				var response = await handler.Action(ip, url, parameters, message);
				await WriteProtoBufAsync(context.Response, response, message.UniqueId, token);
			}
			else
			{
				var text = await InvokeJsonAsync(handler, ip, url, parameters, token);
				await context.Response.WriteAsync(text, token);
			}
			LogHelper.Debug($"{logHeader}，执行时间 {stopwatch.ElapsedMilliseconds} 毫秒");
		}
		catch (Exception exception)
		{
			LogHelper.Error($"{logHeader}，处理失败 {exception.GetType().Name}");
			if (context.Response.HasStarted || token.IsCancellationRequested) throw;
			context.Response.ContentLength = null;
			context.Response.ContentType = JSON_CONTENT_TYPE;
			await context.Response.WriteAsync(HttpJsonResult.ServerErrorString(), token);
		}
	}

	/// <summary>
	/// 读取请求体前按实际路由检查管理权限。未知命令保留原有的未找到响应。
	/// </summary>
	/// <param name="context">处理本次请求的上下文。</param>
	/// <param name="handler">按命令匹配的处理器，未找到时为空。</param>
	/// <param name="token">连接断开后停止写入拒绝响应。</param>
	/// <returns>允许继续派发时返回真，否则已写入禁止访问响应。</returns>
	private static async ValueTask<bool> CheckAccessAsync(HttpContext context, BaseHttpHandler handler, CancellationToken token)
	{
		if (handler == null || handler is ProtoBufHttpHandler || CanManage(context, handler)) return true;
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
		await context.Response.WriteAsync(HttpJsonResult.ErrorString(StatusCodes.Status403Forbidden, "禁止管理访问"), token);
		return false;
	}

	/// <summary>
	/// 旧单服开发只允许本机非浏览器调用，配置令牌后连回环请求也必须验证。
	/// </summary>
	/// <param name="context">Kestrel 的实际连接与请求头。</param>
	/// <param name="handler">已解析的管理处理器。</param>
	/// <returns>是否允许执行管理操作。</returns>
	private static bool CanManage(HttpContext context, BaseHttpHandler handler)
	{
		var secret = Environment.GetEnvironmentVariable(ADMIN_TOKEN_VARIABLE);
		if (secret == null)
		{
			var address = context.Connection.RemoteIpAddress;
			return address != null && IPAddress.IsLoopback(address) && !context.Request.Headers.ContainsKey("Origin");
		}
		if (string.IsNullOrWhiteSpace(secret) || handler.IsLocalOnly ||
		    !context.Request.Headers.TryGetValue(ADMIN_TOKEN_HEADER, out var value) || value.Count != 1)
			return false;

		return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(value[0]));
	}

	/// <summary>
	/// 先检查服务状态与请求拦截器，再校验本次经过访问检查的同一处理器。
	/// </summary>
	/// <param name="context">当前 HTTP 请求。</param>
	/// <param name="command">移除公共路径后的命令。</param>
	/// <param name="handler">已检查的处理器实例。</param>
	/// <param name="interceptors">在业务处理之前运行的可选拦截器。</param>
	/// <param name="parameters">已合并的业务参数。</param>
	/// <param name="error">需要返回的错误信息，拦截器已处理时为空。</param>
	/// <returns>匹配且通过校验的处理器，不能继续时返回空。</returns>
	private static BaseHttpHandler ResolveHandler(HttpContext context, string command, BaseHttpHandler handler,
		List<IHttpAopHandler> interceptors, Dictionary<string, object> parameters, out string error)
	{
		error = null;
		if (command.IsNullOrEmptyOrWhiteSpace())
		{
			error = HttpJsonResult.ErrorString(11, "undefined command");
			return null;
		}
		if (!GlobalSettings.IsAppRunning)
		{
			error = HttpJsonResult.ErrorString(15, "服务器状态错误[正在起/关服]");
			return null;
		}
		if (interceptors != null)
		{
			var ip = context.Connection.RemoteIpAddress?.ToString();
			var url = context.Request.PathBase + context.Request.Path;
			foreach (var interceptor in interceptors)
			{
				if (!interceptor.Run(context, ip, url, parameters)) return null;
			}
		}
		if (handler == null)
		{
			error = HttpJsonResult.NotFoundString();
			return null;
		}
		return handler.CheckSign(parameters, out error) ? handler : null;
	}

	/// <summary>
	/// 从信封恢复协议对象，保留请求编号以便给同一请求回包。
	/// </summary>
	/// <param name="request">包含协议字节的请求。</param>
	/// <param name="token">请求中断时停止读取。</param>
	/// <returns>已设置协议号和请求号的业务消息。</returns>
	private static async ValueTask<MessageObject> ReadProtoBufAsync(HttpRequest request, CancellationToken token)
	{
		using var stream = new MemoryStream();
		await request.Body.CopyToAsync(stream, token);
		var envelope = ProtoBufSerializerHelper.Deserialize<MessageHttpObject>(stream.ToArray());
		var type = MessageProtoHelper.GetMessageTypeById(envelope.Id);
		var message = (MessageObject)ProtoBufSerializerHelper.Deserialize(envelope.Body ?? Array.Empty<byte>(), type);
		message.SetMessageId(envelope.Id);
		message.SetUniqueId(envelope.UniqueId);
		return message;
	}

	/// <summary>
	/// 业务错误与成功响应都按二进制信封写回，只有处理器未产生响应时才写框架错误。
	/// </summary>
	/// <param name="response">当前响应。</param>
	/// <param name="message">业务处理器返回的协议对象。</param>
	/// <param name="uniqueId">原请求编号。</param>
	/// <param name="token">请求中断时停止发送。</param>
	/// <returns>响应字节写入完成时返回。</returns>
	private static async ValueTask WriteProtoBufAsync(HttpResponse response, MessageObject message, int uniqueId, CancellationToken token)
	{
		if (message == null)
		{
			await response.WriteAsync(HttpJsonResult.ServerErrorString(), token);
			return;
		}

		var bytes = ProtoBufSerializerHelper.Serialize(new MessageHttpObject
		{
			Id       = MessageProtoHelper.GetMessageIdByType(message),
			UniqueId = uniqueId,
			Body     = ProtoBufSerializerHelper.Serialize(message)
		});
		response.ContentType = PROTOBUF_CONTENT_TYPE;
		response.ContentLength = bytes.Length;
		await response.BodyWriter.WriteAsync(bytes, token);
	}

	/// <summary>
	/// 合并地址参数与 JSON 请求体，拒绝重复字段和不支持的格式。
	/// </summary>
	/// <param name="context">接收请求体并在错误时写出说明的上下文。</param>
	/// <param name="parameters">已经包含地址参数的集合。</param>
	/// <param name="token">请求中断时停止读写。</param>
	/// <returns>可继续派发时返回真，否则已写入错误响应。</returns>
	private static async ValueTask<bool> ReadJsonAsync(HttpContext context, Dictionary<string, object> parameters, CancellationToken token)
	{
		if (!context.Request.HasJsonContentType())
		{
			await context.Response.WriteAsync(HttpJsonResult.ErrorString(13, "缺少或不支持的请求内容类型"), token);
			return false;
		}

		using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
		var fields = JsonHelper.Deserialize<Dictionary<string, object>>(await reader.ReadToEndAsync(token));
		foreach (var field in fields)
		{
			if (parameters.TryAdd(field.Key, field.Value)) continue;
			await context.Response.WriteAsync(HttpJsonResult.ErrorString(13, "参数重复了:" + field.Key), token);
			return false;
		}
		return true;
	}

	/// <summary>
	/// 有请求类型的接口先校验字段，其他接口沿用字典参数。
	/// </summary>
	/// <param name="handler">当前接口处理器。</param>
	/// <param name="ip">请求来源地址。</param>
	/// <param name="url">当前接口路径。</param>
	/// <param name="parameters">已合并的参数。</param>
	/// <param name="token">请求中断时不再派发。</param>
	/// <returns>业务响应或首条校验错误的 JSON 文本。</returns>
	private static async ValueTask<string> InvokeJsonAsync(BaseHttpHandler handler, string ip, string url, Dictionary<string, object> parameters, CancellationToken token)
	{
		token.ThrowIfCancellationRequested();
		if (handler.RequestType == null) return await handler.Action(ip, url, parameters);

		var request = (HttpMessageRequestBase)JsonHelper.Deserialize(JsonHelper.Serialize(parameters), handler.RequestType);
		var errors = new List<ValidationResult>();
		if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
			return HttpJsonResult.ErrorString(400, errors.Count == 0 ? "参数校验失败" : errors[0].ErrorMessage);

		return await handler.HandleJsonAsync(ip, url, request, token);
	}
}
