using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 按配置表格式读写固定宽度和变长整数。
/// </summary>
public sealed partial class ByteBuf
{
	/// <summary>
	/// 写入短整型
	/// </summary>
	/// <param name="x">要写入的短整型值</param>
	public void WriteShort(short x)
	{
		if (x >= 0)
		{
			if (x < 128)
			{
				EnsureWrite(1);
				Bytes[WriterIndex++] = (byte)x;
				return;
			}
			if (x < 16384)
			{
				EnsureWrite(2);
				Bytes[WriterIndex + 1] = (byte)x;
				Bytes[WriterIndex] = (byte)((x >> 8) | 0x80);
				WriterIndex += 2;
				return;
			}
		}
		EnsureWrite(3);
		Bytes[WriterIndex] = byte.MaxValue;
		Bytes[WriterIndex + 2] = (byte)x;
		Bytes[WriterIndex + 1] = (byte)(x >> 8);
		WriterIndex += 3;
	}

	/// <summary>
	/// 读取短整型
	/// </summary>
	/// <returns>读取的短整型值</returns>
	public short ReadShort()
	{
		EnsureRead(1);
		var num = Bytes[ReaderIndex];
		if (num < 128)
		{
			ReaderIndex++;
			return (short)num;
		}
		if (num < 192)
		{
			EnsureRead(2);
			var num2 = ((num & 0x3F) << 8) | Bytes[ReaderIndex + 1];
			ReaderIndex += 2;
			return (short)num2;
		}
		if (num == 255)
		{
			EnsureRead(3);
			var num3 = (Bytes[ReaderIndex + 1] << 8) | Bytes[ReaderIndex + 2];
			ReaderIndex += 3;
			return (short)num3;
		}
		throw new SerializationException();
	}

	/// <summary>
	/// 读取固定长度的短整型
	/// </summary>
	/// <returns>读取的短整型值</returns>
	public short ReadFshort()
	{
		EnsureRead(2);
		var result = (short)((Bytes[ReaderIndex + 1] << 8) | Bytes[ReaderIndex]);
		ReaderIndex += 2;
		return result;
	}

	/// <summary>
	/// 写入固定长度的短整型
	/// </summary>
	/// <param name="x">要写入的短整型值</param>
	public void WriteFshort(short x)
	{
		EnsureWrite(2);
		Bytes[WriterIndex] = (byte)x;
		Bytes[WriterIndex + 1] = (byte)(x >> 8);
		WriterIndex += 2;
	}

	/// <summary>
	/// 写入整型
	/// </summary>
	/// <param name="x">要写入的整型值</param>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void WriteInt(int x)
	{
		WriteUint((uint)x);
	}

	/// <summary>
	/// 读取整型
	/// </summary>
	/// <returns>读取的整型值</returns>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int ReadInt()
	{
		return (int)ReadUint();
	}

	/// <summary>
	/// 写入无符号整型
	/// </summary>
	/// <param name="x">要写入的无符号整型值</param>
	public void WriteUint(uint x)
	{
		if (x < 128)
		{
			EnsureWrite(1);
			Bytes[WriterIndex++] = (byte)x;
		}
		else if (x < 16384)
		{
			EnsureWrite(2);
			Bytes[WriterIndex + 1] = (byte)x;
			Bytes[WriterIndex] = (byte)((x >> 8) | 0x80);
			WriterIndex += 2;
		}
		else if (x < 2097152)
		{
			EnsureWrite(3);
			Bytes[WriterIndex + 2] = (byte)x;
			Bytes[WriterIndex + 1] = (byte)(x >> 8);
			Bytes[WriterIndex] = (byte)((x >> 16) | 0xC0);
			WriterIndex += 3;
		}
		else if (x < 268435456)
		{
			EnsureWrite(4);
			Bytes[WriterIndex + 3] = (byte)x;
			Bytes[WriterIndex + 2] = (byte)(x >> 8);
			Bytes[WriterIndex + 1] = (byte)(x >> 16);
			Bytes[WriterIndex] = (byte)((x >> 24) | 0xE0);
			WriterIndex += 4;
		}
		else
		{
			EnsureWrite(5);
			Bytes[WriterIndex] = 240;
			Bytes[WriterIndex + 4] = (byte)x;
			Bytes[WriterIndex + 3] = (byte)(x >> 8);
			Bytes[WriterIndex + 2] = (byte)(x >> 16);
			Bytes[WriterIndex + 1] = (byte)(x >> 24);
			WriterIndex += 5;
		}
	}

	/// <summary>
	/// 读取无符号整型
	/// </summary>
	/// <returns>读取的无符号整型值</returns>
	public uint ReadUint()
	{
		EnsureRead(1);
		uint num = Bytes[ReaderIndex];
		if (num < 128)
		{
			ReaderIndex++;
			return num;
		}
		if (num < 192)
		{
			EnsureRead(2);
			uint result = ((num & 0x3F) << 8) | Bytes[ReaderIndex + 1];
			ReaderIndex += 2;
			return result;
		}
		if (num < 224)
		{
			EnsureRead(3);
			uint result2 = ((num & 0x1F) << 16) | (uint)(Bytes[ReaderIndex + 1] << 8) | Bytes[ReaderIndex + 2];
			ReaderIndex += 3;
			return result2;
		}
		if (num < 240)
		{
			EnsureRead(4);
			uint result3 = ((num & 0xF) << 24) | (uint)(Bytes[ReaderIndex + 1] << 16) | (uint)(Bytes[ReaderIndex + 2] << 8) | Bytes[ReaderIndex + 3];
			ReaderIndex += 4;
			return result3;
		}
		EnsureRead(5);
		var result4 = (Bytes[ReaderIndex + 1] << 24) | (Bytes[ReaderIndex + 2] << 16) | (Bytes[ReaderIndex + 3] << 8) | Bytes[ReaderIndex + 4];
		ReaderIndex += 5;
		return (uint)result4;
	}

	/// <summary>
	/// 按旧格式把长度标记放在低位，后续字节从低到高写入。
	/// </summary>
	/// <param name="x">需要保留全部 32 位的无符号整数。</param>
	public void WriteUint_Unsafe(uint x)
	{
		var width = GetUintWidth(x);
		EnsureWrite(width);

		// 五字节格式需要 37 位，先扩大再移位才能保留最高位。
		var encoded = ((ulong)x << width) | ((1UL << (width - 1)) - 1);
		for (var i = 0; i < width; i++)
		{
			Bytes[WriterIndex++] = (byte)encoded;
			encoded >>= 8;
		}
	}

	/// <summary>
	/// 按低位长度标记读取旧格式整数，不能读入下一个字段的字节。
	/// </summary>
	/// <returns>去掉长度标记后的无符号整数。</returns>
	public uint ReadUint_Unsafe()
	{
		EnsureRead(1);
		var width = Math.Min(BitOperations.TrailingZeroCount(~(uint)Bytes[ReaderIndex]) + 1, 5);
		EnsureRead(width);

		var encoded = 0UL;
		for (var i = 0; i < width; i++)
		{
			encoded |= (ulong)Bytes[ReaderIndex++] << (i * 8);
		}

		return (uint)(encoded >> width);
	}

	/// <summary>
	/// 前四档每个字节可多存七位，超出后使用独立标记字节加四字节原值。
	/// </summary>
	/// <param name="value">待编码的无符号整数。</param>
	/// <returns>含长度标记的总字节数。</returns>
	private static int GetUintWidth(uint value) => value switch
	{
		< 1u << 7  => 1,
		< 1u << 14 => 2,
		< 1u << 21 => 3,
		< 1u << 28 => 4,
		_          => 5
	};

	/// <summary>
	/// 读取固定长度的整型
	/// </summary>
	/// <returns>读取的整型值</returns>
	public int ReadFint()
	{
		EnsureRead(sizeof(int));
		var result = BinaryPrimitives.ReadInt32LittleEndian(Bytes.AsSpan(ReaderIndex));
		ReaderIndex += sizeof(int);
		return result;
	}

	/// <summary>
	/// 写入固定长度的整型
	/// </summary>
	/// <param name="x">要写入的整型值</param>
	public void WriteFint(int x)
	{
		EnsureWrite(sizeof(int));
		BinaryPrimitives.WriteInt32LittleEndian(Bytes.AsSpan(WriterIndex), x);
		WriterIndex += sizeof(int);
	}

	/// <summary>
	/// 安全地读取固定长度的整型
	/// </summary>
	/// <returns>读取的整型值</returns>
	public int ReadFint_Safe() => ReadFint();

	/// <summary>
	/// 安全地写入固定长度的整型
	/// </summary>
	/// <param name="x">要写入的整型值</param>
	public void WriteFint_Safe(int x) => WriteFint(x);

	/// <summary>
	/// 写入长整型
	/// </summary>
	/// <param name="x">要写入的长整型值</param>
	public void WriteLong(long x)
	{
		WriteUlong((ulong)x);
	}

	/// <summary>
	/// 读取长整型
	/// </summary>
	/// <returns>读取的长整型值</returns>
	public long ReadLong()
	{
		return (long)ReadUlong();
	}

	/// <summary>
	/// 将浮点数作为长整型写入
	/// </summary>
	/// <param name="x">要写入的浮点数</param>
	public void WriteNumberAsLong(double x)
	{
		WriteLong((long)x);
	}

	/// <summary>
	/// 读取长整型并转换为浮点数
	/// </summary>
	/// <returns>读取的浮点数</returns>
	public double ReadLongAsNumber()
	{
		return ReadLong();
	}

	/// <summary>
	/// 使用配置表的变长大端格式。七字节档沿用旧写入器的 45 位分界。
	/// </summary>
	/// <param name="x">已处理符号位的长整数。</param>
	private void WriteUlong(ulong x)
	{
		if (x < 1UL << 28)
		{
			WriteUint((uint)x);
			return;
		}

		var width = x switch
		{
			< 1UL << 35 => 5,
			< 1UL << 42 => 6,
			< 1UL << 45 => 7,
			< 1UL << 56 => 8,
			_           => 9
		};
		EnsureWrite(width);

		// 首字节连续的高位一标记尾随字节数，其余位装入整数高位。
		for (var i = width - 1; i > 0; i--)
		{
			Bytes[WriterIndex + i] = (byte)x;
			x >>= 8;
		}

		Bytes[WriterIndex] = (byte)(x | (0xFF00UL >> (width - 1)));
		WriterIndex += width;
	}

	/// <summary>
	/// 读取一至九字节的变长无符号整数，首字节全为一时再读完整八字节。
	/// </summary>
	/// <returns>保留原始位模式的无符号长整数。</returns>
	public ulong ReadUlong()
	{
		EnsureRead(1);
		var first = Bytes[ReaderIndex];
		if (first < 0xF0) return ReadUint();

		var width = GetEncodedWidth(first);
		EnsureRead(width);
		var value = (ulong)(first & (byte.MaxValue >> width));
		for (var i = 1; i < width; i++)
		{
			value = (value << 8) | Bytes[ReaderIndex + i];
		}

		ReaderIndex += width;
		return value;
	}

	/// <summary>
	/// 按首字节从最高位开始连续的一计算变长整数宽度。
	/// </summary>
	/// <param name="first">包含长度标记的首字节。</param>
	/// <returns>首字节和后续数据合计占用的字节数。</returns>
	private static int GetEncodedWidth(byte first) => BitOperations.LeadingZeroCount(~((uint)first << 24)) + 1;

	/// <summary>
	/// 按小端顺序写入固定八字节的长整数。
	/// </summary>
	/// <param name="x">要写入的长整型值</param>
	public void WriteFlong(long x)
	{
		EnsureWrite(sizeof(long));
		BinaryPrimitives.WriteInt64LittleEndian(Bytes.AsSpan(WriterIndex), x);
		WriterIndex += sizeof(long);
	}

	/// <summary>
	/// 按小端顺序读取固定八字节的长整数。
	/// </summary>
	/// <returns>读取的长整型值</returns>
	public long ReadFlong()
	{
		EnsureRead(sizeof(long));
		var result = BinaryPrimitives.ReadInt64LittleEndian(Bytes.AsSpan(ReaderIndex));
		ReaderIndex += sizeof(long);
		return result;
	}
}
