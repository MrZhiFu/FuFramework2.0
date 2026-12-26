using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using FuFramework.Foundation.Hash;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 校验字节读写和集合的生命周期边界。
/// </summary>
public static partial class UtilityTests
{
	/// <summary>
	/// 第一轮只给一个字节，第二轮模拟流中断。
	/// </summary>
	private sealed class InterruptedStream : MemoryStream
	{
		/// <summary>
		/// 让校验器在失败前已经更新了一次中间值。
		/// </summary>
		/// <param name="buffer">接收流中数据的数组。</param>
		/// <param name="offset">写入起点。</param>
		/// <param name="count">允许读取的最大字节数。</param>
		/// <returns>读到的字节数。</returns>
		public override int Read(byte[] buffer, int offset, int count)
		{
			if (Position > 0) throw new IOException("[UtilityTests] 模拟读流失败");
			buffer[offset] = 1;
			Position++;
			return 1;
		}
	}

	/// <summary>
	/// 校验串行标准样本、流异常清理以及两份输入重叠读取。
	/// </summary>
	private static void CheckCrc()
	{
		var standard = Encoding.ASCII.GetBytes("123456789");
		var second = Encoding.ASCII.GetBytes("abc");
		Check(unchecked((uint)CrcHelper.GetCrc32(standard)) == 0xCBF43926u, "U11 CRC32 标准样本");
		Check(CrcHelper.GetCrc64(standard) == 0x6C40DF5F0B497347UL, "U11 CRC64 标准样本");
		foreach (var use64 in new[] { false, true })
		{
			using var broken = new InterruptedStream();
			try
			{
				if (use64) CrcHelper.GetCrc64(broken);
				else CrcHelper.GetCrc32(broken);
				Check(false, "U11 流中断未报告");
			}
			catch (IOException)
			{
				Check(unchecked((uint)CrcHelper.GetCrc32(standard)) == 0xCBF43926u, "U11 流中断污染后续结果");
				Check(CrcHelper.GetCrc64(standard) == 0x6C40DF5F0B497347UL, "U11 流中断污染后续结果");
			}
		}

		Parallel.For(0, 256, i =>
		{
			var bytes = (i & 1) == 0 ? standard : second;
			var expected32 = (i & 1) == 0 ? 0xCBF43926u : 0x352441C2u;
			var expected64 = (i & 1) == 0 ? 0x6C40DF5F0B497347UL : 0x66501A349A0E0855UL;
			using var stream = new MemoryStream(bytes);
			Check(unchecked((uint)CrcHelper.GetCrc32(stream)) == expected32, "U11 并发计算 CRC32");
			stream.Position = 0;
			Check(CrcHelper.GetCrc64(stream) == expected64, "U11 并发计算 CRC64");
		});
	}

	/// <summary>
	/// 同样的文本、字节和流应生成相同摘要。
	/// </summary>
	private static void CheckDigest()
	{
		var bytes = Encoding.UTF8.GetBytes("a");
		var expected = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes));
		using var stream = new MemoryStream(bytes);
		Check(Md5Helper.Hash(bytes, true) == expected && expected.Length == 32, "U12 字节数组摘要");
		Check(Md5Helper.Hash(bytes) == Md5Helper.Hash("a") && Md5Helper.Hash(stream) == expected.ToLowerInvariant(), "U12 重载结果不一致");
		Check(Md5Helper.HashWithSalt("a", "b") == Md5Helper.HashWithSalt("a", new byte[] { 98 }), "U12 两种附加字节方式不一致");
	}

	/// <summary>
	/// 从非零偏移反复读取大端浮点数，原始数据不得改变。
	/// </summary>
	private static void CheckFloatingPoint()
	{
		var bytes = new byte[] { 0, 0x3F, 0xC0, 0, 0, 0xC0, 0x02, 0, 0, 0, 0, 0, 0 };
		var copy = (byte[])bytes.Clone();
		for (var i = 0; i < 2; i++)
		{
			var offset = 1;
			Check(bytes.ReadFloat(ref offset) == 1.5f && bytes.ReadDouble(ref offset) == -2.25 && offset == bytes.Length, "U13 数组复读");
			Check(bytes.AsSpan().SequenceEqual(copy), "U13 数组被写回");
			offset = 1;
			var span = bytes.AsSpan();
			Check(span.ReadFloat(ref offset) == 1.5f && span.ReadDouble(ref offset) == -2.25 && offset == span.Length, "U13 连续内存复读");
			Check(span.SequenceEqual(copy), "U13 连续内存被写回");
		}
	}

	/// <summary>
	/// 记录值对象实际被释放的次数。
	/// </summary>
	private sealed class CountedResource : IDisposable
	{
		/// <summary>
		/// 包括重复释放在内的调用总数。
		/// </summary>
		public int Calls { get; private set; }

		/// <summary>
		/// 每次显式释放均记录一次。
		/// </summary>
		public void Dispose()
		{
			Calls++;
		}
	}

	/// <summary>
	/// 创建无外部引用的字典，让调用方可以单独保留值对象。
	/// </summary>
	/// <param name="resource">记录回收阶段是否发生释放的值。</param>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void AbandonDictionaries(CountedResource resource)
	{
		_ = new DisposableDictionary<int, CountedResource> { [1] = resource };
		_ = new DisposableConcurrentDictionary<int, CountedResource> { [1] = resource };
	}

	/// <summary>
	/// 普通字典和并发字典均仅在显式释放时处理托管对象。
	/// </summary>
	private static void CheckDispose()
	{
		var resource = new CountedResource();
		AbandonDictionaries(resource);
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Check(resource.Calls == 0, "U14 回收时释放了托管值");

		var dictionary = new DisposableDictionary<int, CountedResource> { [1] = resource };
		var concurrent = new DisposableConcurrentDictionary<int, CountedResource> { [1] = resource };
		dictionary.Dispose();
		dictionary.Dispose();
		Check(resource.Calls == 1, "U14 普通字典释放次数");
		concurrent.Dispose();
		concurrent.Dispose();
		Check(resource.Calls == 2, "U14 并发字典释放次数");
	}

	/// <summary>
	/// 空值排在有值对象前面，无法比较的对象不会误报相等。
	/// </summary>
	private static void CheckComparison()
	{
		var empty = NullObject<string>.Null;
		NullObject<string> present = "项";
		Check(empty.CompareTo((string)null) == 0 && empty.CompareTo("项") < 0 && present.CompareTo((string)null) > 0, "U15 空值排序");
		Check(empty.CompareTo((object)empty) == 0 && present.CompareTo((object)present) == 0, "U15 包装对象排序");
		ExpectArgumentError(() => empty.CompareTo((object)42));
		BigInteger missing = null;
		var number = new BigInteger(42L);
		Check(missing == null && missing != number && missing < number && number.CompareTo(null) > 0, "U15 大整数空值比较");
		Check(!number.Equals(null) && !number.Equals("42") && number == new BigInteger(42L), "U15 大整数异型和同值比较");
	}
}
