using System.Buffers.Binary;
using System.Text;

namespace FuFramework.Gateway;

/// <summary>
/// 当前外壳和鉴权消息只使用 varint 和长度分隔字段。校验后重新编码身份字段，
/// 避免客户端提交重复字段或让密钥进入 Game 的业务日志。
/// </summary>
internal static class Wire
{
	/// <summary>
	/// 读取一个不溢出的无符号变长整数。
	/// </summary>
	/// <param name="bytes">按消耗的字节数前移。</param>
	/// <returns>无符号整数。</returns>
	private static ulong Varint(ref ReadOnlySpan<byte> bytes)
	{
		ulong value = 0;
		for (int shift = 0; shift < 64; shift += 7)
		{
			if (bytes.IsEmpty) throw new InvalidDataException();
			byte b = bytes[0];
			bytes = bytes[1..];
			if (shift == 63 && b > 1) throw new InvalidDataException();
			value |= (ulong)(b & 127) << shift;
			if (b < 128) return value;
		}
		throw new InvalidDataException();
	}

	/// <summary>
	/// 查找一个唯一字段，PlayerList 例外，需逐个比对角色。
	/// </summary>
	/// <param name="source">余下的字段。</param>
	/// <param name="tag">目标编号。</param>
	/// <param name="binary">是否为字节字段。</param>
	/// <param name="number">标量值。</param>
	/// <param name="data">字节切片。</param>
	/// <returns>是否找到了字段。</returns>
	private static bool Find(ref ReadOnlySpan<byte> source, int tag, bool binary, out long number, out ReadOnlySpan<byte> data)
	{
		number = 0;
		data = default;
		while (!source.IsEmpty)
		{
			var key = Varint(ref source);
			if (key < 8 || key > uint.MaxValue) throw new InvalidDataException();
			var kind = key & 7;
			if (kind != 0 && kind != 2) throw new InvalidDataException();
			ulong value = Varint(ref source);
			ReadOnlySpan<byte> block = default;
			if (kind == 2)
			{
				if (value > (ulong)source.Length) throw new InvalidDataException();
				block = source[..(int)value];
				source = source[(int)value..];
			}
			if ((key >> 3) != (ulong)tag) continue;
			if (binary != (kind == 2)) throw new InvalidDataException();
			number = unchecked((long)value);
			data = block;
			return true;
		}
		return false;
	}

	/// <summary>
	/// 拒绝重复的标量，缺省与 protobuf 的零值语义一致。
	/// </summary>
	/// <param name="bytes">消息体。</param>
	/// <param name="tag">字段编号。</param>
	/// <returns>字段值或零。</returns>
	internal static long Number(ReadOnlySpan<byte> bytes, int tag)
	{
		Find(ref bytes, tag, false, out long n, out _);
		if (Find(ref bytes, tag, false, out _, out _)) throw new InvalidDataException();
		return n;
	}

	/// <summary>
	/// 返回唯一字节字段的副本，仅用于低频登录、建角、选角。
	/// </summary>
	/// <param name="bytes">消息体。</param>
	/// <param name="tag">字段编号。</param>
	/// <returns>字段内容或空数组。</returns>
	internal static byte[] Bytes(ReadOnlySpan<byte> bytes, int tag)
	{
		Find(ref bytes, tag, true, out _, out var block);
		if (Find(ref bytes, tag, true, out _, out _)) throw new InvalidDataException();
		return block.ToArray();
	}

	/// <summary>
	/// 从实际的账号角色列表核对角色归属。
	/// </summary>
	/// <param name="list">游戏服返回的账号角色列表。</param>
	/// <param name="role">申请进入的角色。</param>
	/// <returns>是否存在匹配的角色。</returns>
	internal static bool Owns(ReadOnlySpan<byte> list, long role)
	{
		if (Number(list, Limits.ERROR_TAG) != 0) return false;
		while (Find(ref list, 1, true, out _, out var player))
		{
			if (Number(player, 1) == role) return true;
		}
		return false;
	}

	/// <summary>
	/// 只接收原样的 ASCII 随机令牌。
	/// </summary>
	/// <param name="bytes">携带凭证的消息体。</param>
	/// <returns>访问凭证或一次性票据。</returns>
	internal static string Credential(ReadOnlySpan<byte> bytes)
	{
		var key = Bytes(bytes, Limits.AUTH_TAG);
		if (key.Length != Limits.KEY_BYTES * 2) throw new InvalidDataException();
		return Encoding.ASCII.GetString(key);
	}

	/// <summary>
	/// 将无符号整数写成标准 varint。
	/// </summary>
	/// <param name="output">输出消息。</param>
	/// <param name="value">要编码的整数。</param>
	private static void Write(Stream output, ulong value)
	{
		while (value >= 128)
		{
			output.WriteByte((byte)((value & 127) | 128));
			value >>= 7;
		}
		output.WriteByte((byte)value);
	}

	/// <summary>
	/// 追加字节字段。
	/// </summary>
	/// <param name="output">输出消息。</param>
	/// <param name="tag">字段编号。</param>
	/// <param name="data">字段内容。</param>
	private static void Append(Stream output, int tag, ReadOnlySpan<byte> data)
	{
		Write(output, (ulong)((tag << 3) | 2));
		Write(output, (ulong)data.Length);
		output.Write(data);
	}

	/// <summary>
	/// 生成 MessageHttpObject，完整保留请求号。
	/// </summary>
	/// <param name="id">协议编号。</param>
	/// <param name="request">请求序号。</param>
	/// <param name="body">原始业务消息。</param>
	/// <returns>可发送的信封。</returns>
	internal static byte[] Envelope(int id, int request, byte[] body)
	{
		using var output = new MemoryStream();
		Write(output, 8);
		Write(output, (ulong)id);
		Write(output, 16);
		Write(output, unchecked((ulong)request));
		Append(output, 3, body);
		return output.ToArray();
	}

	/// <summary>
	/// 转发 ID 和可选角色名，移除网关令牌。
	/// </summary>
	/// <param name="id">账号或角色编号。</param>
	/// <param name="name">建角时传入的角色名。</param>
	/// <returns>最小身份消息。</returns>
	internal static byte[] Identity(long id, byte[]? name = null)
	{
		using var output = new MemoryStream();
		Write(output, 8);
		Write(output, (ulong)id);
		if (name != null) Append(output, 2, name);
		return output.ToArray();
	}

	/// <summary>
	/// 仅在已验证的登录成功响应上签发凭证。
	/// </summary>
	/// <param name="body">原登录响应。</param>
	/// <param name="key">新签发的会话凭证。</param>
	/// <returns>扩展后的登录响应。</returns>
	internal static byte[] Attach(byte[] body, string key)
	{
		using var output = new MemoryStream();
		output.Write(body);
		Append(output, Limits.AUTH_TAG, Encoding.ASCII.GetBytes(key));
		return output.ToArray();
	}

	/// <summary>
	/// 复用原头部请求编号，替换选角消息体或生成首包心跳。
	/// </summary>
	/// <param name="frame">原始入口帧。</param>
	/// <param name="message">目标协议号。</param>
	/// <param name="value">角色或时间戳。</param>
	/// <returns>完整客户端协议帧。</returns>
	internal static byte[] Rewrite(byte[] frame, int message, long value)
	{
		byte[] body = Identity(value);
		var result = new byte[Limits.HEADER + body.Length];
		Array.Copy(frame, result, Limits.HEADER);
		BinaryPrimitives.WriteInt32BigEndian(result, result.Length);
		BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(Limits.MESSAGE_OFFSET), message);
		body.CopyTo(result, Limits.HEADER);
		return result;
	}
}
