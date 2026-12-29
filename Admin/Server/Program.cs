using System.Text.Json;
using System.Text.Json.Nodes;
using FuFramework.Admin;

var initialize = args is ["--initialize"];
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
	Args = initialize ? [] : args, ContentRootPath = AppContext.BaseDirectory, WebRootPath = "wwwroot"
});
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:28200");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = Limits.REQUEST_LIMIT);
var app = builder.Build();
var config = new Configuration(initialize, builder.Configuration["urls"]);
using var registry = new Registry(config);
var deployment = new Deployment(config, registry);
using var api = new AdminApi(config, registry, deployment, new Audit(config.Root), app.Lifetime.ApplicationStopping);

app.Use(async (context, next) =>
{
	context.Response.Headers.CacheControl = "no-store";
	context.Response.Headers.XContentTypeOptions = "nosniff";
	context.Response.Headers.XFrameOptions = "DENY";
	context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
	// 登录页和接口使用相同的传输限制，避免用户在明文页面输入密码。
	var request = context.Request;
	if (request.Path != "/health" && !request.IsHttps && (config.Production || !AdminSessions.Loopback(request)))
	{
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
		context.Response.ContentType = "application/json; charset=utf-8";
		var denied = new JsonObject { ["error"] = "请使用 HTTPS 或本机开发入口。" };
		await context.Response.WriteAsync(denied.ToJsonString(), context.RequestAborted);
		return;
	}
	await next(context);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.Run(async context =>
{
	var token = context.RequestAborted;
	JsonNode data;
	try
	{
		data = await api.HandleAsync(context.Request, token);
	}
	catch (OperationCanceledException) when (token.IsCancellationRequested)
	{
		return;
	}
	catch (Exception error)
	{
		var (status, message) = error switch
		{
			ApiError known => (known.Status, known.Message),
			BadHttpRequestException request => (request.StatusCode, "请求无效或过大。"),
			JsonException or InvalidOperationException or FormatException or ArgumentException => (400, "请检查字段类型或 JSON 格式。"),
			OperationCanceledException => (503, "管理服务正在关闭。"),
			_ => (500, "服务内部错误，请检查管理服务配置及日志。")
		};
		if (status == 500) app.Logger.LogError("管理服务内部错误，类型 {ErrorType}", error.GetType().Name);
		context.Response.StatusCode = status;
		data = new JsonObject { ["error"] = message };
	}
	context.Response.ContentType = "application/json; charset=utf-8";
	await context.Response.WriteAsync(data.ToJsonString(), token);
});

if (Environment.GetEnvironmentVariable("FU_ADMIN_SUPERVISED") == "1" && Console.IsInputRedirected)
{
	new Thread(() =>
	{
		try
		{
			while (Console.ReadLine() is { } line && line != "stop") { }
		}
		catch (IOException)
		{
			// 父进程退出。
		}
		app.Lifetime.StopApplication();
	}) { IsBackground = true }.Start();
}

if (config.SetupUrl != null)
	app.Logger.LogInformation("请在私有状态目录中打开 {File} 中的首次设置链接，有效期 {Minutes} 分钟。", Limits.SETUP_FILE, Limits.SETUP_MINUTES);
await deployment.RecoverAsync(app.Lifetime.ApplicationStopping);
await app.RunAsync();
