using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Hash;

/// <summary>
/// 提供字节数组和流的 CRC32、CRC64 校验入口。
/// </summary>
public static partial class CrcHelper
{
	/// <summary>
	/// 缓存字节数组的长度,用于分块读取大文件
	/// </summary>
	private const int CACHED_BYTES_LENGTH = 4096;

	/// <summary>
	/// 计算完整字节数组的 CRC64 校验值。
	/// </summary>
	/// <param name="bytes">要计算的二进制字节数组</param>
	/// <returns>计算得到的CRC64校验值</returns>
	public static ulong GetCrc64(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		return Crc64.HashToUInt64(bytes);
	}

	/// <summary>
	/// 计算流的CRC64值
	/// </summary>
	/// <param name="stream">要计算的数据流</param>
	/// <returns>计算得到的CRC64校验值</returns>
	public static ulong GetCrc64(Stream stream)
	{
		var algorithm = new Crc64();
		algorithm.Append(stream);
		return algorithm.GetCurrentHashAsUInt64();
	}

	/// <summary>
	/// 计算完整字节数组的 CRC32 校验值。
	/// </summary>
	/// <param name="bytes">要计算的二进制字节数组</param>
	/// <returns>计算得到的CRC32校验值</returns>
	/// <exception cref="T:System.ArgumentNullException">当bytes参数为null时抛出</exception>
	public static int GetCrc32(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		return GetCrc32(bytes, 0, bytes.Length);
	}

	/// <summary>
	/// 计算字节数组中指定区间的 CRC32 校验值。
	/// </summary>
	/// <param name="bytes">要计算的二进制字节数组</param>
	/// <param name="offset">起始偏移量</param>
	/// <param name="length">要计算的长度</param>
	/// <returns>计算得到的CRC32校验值</returns>
	/// <exception cref="T:System.ArgumentNullException">当bytes参数为null时抛出</exception>
	/// <exception cref="T:System.ArgumentException">当offset或length参数无效时抛出</exception>
	public static int GetCrc32(byte[] bytes, int offset, int length)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		if (offset < 0 || length < 0 || offset > bytes.Length - length)
		{
			throw new ArgumentException("[CrcHelper] 偏移量或长度超出数组范围。", nameof(offset));
		}

		var algorithm = new Crc32();
		algorithm.HashCore(bytes, offset, length);
		return (int)algorithm.HashFinal();
	}

	/// <summary>
	/// 计算流的CRC32值
	/// </summary>
	/// <param name="stream">要计算的数据流</param>
	/// <returns>计算得到的CRC32校验值</returns>
	/// <exception cref="T:System.ArgumentNullException">当stream参数为null时抛出</exception>
	public static int GetCrc32(Stream stream)
	{
		return ReadCrc32(stream, null, 0);
	}

	/// <summary>
	/// 将CRC32值转换为字节数组
	/// </summary>
	/// <param name="crc32">要转换的CRC32值</param>
	/// <returns>转换后的4字节数组，按大端序排列</returns>
	public static byte[] GetCrc32Bytes(int crc32)
	{
		var bytes = new byte[sizeof(int)];
		BinaryPrimitives.WriteInt32BigEndian(bytes, crc32);
		return bytes;
	}

	/// <summary>
	/// 将CRC32值转换为字节数组并存入指定数组
	/// </summary>
	/// <param name="crc32">要转换的CRC32值</param>
	/// <param name="bytes">存放结果的目标数组</param>
	public static void GetCrc32Bytes(int crc32, byte[] bytes)
	{
		GetCrc32Bytes(crc32, bytes, 0);
	}

	/// <summary>
	/// 将CRC32值转换为字节数组并存入指定数组的指定位置
	/// </summary>
	/// <param name="crc32">要转换的CRC32值</param>
	/// <param name="bytes">存放结果的目标数组</param>
	/// <param name="offset">在目标数组中的起始位置</param>
	/// <exception cref="T:System.ArgumentNullException">当bytes参数为null时抛出</exception>
	/// <exception cref="T:System.ArgumentException">当offset参数无效或目标数组剩余空间不足4字节时抛出</exception>
	public static void GetCrc32Bytes(int crc32, byte[] bytes, int offset)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		if (offset < 0 || offset > bytes.Length - sizeof(int))
		{
			throw new ArgumentException("[CrcHelper] 剩余空间不足以写入四字节校验值。", nameof(offset));
		}

		BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(offset), crc32);
	}

	/// <summary>
	/// 使用指定编码计算流的CRC32值
	/// </summary>
	/// <param name="stream">要计算的数据流</param>
	/// <param name="code">用于编码的字节数组，将与数据进行XOR运算</param>
	/// <param name="length">仅前几个字节参与异或，负数表示处理到末尾。校验始终覆盖全部内容。</param>
	/// <returns>计算得到的CRC32校验值</returns>
	/// <exception cref="T:System.ArgumentNullException">当stream或code参数为null时抛出</exception>
	/// <exception cref="T:System.ArgumentException">当code长度小于等于0时抛出</exception>
	internal static int GetCrc32(Stream stream, byte[] code, int length)
	{
		ArgumentNullException.ThrowIfNull(code);
		if (code.Length == 0) throw new ArgumentException("[CrcHelper] 编码不能为空。", nameof(code));
		return ReadCrc32(stream, code, length);
	}

	/// <summary>
	/// 逐块校验流，每次调用独占缓冲区，读流失败时也归还缓冲区。
	/// </summary>
	/// <param name="stream">从当前位置读取的流。</param>
	/// <param name="code">参与异或的字节序列，空引用表示不转换。</param>
	/// <param name="length">需要转换的前缀长度，负数表示转换到流末尾。</param>
	/// <returns>全部已读内容的 CRC32 校验值。</returns>
	private static int ReadCrc32(Stream stream, byte[] code, int length)
	{
		ArgumentNullException.ThrowIfNull(stream);
		var algorithm = new Crc32();
		var buffer = ArrayPool<byte>.Shared.Rent(CACHED_BYTES_LENGTH);
		try
		{
			var index = 0;
			int read;
			while ((read = stream.Read(buffer, 0, CACHED_BYTES_LENGTH)) > 0)
			{
				var count = length < 0 ? read : Math.Min(length, read);
				for (var i = 0; i < count; i++)
				{
					buffer[i] ^= code[index];
					index = (index + 1) % code.Length;
				}

				if (length > 0) length -= count;
				algorithm.HashCore(buffer, 0, read);
			}

			return (int)algorithm.HashFinal();
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
		}
	}
}
