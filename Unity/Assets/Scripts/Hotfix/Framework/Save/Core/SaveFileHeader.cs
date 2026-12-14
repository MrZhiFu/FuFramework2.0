// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档文件头：magic + 文件格式版本 + 标志 + 载荷长度 + CRC32。
	/// </summary>
	public struct SaveFileHeader
	{
		/// <summary>
		/// 文件头字节数。
		/// </summary>
		public const int SIZE = 14;

		/// <summary>
		/// 加密标志位。
		/// </summary>
		public const byte FLAG_ENCRYPTED = 0x01;

		/// <summary>
		/// 文件头中格式版本字段的字节偏移。
		/// </summary>
		public const int OFFSET_FORMAT_VERSION = 4;

		/// <summary>
		/// 文件头中标志字段的字节偏移。
		/// </summary>
		public const int OFFSET_FLAGS = 5;

		/// <summary>
		/// 文件头中载荷长度字段的字节偏移。
		/// </summary>
		public const int OFFSET_PAYLOAD_LENGTH = 6;

		/// <summary>
		/// 文件头中 CRC32 字段的字节偏移。
		/// </summary>
		public const int OFFSET_CRC32 = 10;

		/// <summary>
		/// 当前文件格式版本。
		/// </summary>
		public const byte CURRENT_FORMAT_VERSION = 1;

		/// <summary>
		/// 文件头魔数。
		/// </summary>
		private static readonly byte[] sr_magic = { (byte)'F', (byte)'U', (byte)'S', (byte)'V' };

		/// <summary>
		/// 文件格式版本。
		/// </summary>
		public byte m_FormatVersion;

		/// <summary>
		/// 标志位。
		/// </summary>
		public byte m_Flags;

		/// <summary>
		/// 载荷长度。
		/// </summary>
		public int m_PayloadLength;

		/// <summary>
		/// 载荷 CRC32。
		/// </summary>
		public uint m_Crc32;

		/// <summary>
		/// 是否加密。
		/// </summary>
		public bool IsEncrypted => (m_Flags & FLAG_ENCRYPTED) != 0;

		/// <summary>
		/// 获取文件头魔数。
		/// </summary>
		/// <returns>魔数字节。</returns>
		public static byte[] GetMagic() => sr_magic;
	}
}
