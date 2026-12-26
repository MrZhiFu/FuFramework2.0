using System;
using System.IO;
using System.IO.Compression;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 压缩解压缩辅助器。
/// </summary>
public static class CompressionHelper
{
	/// <summary>
	/// 压缩数据。使用与客户端 Deflater/Inflater 一致的 zlib 格式将原始字节数组压缩成更小的字节数组。
	/// </summary>
	/// <param name="bytes">要压缩的原始字节数组。不能为null。</param>
	/// <returns>压缩后的字节数组。如果输入为空数组，则直接返回该空数组。</returns>
	/// <exception cref="T:System.ArgumentNullException">当输入参数bytes为null时抛出。</exception>
	public static byte[] Compress(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes, "bytes");
		if (bytes.Length == 0)
		{
			return bytes;
		}
		using MemoryStream memoryStream = new MemoryStream();
		using (var compressor = new ZLibStream(memoryStream, CompressionLevel.Fastest, leaveOpen: true))
		{
			compressor.Write(bytes);
		}
		return memoryStream.ToArray();
	}

	/// <summary>
	/// 解压数据。使用与客户端 Deflater/Inflater 一致的 zlib 格式将压缩的字节数组还原成原始字节数组。
	/// </summary>
	/// <param name="bytes">要解压的压缩字节数组。不能为null。</param>
	/// <returns>解压后的原始字节数组。如果输入为空数组，则直接返回该空数组。</returns>
	/// <exception cref="T:System.ArgumentNullException">当输入参数bytes为null时抛出。</exception>
	/// <exception cref="T:System.IO.InvalidDataException">当压缩数据格式无效或已损坏时抛出。</exception>
	public static byte[] Decompress(byte[] bytes) => Decompress(bytes, int.MaxValue);

	/// <summary>
	/// 分块还原 zlib 数据，在写入超出指定长度的第一个字节之前停止。
	/// </summary>
	/// <param name="bytes">待解压的字节数组。</param>
	/// <param name="maxOutputLength">允许还原的最大字节数，等于此长度的数据仍然有效。</param>
	/// <returns>还原的原始字节，空输入返回空数组。</returns>
	/// <exception cref="InvalidDataException">解压内容超过上限或格式无效。</exception>
	public static byte[] Decompress(byte[] bytes, int maxOutputLength)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		ArgumentOutOfRangeException.ThrowIfNegative(maxOutputLength);
		if (bytes.Length == 0) return bytes;

		const int CHUNK_SIZE = 4096;
		using var input = new MemoryStream(bytes, writable: false);
		using var decompressor = new ZLibStream(input, CompressionMode.Decompress);
		using var output = new MemoryStream(System.Math.Min(maxOutputLength, CHUNK_SIZE));
		Span<byte> buffer = stackalloc byte[CHUNK_SIZE];
		var remaining = maxOutputLength;
		while (true)
		{
			// 最后一块多读一个字节，以区分恰好读完和仍有未读正文。
			var count = remaining >= buffer.Length ? buffer.Length : remaining + 1;
			var read = decompressor.Read(buffer[..count]);
			if (read == 0) return output.ToArray();
			if (read > remaining)
				throw new InvalidDataException($"解压后的数据超过上限 {maxOutputLength} 字节");

			output.Write(buffer[..read]);
			remaining -= read;
		}
	}
}
