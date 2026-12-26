using System;
using System.Diagnostics;
using System.Text;
using NUnit.Framework;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 每组回归用例使用独立进程，避免静态协议表、运行设置和数据库连接互相影响。
/// </summary>
public sealed class ServerTests
{
	/// <summary>
	/// 默认运行不依赖数据库的全部用例。
	/// </summary>
	/// <param name="suite">子进程需要执行的测试组名。</param>
	[TestCase(nameof(DataTests))]
	[TestCase(nameof(RuntimeTests))]
	[TestCase(nameof(NetworkTests))]
	[TestCase(nameof(UtilityTests))]
	[TestCase(nameof(OpsTests))]
	public void RunIsolated(string suite)
	{
		const int TIMEOUT_MS = 120_000;
		var start = new ProcessStartInfo("dotnet")
		{
			WorkingDirectory      = TestContext.CurrentContext.TestDirectory,
			ArgumentList          = { "FuFramework.Tests.dll", suite },
			UseShellExecute       = false,
			CreateNoWindow        = true,
			RedirectStandardError = true
		};

		var errors = new StringBuilder();
		using var process = new Process { StartInfo = start };
		process.ErrorDataReceived += (_, args) => errors.AppendLine(args.Data);
		process.Start();
		process.BeginErrorReadLine();
		if (!process.WaitForExit(TIMEOUT_MS))
		{
			process.Kill();
			process.WaitForExit();
			Assert.Fail($"{suite} 执行超时。{errors}");
		}

		// 限时等待只保证子进程退出，还需读完最后一段异常堆栈。
		process.WaitForExit();
		Assert.That(process.ExitCode, Is.Zero, $"{suite} 执行失败。{errors}");
	}

	/// <summary>
	/// 仅在显式选中本组并指定独立的本机测试实例后读写数据库。
	/// </summary>
	[Test, Category(nameof(Mongo)), Explicit("请指定 FU_TEST_MONGO_URI，并单独筛选 TestCategory=Mongo")]
	public void Mongo() => RunIsolated(nameof(Mongo));

	/// <summary>
	/// 离线验证数据库入口拒绝远程主机、凭据、额外节点、已有库名和连接选项。
	/// </summary>
	[Test]
	public void CheckMongoAddress()
	{
		var invalid = new[]
		{
			null, "mongodb://127.0.0.1", "mongodb://127.0.0.1:0", "mongodb://127.0.0.1:65536",
			"mongodb://example.invalid:1234", "mongodb://user@127.0.0.1:1234", "mongodb://127.0.0.1:1234,example.invalid:1234",
			"mongodb://127.0.0.1:1234/existing", "mongodb://127.0.0.1:1234/?directConnection=false"
		};
		foreach (var address in invalid)
		{
			Assert.Throws<ArgumentException>(() => MongoTestDatabase.GetDirectUri(address), address);
		}

		var uri = MongoTestDatabase.GetDirectUri("mongodb://127.0.0.1:1234");
		Assert.That(uri, Does.StartWith("mongodb://127.0.0.1:1234/?directConnection=true"));
	}

	/// <summary>
	/// 子进程只接受一个已登记的组名，任一断言失败时将原异常交给测试宿主。
	/// </summary>
	/// <param name="args">测试宿主传入的组名。</param>
	private static void Main(string[] args)
	{
		if (args.Length != 1) throw new ArgumentException("[ServerTests] 必须且只能指定一组测试。");
		var pending = args[0] switch
		{
			nameof(DataTests)    => DataTests.RunAsync(),
			nameof(RuntimeTests) => RuntimeTests.RunAsync(),
			nameof(NetworkTests) => NetworkTests.RunAsync(),
			nameof(UtilityTests) => UtilityTests.RunAsync(),
			nameof(OpsTests)     => OpsTests.RunAsync(),
			nameof(Mongo)        => MongoTestDatabase.RunAsync(),
			_                    => throw new ArgumentException("[ServerTests] 未登记的测试组。")
		};
		pending.GetAwaiter().GetResult();
	}
}
