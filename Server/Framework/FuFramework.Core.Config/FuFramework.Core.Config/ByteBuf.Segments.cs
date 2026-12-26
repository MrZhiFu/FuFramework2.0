using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 处理带长度前缀的缓冲区、标签和嵌套数据段。
/// </summary>
public sealed partial class ByteBuf
{
	/// <summary>
	/// 跳过字节
	/// </summary>
	internal void SkipBytes()
	{
		var num = ReadSize();
		EnsureRead(num);
		ReaderIndex += num;
	}

	/// <summary>
	/// 写入字节缓冲区
	/// </summary>
	/// <param name="o">要写入的字节缓冲区</param>
	public void WriteByteBufWithSize(ByteBuf o)
	{
		var size = o.Size;
		if (size > 0)
		{
			WriteSize(size);
			WriteBytesWithoutSize(o.Bytes, o.ReaderIndex, size);
		}
		else
		{
			WriteByte(0);
		}
	}

	/// <summary>
	/// 写入字节缓冲区
	/// </summary>
	/// <param name="o">要写入的字节缓冲区</param>
	public void WriteByteBufWithoutSize(ByteBuf o)
	{
		var size = o.Size;
		if (size > 0)
		{
			WriteBytesWithoutSize(o.Bytes, o.ReaderIndex, size);
		}
	}

	/// <summary>
	/// 尝试读取字节
	/// </summary>
	/// <param name="x">要读取的字节</param>
	/// <returns>是否成功读取</returns>
	public bool TryReadByte(out byte x)
	{
		if (CanRead(1))
		{
			x = Bytes[ReaderIndex++];
			return true;
		}
		x = 0;
		return false;
	}

	/// <summary>
	/// 检查长度前缀和正文，完整时让目标缓冲区共享原数组；失败时保留读位置。
	/// </summary>
	/// <param name="maxSize">允许的最大正文字节数，不含长度前缀。</param>
	/// <param name="inplaceTempBody">成功时指向原数组中正文的缓冲区。</param>
	/// <returns>成功、输入尚未收齐或长度超过限制。</returns>
	public EDeserializeError TryDeserializeInplaceByteBuf(int maxSize, ByteBuf inplaceTempBody)
	{
		if (!CanRead(1)) return EDeserializeError.NOT_ENOUGH;
		var width = GetEncodedWidth(Bytes[ReaderIndex]);
		if (width > 4) return EDeserializeError.EXCEED_SIZE;
		if (!CanRead(width)) return EDeserializeError.NOT_ENOUGH;

		var start = ReaderIndex;
		var size = ReadSize();
		if (size > maxSize || !CanRead(size))
		{
			ReaderIndex = start;
			return size > maxSize ? EDeserializeError.EXCEED_SIZE : EDeserializeError.NOT_ENOUGH;
		}

		var end = ReaderIndex + size;
		inplaceTempBody.Replace(Bytes, ReaderIndex, end);
		ReaderIndex = end;
		return EDeserializeError.OK;
	}

	/// <summary>
	/// 写入原始标签
	/// </summary>
	/// <param name="b1">要写入的标签</param>
	public void WriteRawTag(byte b1)
	{
		EnsureWrite(1);
		Bytes[WriterIndex++] = b1;
	}

	/// <summary>
	/// 写入原始标签
	/// </summary>
	/// <param name="b1">要写入的标签</param>
	/// <param name="b2">要写入的标签</param>
	public void WriteRawTag(byte b1, byte b2)
	{
		EnsureWrite(2);
		Bytes[WriterIndex] = b1;
		Bytes[WriterIndex + 1] = b2;
		WriterIndex += 2;
	}

	/// <summary>
	/// 写入原始标签
	/// </summary>
	/// <param name="b1">要写入的标签</param>
	/// <param name="b2">要写入的标签</param>
	/// <param name="b3">要写入的标签</param>
	public void WriteRawTag(byte b1, byte b2, byte b3)
	{
		EnsureWrite(3);
		Bytes[WriterIndex] = b1;
		Bytes[WriterIndex + 1] = b2;
		Bytes[WriterIndex + 2] = b3;
		WriterIndex += 3;
	}

	/// <summary>
	/// 预留段长度前缀的首字节，开始追加正文。
	/// </summary>
	/// <param name="oldSize">调用 BeginWriteSegment 前未读数据的字节数</param>
	public void BeginWriteSegment(out int oldSize)
	{
		oldSize = Size;
		EnsureWrite(1);
		WriterIndex++;
	}

	/// <summary>
	/// 回填长度，保持段在数组中的总体顺序。
	/// </summary>
	/// <param name="oldSize">调用 BeginWriteSegment 前未读数据的字节数</param>
	public void EndWriteSegment(int oldSize)
	{
		var length = Size - oldSize - 1;
		var width = GetUintWidth((uint)length);
		if (width > 4) throw new SerializationException("[ByteBuf] 段长度超出四字节前缀的范围。");

		// 扩容可能移动未读区。按新位置回填，将被前缀占用的正文移到段尾。
		EnsureWrite(width - 1);
		var header = ReaderIndex + oldSize;
		Array.Copy(Bytes, header + 1, Bytes, WriterIndex, width - 1);
		var end = WriterIndex + width - 1;
		WriterIndex = header;
		WriteSize(length);
		WriterIndex = end;
	}

	/// <summary>
	/// 在原数组中还原一段正文并跳过该段。
	/// </summary>
	/// <param name="startIndex">开始索引</param>
	/// <param name="segmentSize">段大小</param>
	public void ReadSegment(out int startIndex, out int segmentSize)
	{
		EnsureRead(1);
		var width = GetEncodedWidth(Bytes[ReaderIndex]);
		if (width > 4) throw new SerializationException("[ByteBuf] 段长度前缀超过四字节。");

		startIndex  = ReaderIndex + 1;
		segmentSize = ReadSize();
		EnsureRead(segmentSize);

		// 与写入时的移位对应，把段尾保存的正文还原到长度标记之后。
		Array.Copy(Bytes, startIndex + segmentSize, Bytes, startIndex, width - 1);
		ReaderIndex += segmentSize;
	}

	/// <summary>
	/// 让目标缓冲区共享原数组中的当前段。
	/// </summary>
	/// <param name="buf">接收正文范围的目标缓冲区。</param>
	public void ReadSegment(ByteBuf buf)
	{
		ReadSegment(out var startIndex, out var segmentSize);
		buf.Bytes = Bytes;
		buf.ReaderIndex = startIndex;
		buf.WriterIndex = startIndex + segmentSize;
	}

	/// <summary>
	/// 进入段
	/// </summary>
	/// <param name="saveState">段保存状态</param>
	public void EnterSegment(out SegmentSaveState saveState)
	{
		ReadSegment(out var startIndex, out var segmentSize);
		saveState = new SegmentSaveState(ReaderIndex, WriterIndex);
		ReaderIndex = startIndex;
		WriterIndex = startIndex + segmentSize;
	}

	/// <summary>
	/// 离开段
	/// </summary>
	/// <param name="saveState">段保存状态</param>
	public void LeaveSegment(SegmentSaveState saveState)
	{
		ReaderIndex = saveState.ReaderIndex;
		WriterIndex = saveState.WriterIndex;
	}
}
