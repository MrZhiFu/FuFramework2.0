using System;
using Serilog;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Logger;

/// <summary>
/// 记录调试消息和详细的运行过程。
/// </summary>
public static partial class LogHelper
{
	/// <summary>
	/// 记录带有可选格式参数的调试消息。
	/// </summary>
	/// <param name="msg">要记录的调试消息。</param>
	/// <param name="args">消息的可选格式参数。</param>
	public static void Debug(string msg, params object[] args)
	{
		GetLogger().Debug(msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录调试消息
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="msg">要记录的调试消息</param>
	/// <param name="args">消息的格式参数</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void Debug(ILogger logger, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Debug(msg, args);
	}

	/// <summary>
	/// 记录带有可选格式参数的调试消息并输出到控制台。
	/// </summary>
	/// <param name="msg">要记录的调试消息。</param>
	/// <param name="args">消息的可选格式参数。</param>
	public static void DebugConsole(string msg, params object[] args)
	{
		Debug(msg, args);
		Console(msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录调试消息并输出到控制台
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="msg">要记录的调试消息</param>
	/// <param name="args">消息的格式参数</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void DebugConsole(ILogger logger, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Debug(msg, args);
		Console(msg, args);
	}

	/// <summary>
	/// 记录带有标签的调试消息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的调试消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Debug(string tag, string msg, params object[] args)
	{
		Debug("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带标签的调试消息
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的调试消息</param>
	/// <param name="args">消息的格式参数</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void Debug(ILogger logger, string tag, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Debug("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 记录带有标签的调试消息并输出到控制台。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的调试消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void DebugConsole(string tag, string msg, params object[] args)
	{
		Debug("[" + tag + "] " + msg, args);
		Console("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带标签的调试消息并输出到控制台
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例</param>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的调试消息</param>
	/// <param name="args">消息的格式参数</param>
	/// <exception cref="T:System.ArgumentNullException">当logger参数为null时抛出此异常</exception>
	public static void DebugConsole(ILogger logger, string tag, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Debug("[" + tag + "] " + msg, args);
		Console("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录详细级别的日志消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="msg">要记录的详细消息。</param>
	public static void Verbose(ILogger logger, string msg)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Verbose(msg);
	}

	/// <summary>
	/// 记录详细级别的日志消息。
	/// </summary>
	/// <param name="msg">要记录的详细消息。</param>
	public static void Verbose(string msg)
	{
		GetLogger().Verbose(msg);
	}

	/// <summary>
	/// 记录带有格式参数的详细级别日志消息。
	/// </summary>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Verbose(string msg, params object[] args)
	{
		GetLogger().Verbose(msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有格式参数的详细级别日志消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Verbose(ILogger logger, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		logger.Verbose(msg, args);
	}

	/// <summary>
	/// 记录带有格式参数的详细级别日志消息，并同时输出到控制台。
	/// </summary>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void VerboseConsole(string msg, params object[] args)
	{
		Verbose(msg, args);
		Console(msg, args);
	}

	/// <summary>
	/// 记录带有格式参数的详细级别日志消息，并同时输出到控制台。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void VerboseConsole(ILogger logger, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		Verbose(logger, msg, args);
		Console(msg, args);
	}

	/// <summary>
	/// 记录带有标签的详细级别日志消息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的详细消息。</param>
	public static void Verbose(string tag, string msg)
	{
		Verbose("[" + tag + "] " + msg);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签的详细级别日志消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签。</param>
	/// <param name="msg">要记录的详细消息。</param>
	public static void Verbose(ILogger logger, string tag, string msg)
	{
		ArgumentNullException.ThrowIfNull(logger);
		Verbose(logger, "[" + tag + "] " + msg);
	}

	/// <summary>
	/// 记录带有标签和格式参数的详细级别日志消息。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Verbose(string tag, string msg, params object[] args)
	{
		Verbose("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签和格式参数的详细级别日志消息。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签。</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void Verbose(ILogger logger, string tag, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		Verbose(logger, "[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 记录带有标签和格式参数的详细级别日志消息，并同时输出到控制台。
	/// </summary>
	/// <param name="tag">日志标签</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void VerboseConsole(string tag, string msg, params object[] args)
	{
		Verbose(tag, msg, args);
		Console("[" + tag + "] " + msg, args);
	}

	/// <summary>
	/// 使用指定的日志记录器记录带有标签和格式参数的详细级别日志消息，并同时输出到控制台。
	/// </summary>
	/// <param name="logger">用于记录日志的ILogger实例。</param>
	/// <param name="tag">日志标签。</param>
	/// <param name="msg">要记录的详细消息。</param>
	/// <param name="args">消息的格式参数。</param>
	public static void VerboseConsole(ILogger logger, string tag, string msg, params object[] args)
	{
		ArgumentNullException.ThrowIfNull(logger);
		Verbose(logger, tag, msg, args);
		Console("[" + tag + "] " + msg, args);
	}
}
