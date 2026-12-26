using System;
using System.Globalization;
using System.Runtime.CompilerServices;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 管理配置二进制数据的缓冲区、读写位置和未读内容。
/// </summary>
public sealed partial class ByteBuf : ICloneable, IEquatable<ByteBuf>
{
	/// <summary>
	/// 调用 Release 时把当前缓冲区交还给创建方。
	/// </summary>
	private readonly Action<ByteBuf> m_releaser;

	/// <summary>
	/// 最小容量
	/// </summary>
	private const int MIN_CAPACITY = 16;

	/// <summary>
	/// 当前读取位置
	/// </summary>
	public int ReaderIndex { get; set; }

	/// <summary>
	/// 当前写入位置
	/// </summary>
	public int WriterIndex { get; set; }

	/// <summary>
	/// 缓冲区容量
	/// </summary>
	public int Capacity => Bytes.Length;

	/// <summary>
	/// 当前数据大小
	/// </summary>
	public int Size => WriterIndex - ReaderIndex;

	/// <summary>
	/// 缓冲区是否为空
	/// </summary>
	public bool Empty => WriterIndex <= ReaderIndex;

	/// <summary>
	/// 缓冲区是否非空
	/// </summary>
	public bool NotEmpty => WriterIndex > ReaderIndex;

	/// <summary>
	/// 内部字节数组
	/// </summary>
	public byte[] Bytes { get; private set; }

	/// <summary>
	/// 剩余可读取的字节数
	/// </summary>
	public int Remaining => WriterIndex - ReaderIndex;

	/// <summary>
	/// 无需移动未读区或扩容即可追加的字节数。
	/// </summary>
	public int NotCompactWritable => Capacity - WriterIndex;

	/// <summary>
	/// 可选的 UTF-8 字符串读取器，参数依次为字节数组、起点和长度。
	/// </summary>
	public static Func<byte[], int, int, string> StringCacheFinder { get; set; }

	/// <summary>
	/// 默认构造函数,创建一个空的字节缓冲区
	/// </summary>
	public ByteBuf() : this(0) { }

	/// <summary>
	/// 使用指定容量创建字节缓冲区
	/// </summary>
	/// <param name="capacity">初始容量</param>
	public ByteBuf(int capacity)
	{
		Bytes = capacity > 0 ? new byte[capacity] : Array.Empty<byte>();
	}

	/// <summary>
	/// 使用指定字节数组创建字节缓冲区
	/// </summary>
	/// <param name="bytes">字节数组</param>
	public ByteBuf(byte[] bytes) : this(bytes, 0, bytes.Length) { }

	/// <summary>
	/// 使用指定字节数组和读写位置创建字节缓冲区
	/// </summary>
	/// <param name="bytes">字节数组</param>
	/// <param name="readIndex">读取位置</param>
	/// <param name="writeIndex">写入位置</param>
	public ByteBuf(byte[] bytes, int readIndex, int writeIndex)
	{
		Replace(bytes, readIndex, writeIndex);
	}

	/// <summary>
	/// 使用指定容量和释放器创建字节缓冲区
	/// </summary>
	/// <param name="capacity">初始容量</param>
	/// <param name="releaser">释放器委托</param>
	public ByteBuf(int capacity, Action<ByteBuf> releaser)
		: this(capacity)
	{
		m_releaser = releaser;
	}

	/// <summary>
	/// 包装字节数组为ByteBuf
	/// </summary>
	/// <param name="bytes">要包装的字节数组</param>
	/// <returns>包装后的ByteBuf对象</returns>
	public static ByteBuf Wrap(byte[] bytes)
	{
		return new ByteBuf(bytes, 0, bytes.Length);
	}

	/// <summary>
	/// 替换内部字节数组
	/// </summary>
	/// <param name="bytes">新的字节数组</param>
	public void Replace(byte[] bytes)
	{
		Replace(bytes, 0, bytes.Length);
	}

	/// <summary>
	/// 替换内部字节数组并指定读写位置
	/// </summary>
	/// <param name="bytes">新的字节数组</param>
	/// <param name="beginPos">起始位置</param>
	/// <param name="endPos">结束位置</param>
	public void Replace(byte[] bytes, int beginPos, int endPos)
	{
		Bytes = bytes;
		ReaderIndex = beginPos;
		WriterIndex = endPos;
	}

	/// <summary>
	/// 增加写入位置
	/// </summary>
	/// <param name="add">增加的值</param>
	public void AddWriteIndex(int add)
	{
		WriterIndex += add;
	}

	/// <summary>
	/// 增加读取位置
	/// </summary>
	/// <param name="add">增加的值</param>
	public void AddReadIndex(int add)
	{
		ReaderIndex += add;
	}

	/// <summary>
	/// 复制当前数据
	/// </summary>
	/// <returns>复制的字节数组</returns>
	public byte[] CopyData()
	{
		return Remaining > 0 ? Bytes.AsSpan(ReaderIndex, Remaining).ToArray() : Array.Empty<byte>();
	}

	/// <summary>
	/// 丢弃已读取的字节
	/// </summary>
	public void DiscardReadBytes()
	{
		WriterIndex -= ReaderIndex;
		Array.Copy(Bytes, ReaderIndex, Bytes, 0, WriterIndex);
		ReaderIndex = 0;
	}

	/// <summary>
	/// 写入字节数组(不写入大小)
	/// </summary>
	/// <param name="bs">要写入的字节数组</param>
	public void WriteBytesWithoutSize(byte[] bs)
	{
		WriteBytesWithoutSize(bs, 0, bs.Length);
	}

	/// <summary>
	/// 写入字节数组的指定部分(不写入大小)
	/// </summary>
	/// <param name="bs">要写入的字节数组</param>
	/// <param name="offset">起始偏移</param>
	/// <param name="len">长度</param>
	public void WriteBytesWithoutSize(byte[] bs, int offset, int len)
	{
		EnsureWrite(len);
		Buffer.BlockCopy(bs, offset, Bytes, WriterIndex, len);
		WriterIndex += len;
	}

	/// <summary>
	/// 清空缓冲区
	/// </summary>
	public void Clear()
	{
		ReaderIndex = 0;
		WriterIndex = 0;
	}

	/// <summary>
	/// 优先把未读内容移到开头，容量仍不足时再按倍数扩容。
	/// </summary>
	/// <param name="size">要在未读数据之后追加的字节数。</param>
	private void MakeRoom(int size)
	{
		var required = checked(Remaining + size);
		if (required <= Capacity)
		{
			DiscardReadBytes();
			return;
		}

		var capacity = Math.Max(Capacity, MIN_CAPACITY);
		while (capacity < required)
		{
			capacity = capacity > Array.MaxLength / 2 ? required : capacity * 2;
		}

		var buffer = new byte[capacity];
		Buffer.BlockCopy(Bytes, ReaderIndex, buffer, 0, Remaining);
		Bytes       = buffer;
		WriterIndex = Remaining;
		ReaderIndex = 0;
	}

	/// <summary>
	/// 确保有足够的写入空间
	/// </summary>
	/// <param name="size">需要的空间大小</param>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void EnsureWrite(int size)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(size);
		if (size > NotCompactWritable) MakeRoom(size);
	}

	/// <summary>
	/// 完整读取一个值前确认数据齐全，避免推进到未写入的区域。
	/// </summary>
	/// <param name="size">本次读取占用的字节数。</param>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void EnsureRead(int size)
	{
		if (!CanRead(size))
		{
			throw new SerializationException();
		}
	}

	/// <summary>
	/// 不移动读指针，检查未读数据能否满足请求。
	/// </summary>
	/// <param name="size">将要读取的字节数。</param>
	/// <returns>长度非负且未超出未读范围时为真。</returns>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool CanRead(int size)
	{
		return size >= 0 && size <= Remaining;
	}

	/// <summary>
	/// 将未读字节转换为点分两位十六进制文本。
	/// </summary>
	/// <returns>字符串</returns>
	public override string ToString()
	{
		var array = new string[WriterIndex - ReaderIndex];
		for (var i = ReaderIndex; i < WriterIndex; i++)
		{
			array[i - ReaderIndex] = Bytes[i].ToString("X2");
		}
		return string.Join(".", array);
	}

	/// <summary>
	/// 比较是否相等
	/// </summary>
	/// <param name="obj">要比较的对象</param>
	/// <returns>是否相等</returns>
	public override bool Equals(object obj)
	{
		return obj is ByteBuf other && Equals(other);
	}

	/// <summary>
	/// 比较是否相等
	/// </summary>
	/// <param name="other">要比较的对象</param>
	/// <returns>是否相等</returns>
	public bool Equals(ByteBuf other)
	{
		return other != null && Size == other.Size &&
		       Bytes.AsSpan(ReaderIndex, Size).SequenceEqual(other.Bytes.AsSpan(other.ReaderIndex, Size));
	}

	/// <summary>
	/// 复制未读字节，新旧缓冲区不共享可写数组。
	/// </summary>
	/// <returns>克隆的对象</returns>
	public object Clone()
	{
		return new ByteBuf(CopyData());
	}

	/// <summary>
	/// 从字符串创建字节缓冲区
	/// </summary>
	/// <param name="value">点分两位十六进制文本，例如 10.FF。空串表示没有数据。</param>
	/// <returns>字节缓冲区</returns>
	public static ByteBuf FromString(string value)
	{
		ArgumentNullException.ThrowIfNull(value);
		if (value.Length == 0) return new ByteBuf();

		var bytes = new byte[(value.Length + 1) / 3];
		if (value.Length != bytes.Length * 3 - 1)
		{
			throw new FormatException("[ByteBuf] 每个字节应由两位十六进制数字表示。");
		}

		for (var i = 0; i < bytes.Length; i++)
		{
			var offset = i * 3;
			if (i > 0 && value[offset - 1] != '.')
			{
				throw new FormatException("[ByteBuf] 字节之间应使用点分隔。");
			}
			bytes[i] = byte.Parse(value.AsSpan(offset, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
		}

		return new ByteBuf(bytes);
	}

	/// <summary>
	/// 获取哈希码
	/// </summary>
	/// <returns>哈希码</returns>
	public override int GetHashCode()
	{
		var num = 17;
		for (var i = ReaderIndex; i < WriterIndex; i++)
		{
			num = num * 23 + Bytes[i];
		}
		return num;
	}

	/// <summary>
	/// 通知创建方回收当前缓冲区。
	/// </summary>
	public void Release()
	{
		m_releaser?.Invoke(this);
	}
}
