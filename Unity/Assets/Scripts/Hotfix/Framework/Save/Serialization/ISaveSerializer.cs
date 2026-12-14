using System;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档序列化器：把客户端数据对象转成字节载荷，或从字节载荷还原。
	/// </summary>
	public interface ISaveSerializer
	{
		/// <summary>
		/// 按对象的运行时类型序列化为字节载荷。
		/// </summary>
		/// <param name="value">待序列化的对象。</param>
		/// <returns>序列化后的字节载荷。</returns>
		byte[] Serialize(object value);

		/// <summary>
		/// 从字节载荷反序列化为指定类型；载荷为空时返回新实例。
		/// </summary>
		/// <param name="payload">字节载荷。</param>
		/// <typeparam name="T">目标数据类型。</typeparam>
		/// <returns>反序列化得到的对象实例。</returns>
		T Deserialize<T>(byte[] payload) where T : class, new();
	}
}
