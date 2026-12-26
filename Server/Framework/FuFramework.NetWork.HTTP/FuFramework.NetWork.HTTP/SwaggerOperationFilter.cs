using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.HTTP;

/// <summary>
/// 自定义 Swagger 操作过滤器,用于处理动态路由和请求/响应文档
/// </summary>
public sealed class SwaggerOperationFilter : IOperationFilter
{
	/// <summary>
	/// HTTP 处理器字典,key为命令ID,value为处理器类型
	/// </summary>
	private readonly List<BaseHttpHandler> m_handlers;

	/// <summary>
	/// 构造函数
	/// </summary>
	/// <param name="handlers">HTTP处理器字典</param>
	public SwaggerOperationFilter(List<BaseHttpHandler> handlers)
	{
		m_handlers = handlers;
	}

	/// <summary>
	/// 应用过滤器配置
	/// </summary>
	/// <param name="operation">OpenAPI操作对象</param>
	/// <param name="context">操作过滤器上下文</param>
	public void Apply(OpenApiOperation operation, OperationFilterContext context)
	{
		string routeTemplate = context.ApiDescription.RelativePath;
		if (string.IsNullOrEmpty(routeTemplate))
		{
			return;
		}
		operation.Parameters.Clear();
		BaseHttpHandler baseHttpHandler = null;
		foreach (var handler in m_handlers)
		{
			var command = handler.GetType().GetCustomAttribute<HttpMessageMappingAttribute>()?.StandardCmd;
			if (string.IsNullOrEmpty(command) || !routeTemplate.EndsWith(command, StringComparison.OrdinalIgnoreCase))
				continue;

			baseHttpHandler = handler;
			break;
		}
		if (baseHttpHandler == null)
		{
			return;
		}
		var type = baseHttpHandler.GetType();
		operation.Summary = type.GetCustomAttribute<DescriptionAttribute>()?.Description ?? type.Name;
		operation.Description = operation.Summary;
		if (baseHttpHandler is ProtoBufHttpHandler)
		{
			DescribeProtoBuf(operation);
			return;
		}
		var request = type.GetCustomAttribute<HttpMessageRequestAttribute>();
		var response = type.GetCustomAttribute<HttpMessageResponseAttribute>();
		var schema = request?.MessageType == null
			? new OpenApiSchema { Type = "object" }
			: context.SchemaGenerator.GenerateSchema(request.MessageType, context.SchemaRepository);
		operation.RequestBody = new OpenApiRequestBody
		{
			Required = true,
			Description = "请求参数",
			Content = { ["application/json"] = new OpenApiMediaType { Schema = schema } }
		};
		DescribeJsonResponse(operation, response);
	}

	/// <summary>
	/// 按已有 HTTP 接口的实际返回体描述状态码、说明和可选的数据字符串。
	/// </summary>
	/// <param name="operation">当前接口的文档。</param>
	/// <param name="response">接口声明的字符串数据格式。</param>
	private static void DescribeJsonResponse(OpenApiOperation operation, HttpMessageResponseAttribute response)
	{
		var schema = new OpenApiSchema
		{
			Type = "object",
			Properties = new Dictionary<string, OpenApiSchema>
			{
				["code"] = new OpenApiSchema
				{
					Type = "integer",
					Description = "响应状态码",
					Example = new OpenApiInteger(0)
				},
				["message"] = new OpenApiSchema
				{
					Type = "string",
					Description = "响应消息",
					Example = new OpenApiString("success")
				}
			}
		};
		schema.Properties["data"] = new OpenApiSchema
		{
			Type = "string",
			Nullable = true,
			Description = response?.DataDescription ?? "接口附带的数据字符串。"
		};
		operation.Responses = new OpenApiResponses { ["200"] = new OpenApiResponse
		{
			Description = "成功响应",
			Content = new Dictionary<string, OpenApiMediaType> { ["application/json"] = new OpenApiMediaType
			{
				Schema = schema
			} }
		} };
	}

	/// <summary>
	/// 描述客户端收发的二进制信封和框架错误时的 JSON 返回体。
	/// </summary>
	/// <param name="operation">当前协议接口的文档。</param>
	private static void DescribeProtoBuf(OpenApiOperation operation)
	{
		var binary = new OpenApiMediaType
		{
			Schema = new OpenApiSchema { Type = "string", Format = "binary" }
		};
		operation.RequestBody = new OpenApiRequestBody
		{
			Required = true,
			Description = "请求信封包含协议编号、请求编号和二进制消息体。",
			Content = { [HttpHandler.PROTOBUF_CONTENT_TYPE] = binary }
		};
		operation.Responses = new OpenApiResponses
		{
			["200"] = new OpenApiResponse
			{
				Description = "业务响应沿用请求编号，框架无法处理请求时返回 JSON 错误信息。",
				Content =
				{
					[HttpHandler.PROTOBUF_CONTENT_TYPE] = binary,
					["application/json"] = new OpenApiMediaType { Schema = new OpenApiSchema { Type = "object" } }
				}
			}
		};
	}
}
