using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using FuFramework.Gateway;
using Microsoft.AspNetCore.Connections;

var builder = WebApplication.CreateBuilder(args);
var cfg = Environment.GetEnvironmentVariable("FU_GATEWAY_CONFIG") ?? "gateway.json";
var address = Environment.GetEnvironmentVariable("FU_GATEWAY_TCP") ?? "127.0.0.1:29150";
var urls = builder.Configuration["urls"] ?? "http://127.0.0.1:28100";
var admin = Environment.GetEnvironmentVariable("FU_GAME_ADMIN_TOKEN");
var origins = Environment.GetEnvironmentVariable("FU_GATEWAY_ORIGINS");
using var http = new HttpClient(new SocketsHttpHandler
{
	UseCookies        = false,
	UseProxy          = false,
	AllowAutoRedirect = false
})
{
	Timeout                        = TimeSpan.FromSeconds(Limits.AUTH_SECONDS),
	MaxResponseContentBufferSize   = Limits.BODY_LIMIT
};

var directory = new DirectoryState(cfg, http);
var credentials = new Credentials();
var entry = new Entrance(directory, credentials);
var relay = new Relay(directory, credentials);
var stopping = CancellationToken.None;
builder.WebHost.ConfigureKestrel(options =>
{
	options.Limits.MaxRequestBodySize               = Limits.REQUEST_LIMIT;
	options.Limits.MaxConcurrentConnections         = Limits.MAX_CONNECTIONS;
	options.Limits.MaxConcurrentUpgradedConnections = Limits.MAX_CONNECTIONS;
	options.AddServerHeader                         = false;
	foreach (var url in urls.Split(';', StringSplitOptions.RemoveEmptyEntries))
	{
		var uri = new Uri(url);
		if (uri.Scheme != "http" && uri.Scheme != "https") throw new InvalidDataException("HTTP 入口地址无效。");
		var host = uri.Host == "localhost" ? IPAddress.Loopback : IPAddress.Parse(uri.DnsSafeHost);
		options.Listen(host, uri.Port, listen =>
		{
			if (uri.Scheme == "https") listen.UseHttps();
		});
	}
	options.Listen(IPEndPoint.Parse(address), listen =>
	{
		listen.Use((ConnectionDelegate _) => async connection =>
		{
			var incoming = connection.Transport.Input.AsStream(true);
			var outgoing = connection.Transport.Output.AsStream(true);
			await relay.AcceptAsync(new Transport(incoming, outgoing, null), connection.ConnectionClosed, stopping);
		});
	});
});

builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
	options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, int>(static _ =>
		RateLimitPartition.GetFixedWindowLimiter(0, static _ => new FixedWindowRateLimiterOptions
		{
			PermitLimit = Limits.HTTP_PER_SECOND,
			Window      = TimeSpan.FromSeconds(1)
		}));
});
if (!string.IsNullOrWhiteSpace(origins))
{
	builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
		policy.WithOrigins(origins.Split(';', StringSplitOptions.RemoveEmptyEntries))
			.WithMethods("GET", "POST").WithHeaders("Content-Type")));
}

var app = builder.Build();
stopping = app.Lifetime.ApplicationStopping;
app.UseRateLimiter();
if (!string.IsNullOrWhiteSpace(origins)) app.UseCors();
app.UseWebSockets();
app.Use(async (context, next) =>
{
	context.Response.Headers.CacheControl = "no-store";
	try
	{
		await next(context);
	}
	catch (Exception e) when (!context.Response.HasStarted)
	{
		context.Response.StatusCode = e switch
		{
			BadHttpRequestException bad => bad.StatusCode,
			InvalidDataException or JsonException or OverflowException => StatusCodes.Status400BadRequest,
			OperationCanceledException => StatusCodes.Status504GatewayTimeout,
			HttpRequestException or IOException => StatusCodes.Status502BadGateway,
			_ => StatusCodes.Status500InternalServerError
		};
		if (context.Response.StatusCode == StatusCodes.Status500InternalServerError)
			app.Logger.LogError("网关请求异常，类型 {Type}", e.GetType().Name);
	}
});
app.MapGet("/health", static async (HttpContext context) =>
{
	await context.Response.WriteAsync("ok", context.RequestAborted);
});
app.MapGet("/metrics", async (HttpContext context) =>
{
	if (string.IsNullOrEmpty(admin) || !string.Equals(context.Request.Headers["X-Fu-Admin"], admin, StringComparison.Ordinal))
	{
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
		return;
	}
	await context.Response.WriteAsync(relay.Metrics(), context.RequestAborted);
});
app.MapGet("/directory", async (HttpContext context) =>
{
	await entry.DirectoryAsync(context, context.RequestAborted);
});
var clientRoot = Environment.GetEnvironmentVariable("FU_CLIENT_ROOT");
app.MapGet("/zones/{id:int}/config", async (HttpContext context) =>
{
	if (string.IsNullOrEmpty(clientRoot) || !int.TryParse(context.Request.RouteValues["id"] as string, out var id) ||
	    !directory.Current.Active.TryGetValue(id, out var zone) || zone.ClientConfig == null)
		throw new BadHttpRequestException("无此区服配置", 404);
	context.Response.ContentType = "application/json";
	context.Response.Headers.CacheControl = "no-store";
	await context.Response.SendFileAsync(Path.Combine(clientRoot, zone.ClientConfig + ".json"), context.RequestAborted);
});
app.MapPost("/ticket", async (HttpContext context) =>
{
	await entry.TicketAsync(context, context.RequestAborted);
});
app.MapPost("/zones/{id:int}/game/api/{action}", async (HttpContext context) =>
{
	await entry.PlayerAsync(context, context.RequestAborted);
});
app.MapGet("/ws", async (HttpContext context) =>
{
	if (!context.WebSockets.IsWebSocketRequest)
	{
		context.Response.StatusCode = StatusCodes.Status400BadRequest;
		return;
	}
	using var socket = await context.WebSockets.AcceptWebSocketAsync();
	await relay.AcceptAsync(new Transport(null, null, socket), context.RequestAborted, stopping);
});

await app.StartAsync();
var poll = directory.PollAsync(credentials, app.Logger, stopping);
if (Console.IsInputRedirected && Environment.GetEnvironmentVariable("FU_GATEWAY_SUPERVISED") == "1")
{
	// 只监听托管脚本的专用输入管道，脚本异常退出时也要释放所有玩家连接和监听端口。
	var lifetime = app.Lifetime;
	new Thread(() =>
	{
		try
		{
			while (Console.ReadLine() is { } input && input != "stop") { }
		}
		catch (IOException)
		{
			// 管道断开与收到停服指令等价。
		}
		lifetime.StopApplication();
	}) { IsBackground = true }.Start();
}
await app.WaitForShutdownAsync();
await poll;
await app.DisposeAsync();
