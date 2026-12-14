using System;
using System.IO;
using ProtoBuf;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 基于 protobuf-net 的存档序列化器。
	/// 序列化按对象的运行时类型进行（而非编译期 object 类型），避免以 object 序列化导致字段丢失。
	/// </summary>
	public sealed class ProtobufSaveSerializer : ISaveSerializer
	{
		/// <summary>
		/// 按对象的运行时类型序列化为字节载荷。
		/// </summary>
		/// <param name="value">待序列化的对象。</param>
		/// <returns>序列化后的字节载荷；value 为 null 时返回空数组。</returns>
		public byte[] Serialize(object value)
		{
			if (value == null)
				return Array.Empty<byte>();

			using (var stream = new MemoryStream())
			{
				// NonGeneric 内部取 value.GetType()，按运行时类型序列化
				Serializer.NonGeneric.Serialize(stream, value);
				return stream.ToArray();
			}
		}

		/// <summary>
		/// 从字节载荷反序列化为指定类型；载荷为空时返回新实例。
		/// </summary>
		/// <param name="payload">字节载荷。</param>
		/// <typeparam name="T">目标数据类型。</typeparam>
		/// <returns>反序列化得到的对象实例。</returns>
		public T Deserialize<T>(byte[] payload) where T : class, new()
		{
			if (payload == null || payload.Length == 0)
				return new T();

			using (var stream = new MemoryStream(payload))
			{
				return Serializer.Deserialize<T>(stream);
			}
		}
	}
}
