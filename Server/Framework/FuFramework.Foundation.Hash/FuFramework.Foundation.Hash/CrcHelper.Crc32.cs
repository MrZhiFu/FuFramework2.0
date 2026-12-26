// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Hash;

/// <summary>
/// 按分块计算 CRC32，各次校验独立保存进度。
/// </summary>
public static partial class CrcHelper
{
	/// <summary>
	/// CRC32 算法。
	/// </summary>
	internal sealed class Crc32
	{
		/// <summary>
		/// 每个可能的字节值各有一条校验记录。
		/// </summary>
		private const int TABLE_LENGTH = 256;

		/// <summary>
		/// 按低位优先顺序处理输入的 CRC32 多项式。
		/// </summary>
		private const uint DEFAULT_POLYNOMIAL = 0xEDB88320u;

		/// <summary>
		/// 并发调用只共用只读查找表，各自保留独立计算进度。
		/// </summary>
		private static readonly uint[] sr_table = InitializeTable(DEFAULT_POLYNOMIAL);

		/// <summary>
		/// 按标准格式计算 CRC32 时全部位从一开始。
		/// </summary>
		private const uint DEFAULT_SEED = uint.MaxValue;

		/// <summary>
		/// 重新开始一轮校验时使用的初值。
		/// </summary>
		private readonly uint m_seed;

		/// <summary>
		/// 本次计算选择的多项式对应的查找表。
		/// </summary>
		private readonly uint[] m_table;

		/// <summary>
		/// 已处理字节的累计结果，取反后才是最终校验值。
		/// </summary>
		private uint m_hash;

		/// <summary>
		/// 按标准多项式和初值开始一轮 CRC32 校验。
		/// </summary>
		public Crc32()
			: this(DEFAULT_POLYNOMIAL, DEFAULT_SEED) { }

		/// <summary>
		/// 允许为不同数据格式指定多项式和初值。
		/// </summary>
		/// <param name="polynomial">低位优先的生成多项式。</param>
		/// <param name="seed">处理首字节前的校验值。</param>
		public Crc32(uint polynomial, uint seed)
		{
			m_seed = seed;
			m_table = polynomial == DEFAULT_POLYNOMIAL ? sr_table : InitializeTable(polynomial);
			m_hash = seed;
		}

		/// <summary>
		/// 清除上次结果，下次从构造时给定的初值开始。
		/// </summary>
		public void Initialize()
		{
			m_hash = m_seed;
		}

		/// <summary>
		/// 把指定的一段字节计入当前结果。
		/// </summary>
		/// <param name="bytes">包含待校验数据的数组。</param>
		/// <param name="offset">首字节下标。</param>
		/// <param name="length">要处理的字节数。</param>
		public void HashCore(byte[] bytes, int offset, int length)
		{
			m_hash = CalculateHash(m_table, m_hash, bytes, offset, length);
		}

		/// <summary>
		/// 对累计结果按位取反，保留当前进度。
		/// </summary>
		/// <returns>已处理内容的 CRC32 校验值。</returns>
		public uint HashFinal()
		{
			return ~m_hash;
		}

		/// <summary>
		/// 从上个分块的结果继续计算 CRC32。
		/// </summary>
		/// <param name="table">当前多项式的查找表。</param>
		/// <param name="value">上一个分块的累计结果。</param>
		/// <param name="bytes">包含本次分块的字节数组。</param>
		/// <param name="offset">分块首字节下标。</param>
		/// <param name="length">参与本轮计算的字节数。</param>
		/// <returns>供下一分块继续使用的累计结果。</returns>
		private static uint CalculateHash(uint[] table, uint value, byte[] bytes, int offset, int length)
		{
			var end = offset + length;
			for (var i = offset; i < end; i++)
			{
				value = (value >> 8) ^ table[bytes[i] ^ (value & 0xFF)];
			}
			return value;
		}

		/// <summary>
		/// 逐位计算每个字节对应的余数，避免读流时反复计算。
		/// </summary>
		/// <param name="polynomial">低位优先的生成多项式。</param>
		/// <returns>按字节值索引的 CRC32 表。</returns>
		private static uint[] InitializeTable(uint polynomial)
		{
			var array = new uint[TABLE_LENGTH];
			for (var i = 0; i < TABLE_LENGTH; i++)
			{
				var num = (uint)i;
				for (var j = 0; j < 8; j++)
				{
					num = (((num & 1) != 1) ? (num >> 1) : ((num >> 1) ^ polynomial));
				}
				array[i] = num;
			}
			return array;
		}
	}
}
