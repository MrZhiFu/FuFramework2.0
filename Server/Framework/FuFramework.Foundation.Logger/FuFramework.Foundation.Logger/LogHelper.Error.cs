using System;
using System.Diagnostics;
using Serilog;
using Serilog.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Logger;

/// <summary>
/// 记录错误和严重错误，保留原始异常对象及调用位置。
/// </summary>
public static partial class LogHelper
{
	/// <summary>
	/// 让日志目标把原始文本当作参数，并略过日志内部两层方法显示调用方。
	/// </summary>
	/// <param name="logger">本条消息的输出目标。</param>
	/// <param name="level">错误或严重错误级别。</param>
	/// <param name="message">已处理占位符的原始消息。</param>
	/// <param name="exception">有异常对象时保留它的原始堆栈。</param>
	private static void WriteWithTrace(ILogger logger, LogEventLevel level, string message, Exception exception = null)
	{
		ArgumentNullException.ThrowIfNull(logger);
		var trace = new StackTrace(2, fNeedFileInfo: true);
		logger.Write(level, exception, "{MessageText:l}\n{Trace}", message, trace);
	}

	/// <summary>
	/// 记录严重的异常错误
	/// </summary>
	/// <param name="exception">异常对象，包含错误的详细信息</param>
	public static void Error(Exception exception)
	{
		Error(GetLogger(), exception);
	}

	/// <summary>
	/// 使用指定的日志记录器记录异常错误
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="exception">要记录的异常对象</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出</exception>
	public static void Error(ILogger logger, Exception exception)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Error(exception, "{MessageText:l}", exception.Message);
	}

	/// <summary>
	/// 记录带有格式参数的错误消息
	/// </summary>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	public static void Error(string message, params object[] args)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Error, FormatMessage(message, args));
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有格式参数的错误消息
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出</exception>
	public static void Error(ILogger logger, string message, params object[] args)
	{
		WriteWithTrace(logger, LogEventLevel.Error, FormatMessage(message, args));
	}

	/// <summary>
	/// 记录带有格式参数的错误消息并同时输出到控制台
	/// </summary>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	public static void ErrorConsole(string message, params object[] args)
	{
		GetLogger().Error("{MessageText:l}", FormatMessage(message, args));
		System.Console.ForegroundColor = ConsoleColor.Red;
		Console(message, args);
		System.Console.ResetColor();
	}

	/// <summary>
	/// 记录带有标签的异常错误
	/// </summary>
	/// <param name="tag">用于标识日志来源或分类的标签</param>
	/// <param name="exception">要记录的异常对象</param>
	public static void Error(string tag, Exception exception)
	{
		Error(GetLogger(), tag, exception);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的异常错误
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="tag">用于标识日志来源或分类的标签</param>
	/// <param name="exception">要记录的异常对象</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出</exception>
	public static void Error(ILogger logger, string tag, Exception exception)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Error(exception, "[{Tag:l}] {MessageText:l}", tag, exception.Message);
	}

	/// <summary>
	/// 记录带有标签的错误消息
	/// </summary>
	/// <param name="tag">用于标识日志来源或分类的标签</param>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	public static void Error(string tag, string message, params object[] args)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Error, $"[{tag}] {FormatMessage(message, args)}");
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的错误消息
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="tag">用于标识日志来源或分类的标签</param>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出</exception>
	public static void Error(ILogger logger, string tag, string message, params object[] args)
	{
		WriteWithTrace(logger, LogEventLevel.Error, $"[{tag}] {FormatMessage(message, args)}");
	}

	/// <summary>
	/// 记录带有标签的错误消息并输出到控制台
	/// </summary>
	/// <param name="tag">用于标识日志来源或分类的标签</param>
	/// <param name="message">要记录的错误消息</param>
	/// <param name="args">用于格式化消息的参数数组</param>
	public static void ErrorConsole(string tag, string message, params object[] args)
	{
		Error(tag, message, args);
		System.Console.ForegroundColor = ConsoleColor.Red;
		Console("[" + tag + "] " + message, args);
		System.Console.ResetColor();
	}

	/// <summary>
	/// 记录严重错误消息。
	/// </summary>
	/// <param name="message">要记录的严重错误消息。</param>
	public static void Fatal(string message)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Fatal, message);
	}

	/// <summary>
	/// 使用指定的日志记录器记录严重错误消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="message">要记录的严重错误消息。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Fatal(ILogger logger, string message)
	{
		WriteWithTrace(logger, LogEventLevel.Fatal, message);
	}

	/// <summary>
	/// 记录严重的异常错误。
	/// </summary>
	/// <param name="exception">要记录的异常对象。</param>
	public static void Fatal(Exception exception)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Fatal, exception.Message, exception);
	}

	/// <summary>
	/// 使用指定的日志记录器记录严重的异常错误。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="exception">要记录的异常对象。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Fatal(ILogger logger, Exception exception)
	{
		WriteWithTrace(logger, LogEventLevel.Fatal, exception.Message, exception);
	}

	/// <summary>
	/// 记录带有标签的严重错误消息。
	/// </summary>
	/// <param name="tag">日志标签，用于标识日志来源或分类。</param>
	/// <param name="message">要记录的严重错误消息。</param>
	public static void Fatal(string tag, string message)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Fatal, $"[{tag}] {message}");
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的严重错误消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签，用于标识日志来源或分类。</param>
	/// <param name="message">要记录的严重错误消息。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Fatal(ILogger logger, string tag, string message)
	{
		WriteWithTrace(logger, LogEventLevel.Fatal, $"[{tag}] {message}");
	}

	/// <summary>
	/// 记录带有标签的严重异常错误。
	/// </summary>
	/// <param name="tag">日志标签，用于标识日志来源或分类。</param>
	/// <param name="exception">要记录的异常对象。</param>
	public static void Fatal(string tag, Exception exception)
	{
		WriteWithTrace(GetLogger(), LogEventLevel.Fatal, $"[{tag}] {exception.Message}", exception);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的严重异常错误。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签，用于标识日志来源或分类。</param>
	/// <param name="exception">要记录的异常对象。</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出。</exception>
	public static void Fatal(ILogger logger, string tag, Exception exception)
	{
		WriteWithTrace(logger, LogEventLevel.Fatal, $"[{tag}] {exception.Message}", exception);
	}
}
