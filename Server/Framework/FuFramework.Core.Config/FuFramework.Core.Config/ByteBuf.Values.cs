using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 读写基础值、字符串、字节数组和向量矩阵。
/// </summary>
public sealed partial class ByteBuf
{
	/// <summary>
	/// 追加一个字节
	/// </summary>
	/// <param name="x">要追加的字节</param>
	public void Append(byte x)
	{
		WriteByte(x);
	}

	/// <summary>
	/// 写入布尔值
	/// </summary>
	/// <param name="b">要写入的布尔值</param>
	public void WriteBool(bool b)
	{
		WriteByte(b ? (byte)1 : (byte)0);
	}

	/// <summary>
	/// 读取布尔值
	/// </summary>
	/// <returns>读取的布尔值</returns>
	public bool ReadBool()
	{
		EnsureRead(1);
		return Bytes[ReaderIndex++] != 0;
	}

	/// <summary>
	/// 写入字节
	/// </summary>
	/// <param name="x">要写入的字节</param>
	public void WriteByte(byte x)
	{
		EnsureWrite(1);
		Bytes[WriterIndex++] = x;
	}

	/// <summary>
	/// 读取字节
	/// </summary>
	/// <returns>读取的字节</returns>
	public byte ReadByte()
	{
		EnsureRead(1);
		return Bytes[ReaderIndex++];
	}

	/// <summary>
	/// 写入浮点数
	/// </summary>
	/// <param name="x">要写入的浮点数</param>
	public void WriteFloat(float x)
	{
		EnsureWrite(sizeof(float));
		BinaryPrimitives.WriteSingleLittleEndian(Bytes.AsSpan(WriterIndex), x);
		WriterIndex += sizeof(float);
	}

	/// <summary>
	/// 读取浮点数
	/// </summary>
	/// <returns>读取的浮点数</returns>
	public float ReadFloat()
	{
		EnsureRead(sizeof(float));
		var result = BinaryPrimitives.ReadSingleLittleEndian(Bytes.AsSpan(ReaderIndex));
		ReaderIndex += sizeof(float);
		return result;
	}

	/// <summary>
	/// 写入双精度浮点数
	/// </summary>
	/// <param name="x">要写入的双精度浮点数</param>
	public void WriteDouble(double x)
	{
		EnsureWrite(sizeof(double));
		BinaryPrimitives.WriteDoubleLittleEndian(Bytes.AsSpan(WriterIndex), x);
		WriterIndex += sizeof(double);
	}

	/// <summary>
	/// 读取双精度浮点数
	/// </summary>
	/// <returns>读取的双精度浮点数</returns>
	public double ReadDouble()
	{
		EnsureRead(sizeof(double));
		var result = BinaryPrimitives.ReadDoubleLittleEndian(Bytes.AsSpan(ReaderIndex));
		ReaderIndex += sizeof(double);
		return result;
	}

	/// <summary>
	/// 写入大小
	/// </summary>
	/// <param name="n">要写入的大小</param>
	public void WriteSize(int n)
	{
		WriteUint((uint)n);
	}

	/// <summary>
	/// 读取大小
	/// </summary>
	/// <returns>读取的大小</returns>
	public int ReadSize()
	{
		return (int)ReadUint();
	}

	/// <summary>
	/// 写入有符号整型
	/// </summary>
	/// <param name="x">要写入的有符号整型值</param>
	public void WriteSint(int x)
	{
		WriteUint((uint)((x << 1) ^ (x >>> 31)));
	}

	/// <summary>
	/// 读取有符号整型
	/// </summary>
	/// <returns>读取的有符号整型值</returns>
	public int ReadSint()
	{
		uint num = ReadUint();
		return (int)((num >> 1) ^ ((num & 1) << 31));
	}

	/// <summary>
	/// 写入长整型
	/// </summary>
	/// <param name="x">要写入的长整型值</param>
	public void WriteSlong(long x)
	{
		WriteUlong((ulong)((x << 1) ^ (x >>> 63)));
	}

	/// <summary>
	/// 读取长整型
	/// </summary>
	/// <returns>读取的长整型值</returns>
	public long ReadSlong()
	{
		var num = ReadLong();
		return (num >>> 1) ^ ((num & 1) << 63);
	}

	/// <summary>
	/// 写入字符串
	/// </summary>
	/// <param name="x">要写入的字符串</param>
	public void WriteString(string x)
	{
		var num = ((x != null) ? Encoding.UTF8.GetByteCount(x) : 0);
		WriteSize(num);
		if (num > 0)
		{
			EnsureWrite(num);
			Encoding.UTF8.GetBytes(x, 0, x.Length, Bytes, WriterIndex);
			WriterIndex += num;
		}
	}

	/// <summary>
	/// 读取字符串
	/// </summary>
	/// <returns>读取的字符串</returns>
	public string ReadString()
	{
		var num = ReadSize();
		if (num > 0)
		{
			EnsureRead(num);
			var result = ((StringCacheFinder != null) ? StringCacheFinder(Bytes, ReaderIndex, num) : Encoding.UTF8.GetString(Bytes, ReaderIndex, num));
			ReaderIndex += num;
			return result;
		}
		return string.Empty;
	}

	/// <summary>
	/// 写入字节数组
	/// </summary>
	/// <param name="x">要写入的字节数组</param>
	public void WriteBytes(byte[] x)
	{
		var num = ((x != null) ? x.Length : 0);
		WriteSize(num);
		if (num > 0)
		{
			EnsureWrite(num);
			x.CopyTo(Bytes, WriterIndex);
			WriterIndex += num;
		}
	}

	/// <summary>
	/// 读取字节数组
	/// </summary>
	/// <returns>读取的字节数组</returns>
	public byte[] ReadBytes()
	{
		var num = ReadSize();
		if (num > 0)
		{
			EnsureRead(num);
			var array = new byte[num];
			Buffer.BlockCopy(Bytes, ReaderIndex, array, 0, num);
			ReaderIndex += num;
			return array;
		}
		return Array.Empty<byte>();
	}

	/// <summary>
	/// 写入复数
	/// </summary>
	/// <param name="x">要写入的复数</param>
	public void WriteComplex(Complex x)
	{
		WriteDouble(x.Real);
		WriteDouble(x.Imaginary);
	}

	/// <summary>
	/// 读取复数
	/// </summary>
	/// <returns>读取的复数</returns>
	public Complex ReadComplex()
	{
		var real = ReadDouble();
		var imaginary = ReadDouble();
		return new Complex(real, imaginary);
	}

	/// <summary>
	/// 写入二维向量
	/// </summary>
	/// <param name="x">要写入的二维向量</param>
	public void WriteVector2(Vector2 x)
	{
		WriteFloat(x.X);
		WriteFloat(x.Y);
	}

	/// <summary>
	/// 读取二维向量
	/// </summary>
	/// <returns>读取的二维向量</returns>
	public Vector2 ReadVector2()
	{
		var x = ReadFloat();
		var y = ReadFloat();
		return new Vector2(x, y);
	}

	/// <summary>
	/// 写入三维向量
	/// </summary>
	/// <param name="x">要写入的三维向量</param>
	public void WriteVector3(Vector3 x)
	{
		WriteFloat(x.X);
		WriteFloat(x.Y);
		WriteFloat(x.Z);
	}

	/// <summary>
	/// 读取三维向量
	/// </summary>
	/// <returns>读取的三维向量</returns>
	public Vector3 ReadVector3()
	{
		var x = ReadFloat();
		var y = ReadFloat();
		var z = ReadFloat();
		return new Vector3(x, y, z);
	}

	/// <summary>
	/// 写入四维向量
	/// </summary>
	/// <param name="x">要写入的四维向量</param>
	public void WriteVector4(Vector4 x)
	{
		WriteFloat(x.X);
		WriteFloat(x.Y);
		WriteFloat(x.Z);
		WriteFloat(x.W);
	}

	/// <summary>
	/// 读取四维向量
	/// </summary>
	/// <returns>读取的四维向量</returns>
	public Vector4 ReadVector4()
	{
		var x = ReadFloat();
		var y = ReadFloat();
		var z = ReadFloat();
		var w = ReadFloat();
		return new Vector4(x, y, z, w);
	}

	/// <summary>
	/// 写入四元数
	/// </summary>
	/// <param name="x">要写入的四元数</param>
	public void WriteQuaternion(Quaternion x)
	{
		WriteFloat(x.X);
		WriteFloat(x.Y);
		WriteFloat(x.Z);
		WriteFloat(x.W);
	}

	/// <summary>
	/// 读取四元数
	/// </summary>
	/// <returns>读取的四元数</returns>
	public Quaternion ReadQuaternion()
	{
		var x = ReadFloat();
		var y = ReadFloat();
		var z = ReadFloat();
		var w = ReadFloat();
		return new Quaternion(x, y, z, w);
	}

	/// <summary>
	/// 写入4x4矩阵
	/// </summary>
	/// <param name="x">要写入的4x4矩阵</param>
	public void WriteMatrix4x4(Matrix4x4 x)
	{
		WriteFloat(x.M11);
		WriteFloat(x.M12);
		WriteFloat(x.M13);
		WriteFloat(x.M14);
		WriteFloat(x.M21);
		WriteFloat(x.M22);
		WriteFloat(x.M23);
		WriteFloat(x.M24);
		WriteFloat(x.M31);
		WriteFloat(x.M32);
		WriteFloat(x.M33);
		WriteFloat(x.M34);
		WriteFloat(x.M41);
		WriteFloat(x.M42);
		WriteFloat(x.M43);
		WriteFloat(x.M44);
	}

	/// <summary>
	/// 读取4x4矩阵
	/// </summary>
	/// <returns>读取的4x4矩阵</returns>
	public Matrix4x4 ReadMatrix4x4()
	{
		var m = ReadFloat();
		var m2 = ReadFloat();
		var m3 = ReadFloat();
		var m4 = ReadFloat();
		var m5 = ReadFloat();
		var m6 = ReadFloat();
		var m7 = ReadFloat();
		var m8 = ReadFloat();
		var m9 = ReadFloat();
		var m10 = ReadFloat();
		var m11 = ReadFloat();
		var m12 = ReadFloat();
		var m13 = ReadFloat();
		var m14 = ReadFloat();
		var m15 = ReadFloat();
		var m16 = ReadFloat();
		return new Matrix4x4(m, m2, m3, m4, m5, m6, m7, m8, m9, m10, m11, m12, m13, m14, m15, m16);
	}
}
