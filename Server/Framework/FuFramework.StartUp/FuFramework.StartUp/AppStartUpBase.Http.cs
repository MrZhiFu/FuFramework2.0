using System;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.HTTP;
using FuFramework.SuperSocket.Server;
using FuFramework.SuperSocket.Server.Abstractions;
using FuFramework.Utility;
using FuFramework.Utility.Setting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;

// ReSharper disable once CheckNamespace
namespace FuFramework.StartUp;

/// <summary>
/// HTTP 接入与开发环境接口说明。
/// </summary>
public abstract partial class AppStartUpBase
{
	/// <summary>
	/// 启动 HTTP 宿主，绑定失败时将异常传回启动入口。
	/// </summary>
	/// <param name="baseHandler">HTTP处理器列表,用于处理不同的HTTP请求</param>
	/// <param name="httpFactory">HTTP处理器工厂,根据命令标识符创建对应的处理器实例</param>
	/// <param name="aopHandlerTypes">AOP处理器列表,用于在HTTP请求处理前后执行额外的逻辑</param>
	/// <param name="minimumLevelLogLevel">日志记录的最小级别,用于控制日志输出</param>
	/// <exception cref="T:System.ArgumentException">当HTTP URL格式不正确时抛出</exception>
	/// <exception cref="T:System.NotImplementedException">当启用HTTPS但未实现时抛出</exception>
	/// <returns>HTTP 监听就绪时完成，绑定失败时传递异常。</returns>
	private async Task StartHttpServer(List<BaseHttpHandler> baseHandler, Func<string, BaseHttpHandler> httpFactory, List<IHttpAopHandler> aopHandlerTypes = null, LogLevel minimumLevelLogLevel = LogLevel.Debug)
	{
		if (!Setting.HttpUrl.StartsWith('/'))
		{
			throw new ArgumentException("Http 地址必须以/开头", "HttpUrl");
		}
		if (!Setting.HttpUrl.EndsWith('/'))
		{
			throw new ArgumentException("Http 地址必须以/结尾", "HttpUrl");
		}
		LogHelper.InfoConsole("启动 [HTTP] 服务器...");
		if (Setting.HttpPort <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(Setting.HttpPort), "HTTP 端口必须大于零");
		}

		var builder = WebApplication.CreateBuilder();
		var showDocs = Setting.HttpIsDevelopment || EnvironmentHelper.IsDevelopment();
		var info = GetOpenApiInfo();
		if (showDocs) ConfigureSwagger(builder.Services, info, baseHandler);

		var host = builder.WebHost.UseKestrel(options =>
		{
			options.Listen(IPAddress.Parse(Setting.OuterIp), Setting.HttpPort);
			if (Setting.HttpsPort > 0)
			{
				throw new NotImplementedException("HTTPS 未实现,请取消HTTPS端口配置");
			}
		});
#if FU_OPENTELEMETRY
		if (Setting.IsOpenTelemetry)
		{
			host.ConfigureServices(services => ConfigureTelemetry(services, isHttp: true));
		}
#endif

		host.ConfigureLogging(logging => ConfigureLogging(logging, minimumLevelLogLevel));
		var app = m_httpServer = builder.Build();
		if (showDocs) EnableSwagger(app, info);
		app.UseExceptionHandler(ExceptionHandler);
		MapHttpRoutes(app, baseHandler, httpFactory, aopHandlerTypes, showDocs);
		await app.StartAsync();
		LogHelper.InfoConsole($"启动 [HTTP] 服务器启动完成 - 端口: {Setting.HttpPort}");
	}

	/// <summary>
	/// 使用游戏接口的实际属性名称和请求、响应类型生成开发环境文档。
	/// </summary>
	/// <param name="services">HTTP 宿主的服务注册表。</param>
	/// <param name="info">文档标题和版本信息。</param>
	/// <param name="handlers">用于推断请求和响应类型的业务处理器。</param>
	private static void ConfigureSwagger(IServiceCollection services, OpenApiInfo info, List<BaseHttpHandler> handlers)
	{
		services.AddEndpointsApiExplorer();
		services.AddSwaggerGen(options =>
		{
			options.SwaggerDoc(info.Version, info);
			options.SchemaFilter<PreservePropertyCasingSchemaFilter>();
			options.OperationFilter<SwaggerOperationFilter>(handlers);
			options.CustomSchemaIds(type => type.Name);
		});
	}

	/// <summary>
	/// 在开发环境启用接口说明页面并列出可访问的本地地址。
	/// </summary>
	/// <param name="app">接收文档请求的 HTTP 应用。</param>
	/// <param name="info">生成文档时使用的标题和版本。</param>
	private void EnableSwagger(WebApplication app, OpenApiInfo info)
	{
		app.UseSwagger();
		app.UseSwaggerUI(options =>
		{
			options.SwaggerEndpoint($"/swagger/{info.Version}/swagger.json", info.Title);
			options.RoutePrefix = "swagger";
		});
		foreach (var localIp in NetHelper.GetLocalIpList())
		{
			LogHelper.DebugConsole($"Swagger UI 可通过 http://{localIp}:{Setting.HttpPort}/swagger 访问");
		}
	}

	/// <summary>
	/// 为声明了命令名称的处理器注册 POST 路由，收到请求时再向工厂取得当前版本。
	/// </summary>
	/// <param name="app">要注册路由的 HTTP 应用。</param>
	/// <param name="handlers">启动时发现的处理器列表。</param>
	/// <param name="factory">按命令名取得当前热更处理器的工厂。</param>
	/// <param name="filters">请求处理前后调用的拦截器。</param>
	/// <param name="showDocs">是否给路由附加开发环境接口说明。</param>
	private static void MapHttpRoutes(WebApplication app, List<BaseHttpHandler> handlers, Func<string, BaseHttpHandler> factory,
		List<IHttpAopHandler> filters, bool showDocs)
	{
		foreach (var handler in handlers)
		{
			var mapping = handler.GetType().GetCustomAttribute<HttpMessageMappingAttribute>();
			if (mapping == null) continue;

			var pattern = GlobalSettings.CurrentSetting.HttpUrl + mapping.StandardCmd;
			var route = app.MapPost(pattern, (Func<HttpContext, Task>)(context => HttpHandler.HandleRequest(context, factory, filters)));
			if (!showDocs) continue;

			route.WithOpenApi(operation =>
			{
				operation.Summary = "处理 POST 请求";
				operation.Description = "处理来自游戏客户端的 POST 请求";
				return operation;
			});
		}
	}

	/// <summary>
	/// 使用外部监听地址配置 HTTP 端口。
	/// </summary>
	/// <param name="options">宿主监听设置。</param>
	protected virtual void ConfigureHttp(ServerOptions options)
	{
		FuFramework.SuperSocket.Server.Abstractions.ListenOptions listener = new FuFramework.SuperSocket.Server.Abstractions.ListenOptions
		{
			Ip = NormalizeIp(Setting.OuterIp),
			Port = Setting.HttpPort
		};
		options.AddListener(listener);
	}

	/// <summary>
	/// 获取或创建 Swagger信息
	/// </summary>
	/// <returns>按当前程序集版本生成的接口文档信息。</returns>
	private OpenApiInfo GetOpenApiInfo()
	{
		var version = typeof(AppStartUpBase).Assembly.GetName().Version ?? new Version(1, 0, 0);
		return new OpenApiInfo
		{
			Title = "FuFramework API",
			Version = $"v{version.Major}.{version.Minor}",
			TermsOfService = new Uri("https://fuframework.doc.alianblank.com"),
			Contact = new OpenApiContact
			{
				Url = new Uri("https://fuframework.doc.alianblank.com"),
				Name = "Blank",
				Email = "wangfj11@foxmail.com"
			},
			License = new OpenApiLicense
			{
				Name = "FuFramework",
				Url = new Uri("https://github.com/MrZhiFu/FuFramework2.0")
			},
			Description = "FuFramework HTTP API documentation"
		};
	}

	/// <summary>
	/// 异常处理
	/// </summary>
	/// <param name="errorContext">安装错误响应的 HTTP 管道。</param>
	private static void ExceptionHandler(IApplicationBuilder errorContext)
	{
		errorContext.Run(async delegate(HttpContext context)
		{
			context.Response.StatusCode = StatusCodes.Status500InternalServerError;
			await context.Response.WriteAsync("服务处理失败", context.RequestAborted);
		});
	}
}
