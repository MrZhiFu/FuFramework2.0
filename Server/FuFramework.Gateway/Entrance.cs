using System.Globalization;
using System.Text.Json;

namespace FuFramework.Gateway;

/// <summary>
/// 外部 HTTP 仅支持目录、登录、建角、选角列表和入场票据。管理入口绝不走透明代理。
/// </summary>
internal sealed class Entrance(DirectoryState directory, Credentials credentials)
{
	/// <summary>
	/// 登录、建角和换票都必须检查区服当前是否开放。
	/// </summary>
	/// <param name="id">区服编号。</param>
	/// <returns>当前允许进入的区服。</returns>
	private Zone ZoneFor(int id)
	{
		if (!directory.Current.Active.TryGetValue(id, out var zone))
			throw new BadHttpRequestException("区服不可用", 503);
		return zone;
	}

	/// <summary>
	/// 只向客户端公开网关接入地址。
	/// </summary>
	/// <param name="context">访客请求和目标响应。</param>
	/// <param name="token">请求取消信号。</param>
	/// <returns>公开列表发送完成。</returns>
	internal async ValueTask DirectoryAsync(HttpContext context, CancellationToken token)
	{
		var reply = directory.Current.PublicDirectory();
		await context.Response.WriteAsJsonAsync(reply, GatewayJson.Default.DirectoryReply, null, token);
	}

	/// <summary>
	/// 为每次入场和重连重新核对 Game 的角色归属。
	/// </summary>
	/// <param name="context">票据请求和目标响应。</param>
	/// <param name="token">请求取消信号。</param>
	/// <returns>签发完成或失败。</returns>
	internal async ValueTask TicketAsync(HttpContext context, CancellationToken token)
	{
		var ticket = await JsonSerializer.DeserializeAsync(context.Request.Body, GatewayJson.Default.TicketRequest, token);
		if (ticket == null || !long.TryParse(ticket.RoleId, NumberStyles.None, CultureInfo.InvariantCulture, out var role) || role <= 0)
			throw new BadHttpRequestException("角色无效");
		var zone = ZoneFor(ticket.ZoneId);
		var account = credentials.Account(zone, ticket.AccessToken);
		var body = Wire.Envelope(Limits.LIST, 1, Wire.Identity(account));
		var roles = await directory.RequestAsync(zone, Limits.LIST_ENDPOINT, body, Limits.LIST, token);
		if (!Wire.Owns(roles, role)) throw new BadHttpRequestException("角色不属于此账号", 403);

		var cfg = directory.Current.Config;
		var result = new TicketReply(credentials.Ticket(zone, role), cfg.SocketUrl, cfg.WsUrl);
		await context.Response.WriteAsJsonAsync(result, GatewayJson.Default.TicketReply, null, token);
	}

	/// <summary>
	/// 认证与业务响应沿用原 Protobuf 协议，访问凭证只在网关消费。
	/// </summary>
	/// <param name="context">玩家业务请求及响应。</param>
	/// <param name="token">请求取消信号。</param>
	/// <returns>转发并回写完成。</returns>
	internal async ValueTask PlayerAsync(HttpContext context, CancellationToken token)
	{
		var request = context.Request;
		var endpoint = request.RouteValues["action"] as string;
		var message = endpoint switch
		{
			Limits.LOGIN_ENDPOINT  => Limits.LOGIN,
			Limits.CREATE_ENDPOINT => Limits.CREATE,
			Limits.LIST_ENDPOINT   => Limits.LIST,
			_                      => throw new BadHttpRequestException("无此接口", 404)
		};
		if (!int.TryParse(request.RouteValues["id"] as string, out var id))
			throw new BadHttpRequestException("区服编号无效");
		var zone = ZoneFor(id);
		using var input = new MemoryStream();
		await request.Body.CopyToAsync(input, token);
		var envelope = input.ToArray();
		if (Wire.Number(envelope, 1) != message) throw new InvalidDataException();
		var sequence = checked((int)Wire.Number(envelope, 2));
		var data = Wire.Bytes(envelope, 3);
		if (message != Limits.LOGIN)
		{
			var account = credentials.Account(zone, Wire.Credential(data));
			if (account != Wire.Number(data, 1)) throw new BadHttpRequestException("账号不匹配", 403);
			data = Wire.Identity(account, message == Limits.CREATE ? Wire.Bytes(data, 2) : null);
		}

		var payload = Wire.Envelope(message, sequence, data);
		var result = await directory.RequestAsync(zone, endpoint!, payload, message, token);
		if (message == Limits.LOGIN && Wire.Number(result, Limits.ERROR_TAG) == 0 && Wire.Number(result, 1) == 0)
		{
			var account = Wire.Number(result, 3);
			if (account <= 0) throw new InvalidDataException();
			result = Wire.Attach(result, credentials.Login(zone, account));
		}

		var response = Wire.Envelope(message + 1, sequence, result);
		context.Response.ContentType = Limits.PROTO_TYPE;
		context.Response.ContentLength = response.Length;
		await context.Response.Body.WriteAsync(response, token);
	}
}
