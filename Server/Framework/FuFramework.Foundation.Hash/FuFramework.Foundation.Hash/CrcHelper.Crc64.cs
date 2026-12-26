using System;
using System.Buffers.Binary;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Hash;

/// <summary>
/// 提供 CRC64 的整段与分块计算，以及大端字节输出。
/// </summary>
public static partial class CrcHelper
{
	/// <summary>
	/// 使用 ECMA-182 规定的 CRC64，结果字节按大端顺序排列。
	/// </summary>
	public sealed class Crc64 : NonCryptographicHashAlgorithm
	{
		/// <summary>
		/// 首字节之前和重置后的校验值。
		/// </summary>
		private const ulong INITIAL_STATE = 0uL;

		/// <summary>
		/// 每个 CRC64 结果固定占用八字节。
		/// </summary>
		private const int SIZE = sizeof(ulong);

		/// <summary>
		/// 当前实例已处理的数据对应的校验值。
		/// </summary>
		private ulong m_crc = INITIAL_STATE;

		/// <summary>
		/// 按 ECMA-182 约定为每个可能的输入字节预先计算查表值。
		/// </summary>
		private static readonly ulong[] sr_lookup = CreateLookup();

		/// <summary>
		/// 构建以后只读，所有输入共用同一份数据。
		/// </summary>
		/// <returns>按字节值索引的 CRC64 校验表。</returns>
		private static ulong[] CreateLookup()
		{
			const ulong POLYNOMIAL = 0x42F0E1EBA9EA3693UL;
			var table = new ulong[byte.MaxValue + 1];
			for (var i = 0; i < table.Length; i++)
			{
				var value = (ulong)i << 56;
				for (var bit = 0; bit < 8; bit++)
				{
					value = (value & (1UL << 63)) == 0 ? value << 1 : (value << 1) ^ POLYNOMIAL;
				}

				table[i] = value;
			}

			return table;
		}

		/// <summary>
		/// 从空数据开始累计 CRC64。
		/// </summary>
		public Crc64()
			: base(SIZE) { }

		/// <summary>
		/// 将一个数据块计入当前 CRC64。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		public override void Append(ReadOnlySpan<byte> source)
		{
			m_crc = Update(m_crc, source);
		}

		/// <summary>
		/// 丢弃此前的数据，从空数据重新计算。
		/// </summary>
		public override void Reset()
		{
			m_crc = INITIAL_STATE;
		}

		/// <summary>
		/// 按大端顺序写入结果，保持当前校验进度。
		/// </summary>
		/// <param name="destination">接收大端校验值的缓冲区。</param>
		protected override void GetCurrentHashCore(Span<byte> destination)
		{
			BinaryPrimitives.WriteUInt64BigEndian(destination, m_crc);
		}

		/// <summary>
		/// 按大端顺序写入结果并重置校验进度。
		/// </summary>
		/// <param name="destination">接收大端校验值的缓冲区。</param>
		protected override void GetHashAndResetCore(Span<byte> destination)
		{
			BinaryPrimitives.WriteUInt64BigEndian(destination, m_crc);
			m_crc = INITIAL_STATE;
		}

		/// <summary>
		/// 读取当前结果并保留计算进度。
		/// </summary>
		/// <returns>已处理数据的 CRC64 校验值。</returns>
		public ulong GetCurrentHashAsUInt64()
		{
			return m_crc;
		}

		/// <summary>
		/// 校验完整字节数组。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		/// <returns>大端顺序的八字节 CRC64。</returns>
		public static byte[] Hash(byte[] source)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}
			return Hash(new ReadOnlySpan<byte>(source));
		}

		/// <summary>
		/// 校验指定的内存区间。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		/// <returns>大端顺序的八字节 CRC64。</returns>
		public static byte[] Hash(ReadOnlySpan<byte> source)
		{
			var array = new byte[SIZE];
			BinaryPrimitives.WriteUInt64BigEndian(value: HashToUInt64(source), destination: array);
			return array;
		}

		/// <summary>
		/// 空间足够时才写入 CRC64，失败时保留原缓冲区。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		/// <param name="destination">接收大端校验值的缓冲区。</param>
		/// <param name="bytesWritten">成功写入的字节数，空间不足时为零。</param>
		/// <returns>是否写入了完整的八字节校验值。</returns>
		public static bool TryHash(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
		{
			if (destination.Length < SIZE)
			{
				bytesWritten = 0;
				return false;
			}
			var value = HashToUInt64(source);
			BinaryPrimitives.WriteUInt64BigEndian(destination, value);
			bytesWritten = SIZE;
			return true;
		}

		/// <summary>
		/// 写入 CRC64，缓冲区不足时抛出异常。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		/// <param name="destination">接收大端校验值的缓冲区。</param>
		/// <returns>写入的字节数，固定为八。</returns>
		public static int Hash(ReadOnlySpan<byte> source, Span<byte> destination)
		{
			if (destination.Length < SIZE)
			{
				NonCryptographicHashAlgorithm.ThrowDestinationTooShort();
			}
			var value = HashToUInt64(source);
			BinaryPrimitives.WriteUInt64BigEndian(destination, value);
			return SIZE;
		}

		/// <summary>
		/// 从初始值计算整段数据的 CRC64。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		/// <returns>不经过字节序转换的数值。</returns>
		public static ulong HashToUInt64(ReadOnlySpan<byte> source)
		{
			return Update(INITIAL_STATE, source);
		}

		/// <summary>
		/// 按输入顺序查表推进 CRC64。
		/// </summary>
		/// <param name="crc">前一段数据的校验值。</param>
		/// <param name="source">待校验的字节序列。</param>
		/// <returns>追加本段数据后的校验值。</returns>
		private static ulong Update(ulong crc, ReadOnlySpan<byte> source)
		{
			ReadOnlySpan<ulong> crcLookup = sr_lookup;
			for (var i = 0; i < source.Length; i++)
			{
				ulong num = crc >> 56;
				num ^= source[i];
				crc = crcLookup[(int)num] ^ (crc << 8);
			}
			return crc;
		}
	}
}
