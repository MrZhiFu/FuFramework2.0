using System;
using System.Security.Cryptography;
using System.Text;

// ReSharper disable once CheckNamespace
namespace AOT.Launch.Encryption
{
	/// <summary>
	/// 资源加密算法：构建期与运行期共用，保证两端选择一致。
	/// </summary>
	public enum EResourceEncryptionAlgorithm
	{
		/// <summary>
		/// 不加密。
		/// </summary>
		Disabled = 0,

		/// <summary>
		/// AES-CBC（非 WebGL 平台；WebGL 没有可用的 BCL 加密实现）。
		/// </summary>
		AesCbc = 1,

		/// <summary>
		/// 纯托管异或流（全平台可用，含 WebGL；属于混淆级，不是密码学安全）。
		/// </summary>
		XorStream = 2,
	}

	/// <summary>
	/// 资源包与资源清单的加密/解密实现。
	/// 加密属于混淆级：密钥随客户端下发，能阻止直接解包读取，但不能阻止被针对性逆向。
	/// AES 固定 IV 是为了保证同一份资源重复构建得到相同密文（内容寻址文件名稳定）。
	/// </summary>
	public static class ResourceEncryption
	{
		/// <summary>
		/// 密钥字节数（Base64 解码后必须为 32 字节）。
		/// </summary>
		public const int KEY_BYTES = 32;

		/// <summary>
		/// IV 派生后缀。
		/// </summary>
		private static readonly byte[] sr_ivSuffix = Encoding.UTF8.GetBytes("FuFramework.AssetIV");

		/// <summary>
		/// 解析 Base64 密钥。
		/// </summary>
		/// <param name="base64Key">Base64 编码的密钥。</param>
		/// <param name="key">解析出的密钥。</param>
		/// <param name="error">失败原因。</param>
		/// <returns>是否解析成功。</returns>
		public static bool TryParseKey(string base64Key, out byte[] key, out string error)
		{
			key   = null;
			error = null;
			if (string.IsNullOrEmpty(base64Key))
			{
				error = "资源加密密钥为空。";
				return false;
			}

			try
			{
				key = Convert.FromBase64String(base64Key);
			}
			catch (FormatException)
			{
				error = "资源加密密钥不是合法 Base64。";
				return false;
			}

			if (key.Length != KEY_BYTES)
			{
				error = $"资源加密密钥长度必须为 {KEY_BYTES} 字节（Base64 解码后），当前 {key.Length} 字节。";
				return false;
			}

			return true;
		}

		/// <summary>
		/// 加密数据。
		/// </summary>
		/// <param name="data">明文。</param>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		/// <returns>密文。</returns>
		public static byte[] Encrypt(byte[] data, byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			if (data == null || data.Length == 0) return data;
			switch (algorithm)
			{
				case EResourceEncryptionAlgorithm.AesCbc:
					return AesTransform(data, key, true);
				case EResourceEncryptionAlgorithm.XorStream:
					return XorTransform(data, key);
				default:
					return data;
			}
		}

		/// <summary>
		/// 解密数据。
		/// </summary>
		/// <param name="data">密文。</param>
		/// <param name="key">密钥（32 字节）。</param>
		/// <param name="algorithm">算法。</param>
		/// <returns>明文。</returns>
		public static byte[] Decrypt(byte[] data, byte[] key, EResourceEncryptionAlgorithm algorithm)
		{
			if (data == null || data.Length == 0) return data;
			switch (algorithm)
			{
				case EResourceEncryptionAlgorithm.AesCbc:
					return AesTransform(data, key, false);
				case EResourceEncryptionAlgorithm.XorStream:
					return XorTransform(data, key);
				default:
					return data;
			}
		}

		/// <summary>
		/// AES-CBC 转换（固定 IV，保证重复构建密文一致）。
		/// </summary>
		/// <param name="data">输入数据。</param>
		/// <param name="key">密钥。</param>
		/// <param name="encrypt">true 加密，false 解密。</param>
		/// <returns>转换后的数据。</returns>
		private static byte[] AesTransform(byte[] data, byte[] key, bool encrypt)
		{
			using var aes = Aes.Create();
			if (aes == null)
				throw new PlatformNotSupportedException("当前平台不支持 AES，请改用 XorStream 资源加密。");

			aes.Key     = DeriveKey(key);
			aes.IV      = DeriveIv(key);
			aes.Mode    = CipherMode.CBC;
			aes.Padding = PaddingMode.PKCS7;

			using var transform = encrypt ? aes.CreateEncryptor() : aes.CreateDecryptor();
			return transform.TransformFinalBlock(data, 0, data.Length);
		}

		/// <summary>
		/// 创建 AES 解密转换器，供流式解密使用。
		/// </summary>
		/// <param name="key">密钥。</param>
		/// <returns>AES 解密转换器。</returns>
		public static ICryptoTransform CreateAesDecryptor(byte[] key)
		{
			var aes = Aes.Create();
			if (aes == null)
				throw new PlatformNotSupportedException("当前平台不支持 AES，请改用 XorStream 资源加密。");

			aes.Key     = DeriveKey(key);
			aes.IV      = DeriveIv(key);
			aes.Mode    = CipherMode.CBC;
			aes.Padding = PaddingMode.PKCS7;
			return aes.CreateDecryptor();
		}

		/// <summary>
		/// 从密钥派生 AES Key。
		/// </summary>
		/// <param name="key">原始密钥。</param>
		/// <returns>32 字节 AES Key。</returns>
		private static byte[] DeriveKey(byte[] key)
		{
			using var sha = SHA256.Create();
			return sha.ComputeHash(key);
		}

		/// <summary>
		/// 从密钥派生固定 IV。
		/// </summary>
		/// <param name="key">原始密钥。</param>
		/// <returns>16 字节 IV。</returns>
		private static byte[] DeriveIv(byte[] key)
		{
			var buffer = new byte[key.Length + sr_ivSuffix.Length];
			Buffer.BlockCopy(key, 0, buffer, 0, key.Length);
			Buffer.BlockCopy(sr_ivSuffix, 0, buffer, key.Length, sr_ivSuffix.Length);

			using var sha = SHA256.Create();
			var hash = sha.ComputeHash(buffer);
			var iv   = new byte[16];
			Buffer.BlockCopy(hash, 0, iv, 0, iv.Length);
			return iv;
		}

		/// <summary>
		/// 纯托管异或流：全平台可用，不需要 System.Security.Cryptography。
		/// </summary>
		/// <param name="data">输入数据。</param>
		/// <param name="key">密钥。</param>
		/// <returns>异或后的数据。</returns>
		private static byte[] XorTransform(byte[] data, byte[] key)
		{
			var result = new byte[data.Length];
			var state  = Fnv1a64(key);
			for (var offset = 0; offset < data.Length; offset += 8)
			{
				var block = NextSplitMix64(ref state);
				for (var i = 0; i < 8 && offset + i < data.Length; i++)
				{
					result[offset + i] = (byte)(data[offset + i] ^ (byte)(block >> (i * 8)));
				}
			}

			return result;
		}

		/// <summary>
		/// FNV-1a 64 位哈希，用于给异或流播种。
		/// </summary>
		/// <param name="data">输入数据。</param>
		/// <returns>64 位哈希。</returns>
		private static ulong Fnv1a64(byte[] data)
		{
			var hash = 14695981039346656037UL;
			for (var i = 0; i < data.Length; i++)
			{
				hash ^= data[i];
				hash *= 1099511628211UL;
			}

			return hash;
		}

		/// <summary>
		/// SplitMix64 伪随机数生成器。
		/// </summary>
		/// <param name="state">状态。</param>
		/// <returns>下一个 64 位随机数。</returns>
		private static ulong NextSplitMix64(ref ulong state)
		{
			state += 0x9E3779B97F4A7C15UL;
			var z = state;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			return z ^ (z >> 31);
		}
	}
}
