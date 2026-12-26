using System;
using System.IO;
using ProtoBuf;
using ProtoBuf.Meta;

// ReSharper disable once CheckNamespace
namespace FuFramework.ProtoBuf.Net;

/// <summary>
/// 消息序列化帮助类
/// </summary>
public static class ProtoBufSerializerHelper
{
	/// <summary>
	/// 序列化对象
	/// </summary>
	/// <param name="value">要写成协议字节的对象。</param>
	/// <typeparam name="T">用于选择序列化规则的对象类型。</typeparam>
	/// <returns>按协议字段编号编码的字节数组。</returns>
	public static byte[] Serialize<T>(T value)
	{
		using MemoryStream memoryStream = new MemoryStream();
		Serializer.Serialize(memoryStream, value);
		return memoryStream.ToArray();
	}

	/// <summary>
	/// 注册类型
	/// </summary>
	/// <param name="type">要加入默认序列化模型的协议类型。</param>
	public static void Register(Type type)
	{
		RuntimeTypeModel.Default.Add(type, applyDefaultBehaviour: false);
	}

	/// <summary>
	/// 反序列化数据对象
	/// </summary>
	/// <param name="data">数据</param>
	/// <param name="type">对象类型</param>
	/// <returns>按指定运行时类型还原的对象。</returns>
	public static object Deserialize(byte[] data, Type type)
	{
		using MemoryStream source = new MemoryStream(data);
		return Serializer.Deserialize(type, source);
	}

	/// <summary>
	/// 反序列化数据对象
	/// </summary>
	/// <param name="data">数据内容</param>
	/// <typeparam name="T">目标类型</typeparam>
	/// <returns>还原出的目标对象，类型不匹配时返回空。</returns>
	public static T Deserialize<T>(byte[] data) where T : class, new()
	{
		using MemoryStream source = new MemoryStream(data);
		return Serializer.Deserialize(typeof(T), source) as T;
	}
}
