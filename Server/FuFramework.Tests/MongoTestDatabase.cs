using System;
using System.Globalization;
using System.Threading.Tasks;
using MongoDB.Driver;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 为数据库回归分配仅本轮使用的空库，禁止从启动配置或外部参数接收库名。
/// </summary>
internal static class MongoTestDatabase
{
	/// <summary>
	/// 先排除已存在的库名，测试结束后只清理本轮分配的库。
	/// </summary>
	/// <returns>本轮数据断言和清理全部结束时完成。</returns>
	internal static async ValueTask RunAsync()
	{
		var uri = GetDirectUri(Environment.GetEnvironmentVariable("FU_TEST_MONGO_URI"));
		var dbName = $"fu_b_{Guid.NewGuid():N}";
		using var client = new MongoClient(uri);
		EnsureNewDatabase(client, dbName);
		try
		{
			await DataTests.RunMongoAsync(uri, dbName);
		}
		finally
		{
			client.DropDatabase(dbName);
		}
	}

	/// <summary>
	/// 仅接受数字端口，强制直连以避免驱动跟随副本集连接到其他地址。
	/// </summary>
	/// <param name="address">用户显式传入的本机临时实例地址。</param>
	/// <returns>仅指向指定回环端口的直连地址。</returns>
	internal static string GetDirectUri(string address)
	{
		const string PREFIX = "mongodb://127.0.0.1:";
		if (address == null || !address.StartsWith(PREFIX, StringComparison.Ordinal) ||
		    !ushort.TryParse(address.AsSpan(PREFIX.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
		{
			throw new ArgumentException("[MongoTestDatabase] 请将 FU_TEST_MONGO_URI 设为独立临时实例的 mongodb://127.0.0.1:端口。");
		}

		return $"{PREFIX}{port}/?directConnection=true&serverSelectionTimeoutMS=5000";
	}

	/// <summary>
	/// 即使随机名称碰撞，也不能进入会清理已有库的分支。
	/// </summary>
	/// <param name="client">本机测试实例。</param>
	/// <param name="dbName">本轮生成的随机库名。</param>
	private static void EnsureNewDatabase(MongoClient client, string dbName)
	{
		using var names = client.ListDatabaseNames();
		while (names.MoveNext())
		{
			foreach (var name in names.Current)
			{
				if (name.Equals(dbName, StringComparison.OrdinalIgnoreCase))
					throw new InvalidOperationException("[MongoTestDatabase] 测试库已存在，拒绝复用或删除。");
			}
		}
	}
}
