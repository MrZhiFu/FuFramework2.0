#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Hotfix.Framework.DeviceProbe
{
	/// <summary>
	/// 执行 PC 侧投递过来的探针程序集。
	/// 这里使用运行时反射是设计的必然：探针代码在 PC 端临时编译、运行时才投递过来，
	/// 设备上没有任何编译期信息可用。整个 DeviceProbe 目录是本项目「运行时禁止反射」
	/// 铁律的唯一豁免，且只在编辑器 / Development 构建中编译。
	/// </summary>
	internal static class DeviceProbeExecutor
	{
		/// <summary>
		/// 加载并执行探针，返回与 PC 侧约定一致的响应 JSON。
		/// </summary>
		/// <param name="dllBase64">探针程序集的 Base64 文本</param>
		/// <param name="className">入口类型全名，可为空表示自动探测</param>
		/// <param name="methodName">入口方法名，可为空表示自动探测</param>
		/// <param name="captureLogs">是否捕获执行期间的日志</param>
		/// <param name="logLimit">日志条数上限</param>
		/// <returns>响应 JSON：成功 <c>{"status":"success","result":...}</c>，失败 <c>{"status":"error",...}</c></returns>
		public static string ExecuteProbe(string dllBase64, string className, string methodName, bool captureLogs, int logLimit)
		{
			byte[] dllBytes;
			try
			{
				dllBytes = Convert.FromBase64String(dllBase64);
			}
			catch (Exception ex)
			{
				return Error("PROBE_BAD_PAYLOAD", "探针程序集 Base64 解码失败：" + ex.Message);
			}

			Assembly assembly;
			try
			{
				assembly = Assembly.Load(dllBytes);
			}
			catch (Exception ex)
			{
				return Error("PROBE_LOAD_FAILED", "探针程序集加载失败：" + ex.Message);
			}

			Type entryType = ResolveEntryType(assembly, className);
			if (entryType == null)
			{
				return Error("PROBE_ENTRY_NOT_FOUND", "未找到入口类型：" + (className ?? "(自动探测)"));
			}

			MethodInfo entryMethod = ResolveEntryMethod(entryType, methodName);
			if (entryMethod == null)
			{
				return Error("PROBE_ENTRY_NOT_FOUND", "未找到入口方法：" + (methodName ?? "(自动探测)"));
			}

			if (typeof(System.Threading.Tasks.Task).IsAssignableFrom(entryMethod.ReturnType))
			{
				return Error("PROBE_ASYNC_UNSUPPORTED", "设备侧探针暂不支持 async 入口，请改写为同步 Main()");
			}

			var logs = captureLogs ? new List<string>(logLimit > 0 ? logLimit : 0) : null;
			Application.LogCallback logHandler = null;
			if (logs != null)
			{
				logHandler = (condition, stackTrace, logType) =>
				{
					if (logs.Count >= logLimit)
					{
						return;
					}
					logs.Add(logType + ": " + condition);
				};
				Application.logMessageReceived += logHandler;
			}

			object result;
			try
			{
				result = entryMethod.Invoke(null, null);
			}
			catch (TargetInvocationException ex)
			{
				var inner = ex.InnerException ?? ex;
				return Error("PROBE_THROWN", "探针抛出异常：" + inner.GetType().Name + ": " + inner.Message);
			}
			catch (Exception ex)
			{
				return Error("PROBE_INVOKE_FAILED", "探针调用失败：" + ex.Message);
			}
			finally
			{
				if (logHandler != null)
				{
					Application.logMessageReceived -= logHandler;
				}
			}

			// 外层 status/result 是设备服务信封；内层与编辑器版 script_execute 同构
			// （success/result/logs/logSummary），PC 侧只透传 envelope["result"]。
			var sb = new StringBuilder(512);
			sb.Append("{\"status\":\"success\",\"result\":{\"success\":true,\"result\":");
			if (result == null)
			{
				// 与 PC 侧约定保持一致：null 渲染成 "(null)"，否则 PC 会当成空结果报错
				DeviceProbeJson.WriteString(sb, "(null)");
			}
			else
			{
				sb.Append(DeviceProbeJson.Serialize(result));
			}
			AppendLogs(sb, logs);
			AppendLogSummary(sb, logs);
			sb.Append("}}");
			return sb.ToString();
		}

		/// <summary>
		/// 解析入口类型：优先按给定全名查找，否则取程序集中第一个带无参静态方法的公开类型。
		/// </summary>
		/// <param name="assembly">探针程序集</param>
		/// <param name="className">入口类型全名，可为空</param>
		/// <returns>入口类型，找不到返回 null</returns>
		private static Type ResolveEntryType(Assembly assembly, string className)
		{
			if (!string.IsNullOrEmpty(className))
			{
				return assembly.GetType(className);
			}

			var types = assembly.GetExportedTypes();
			for (var i = 0; i < types.Length; i++)
			{
				if (ResolveEntryMethod(types[i], null) != null)
				{
					return types[i];
				}
			}
			return null;
		}

		/// <summary>
		/// 解析入口方法：优先按给定名字查找无参公开静态方法，否则取第一个无参非 void 的公开静态方法。
		/// </summary>
		/// <param name="type">入口类型</param>
		/// <param name="methodName">方法名，可为空</param>
		/// <returns>入口方法，找不到返回 null</returns>
		private static MethodInfo ResolveEntryMethod(Type type, string methodName)
		{
			const BindingFlags FLAGS = BindingFlags.Public | BindingFlags.Static;

			if (!string.IsNullOrEmpty(methodName))
			{
				var named = type.GetMethod(methodName, FLAGS, null, Type.EmptyTypes, null);
				if (named != null)
				{
					return named;
				}
			}

			var methods = type.GetMethods(FLAGS);
			for (var i = 0; i < methods.Length; i++)
			{
				var candidate = methods[i];
				if (candidate.GetParameters().Length == 0 && candidate.ReturnType != typeof(void))
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>
		/// 构造一条错误响应。
		/// </summary>
		/// <param name="code">错误码</param>
		/// <param name="message">错误描述</param>
		/// <returns>响应 JSON</returns>
		private static string Error(string code, string message)
		{
			var sb = new StringBuilder(128);
			sb.Append("{\"status\":\"error\",\"code\":");
			DeviceProbeJson.WriteString(sb, code);
			sb.Append(",\"error\":");
			DeviceProbeJson.WriteString(sb, message);
			sb.Append('}');
			return sb.ToString();
		}

		/// <summary>
		/// 把日志数组追加到响应 JSON 的 <c>logs</c> 字段。
		/// </summary>
		/// <param name="sb">输出缓冲，末尾不能是 '}'</param>
		/// <param name="logs">日志集合，可为 null</param>
		private static void AppendLogs(StringBuilder sb, List<string> logs)
		{
			if (logs == null)
			{
				return;
			}

			sb.Append(",\"logs\":[");
			for (var i = 0; i < logs.Count; i++)
			{
				if (i > 0)
				{
					sb.Append(',');
				}
				DeviceProbeJson.WriteString(sb, logs[i]);
			}
			sb.Append(']');
		}

		/// <summary>
		/// 把日志统计追加到响应 JSON 的 <c>logSummary</c> 字段，形状与编辑器版 script_execute 一致。
		/// </summary>
		/// <param name="sb">输出缓冲，末尾不能是 '}'</param>
		/// <param name="logs">日志集合，可为 null</param>
		private static void AppendLogSummary(StringBuilder sb, List<string> logs)
		{
			var total = logs?.Count ?? 0;
			var errors = 0;
			var warnings = 0;
			var plain = 0;

			if (logs != null)
			{
				for (var i = 0; i < logs.Count; i++)
				{
					var entry = logs[i];
					if (entry.StartsWith("Error", StringComparison.Ordinal)
					    || entry.StartsWith("Exception", StringComparison.Ordinal)
					    || entry.StartsWith("Assert", StringComparison.Ordinal))
					{
						errors++;
					}
					else if (entry.StartsWith("Warning", StringComparison.Ordinal))
					{
						warnings++;
					}
					else
					{
						plain++;
					}
				}
			}

			sb.Append(",\"logSummary\":{\"total\":").Append(total)
				.Append(",\"errors\":").Append(errors)
				.Append(",\"warnings\":").Append(warnings)
				.Append(",\"logs\":").Append(plain)
				.Append('}');
		}
	}
}
#endif
