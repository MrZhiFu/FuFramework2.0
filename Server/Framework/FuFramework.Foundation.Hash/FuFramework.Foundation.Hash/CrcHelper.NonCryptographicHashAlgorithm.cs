using System;
using System.Buffers;
using System.ComponentModel;
using System.IO;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Hash;

/// <summary>
/// 为不同宽度的校验值提供一致的分块读取和输出行为。
/// </summary>
public static partial class CrcHelper
{
	/// <summary>
	/// 为分块校验算法提供读流、结果写入和重置操作。
	/// </summary>
	public abstract class NonCryptographicHashAlgorithm
	{
		/// <summary>
		/// 单个校验结果占用的字节数。
		/// </summary>
		public int HashLengthInBytes { get; }

		/// <summary>
		/// 指定结果的固定宽度，供各写入入口检查空间。
		/// </summary>
		/// <param name="hashLengthInBytes">一个校验值需要的字节数，必须大于零。</param>
		protected NonCryptographicHashAlgorithm(int hashLengthInBytes)
		{
			if (hashLengthInBytes < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(hashLengthInBytes));
			}
			HashLengthInBytes = hashLengthInBytes;
		}

		/// <summary>
		/// 追加当前数据块，保留之前的累计进度。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		public abstract void Append(ReadOnlySpan<byte> source);

		/// <summary>
		/// 清除累计进度，恢复到未处理任何数据的状态。
		/// </summary>
		public abstract void Reset();

		/// <summary>
		/// 将完整结果写入指定区域，保留累计进度。
		/// </summary>
		/// <param name="destination">长度与校验结果相同的可写区域。</param>
		protected abstract void GetCurrentHashCore(Span<byte> destination);

		/// <summary>
		/// 把整个数组计入当前校验。
		/// </summary>
		/// <param name="source">待校验的字节序列。</param>
		public void Append(byte[] source)
		{
			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}
			Append(new ReadOnlySpan<byte>(source));
		}

		/// <summary>
		/// 从当前位置读取至流末尾，调用方仍负责关闭流。
		/// </summary>
		/// <param name="stream">提供下一段校验数据的流。</param>
		public void Append(Stream stream)
		{
			ArgumentNullException.ThrowIfNull(stream);
			var buffer = ArrayPool<byte>.Shared.Rent(CACHED_BYTES_LENGTH);
			try
			{
				int read;
				while ((read = stream.Read(buffer, 0, CACHED_BYTES_LENGTH)) > 0)
				{
					Append(buffer.AsSpan(0, read));
				}
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
			}
		}

		/// <summary>
		/// 复制当前校验结果，不重置计算进度。
		/// </summary>
		/// <returns>存放当前校验结果的新数组。</returns>
		public byte[] GetCurrentHash()
		{
			var array = new byte[HashLengthInBytes];
			GetCurrentHashCore(array);
			return array;
		}

		/// <summary>
		/// 尝试写入当前结果，无论成功与否都保留累计进度。
		/// </summary>
		/// <param name="destination">接收结果的缓冲区，至少容纳一个完整校验值。</param>
		/// <param name="bytesWritten">成功写入的字节数，空间不足时为零。</param>
		/// <returns>目标区域能否容纳完整结果。</returns>
		public bool TryGetCurrentHash(Span<byte> destination, out int bytesWritten)
		{
			if (destination.Length < HashLengthInBytes)
			{
				bytesWritten = 0;
				return false;
			}
			GetCurrentHashCore(destination.Slice(0, HashLengthInBytes));
			bytesWritten = HashLengthInBytes;
			return true;
		}

		/// <summary>
		/// 写入当前结果并保留进度，空间不足时抛出异常。
		/// </summary>
		/// <param name="destination">接收结果的缓冲区，至少容纳一个完整校验值。</param>
		/// <returns>实际写入的结果字节数。</returns>
		public int GetCurrentHash(Span<byte> destination)
		{
			if (destination.Length < HashLengthInBytes)
			{
				ThrowDestinationTooShort();
			}
			GetCurrentHashCore(destination.Slice(0, HashLengthInBytes));
			return HashLengthInBytes;
		}

		/// <summary>
		/// 取出当前结果，下一次追加将从初始状态开始。
		/// </summary>
		/// <returns>存放重置前结果的新数组。</returns>
		public byte[] GetHashAndReset()
		{
			var array = new byte[HashLengthInBytes];
			GetHashAndResetCore(array);
			return array;
		}

		/// <summary>
		/// 仅在目标空间足够时写入结果并重置进度。
		/// </summary>
		/// <param name="destination">接收结果的缓冲区，至少容纳一个完整校验值。</param>
		/// <param name="bytesWritten">成功写入的字节数，空间不足时为零。</param>
		/// <returns>是否已写入完整结果并重置进度。</returns>
		public bool TryGetHashAndReset(Span<byte> destination, out int bytesWritten)
		{
			if (destination.Length < HashLengthInBytes)
			{
				bytesWritten = 0;
				return false;
			}
			GetHashAndResetCore(destination.Slice(0, HashLengthInBytes));
			bytesWritten = HashLengthInBytes;
			return true;
		}

		/// <summary>
		/// 写入结果并重置进度，空间不足时抛出异常。
		/// </summary>
		/// <param name="destination">接收结果的缓冲区，至少容纳一个完整校验值。</param>
		/// <returns>实际写入的结果字节数。</returns>
		public int GetHashAndReset(Span<byte> destination)
		{
			if (destination.Length < HashLengthInBytes)
			{
				ThrowDestinationTooShort();
			}
			GetHashAndResetCore(destination.Slice(0, HashLengthInBytes));
			return HashLengthInBytes;
		}

		/// <summary>
		/// 先复制结果再重置进度，派生类可合并这两个步骤。
		/// </summary>
		/// <param name="destination">长度与校验结果相同的可写区域。</param>
		protected virtual void GetHashAndResetCore(Span<byte> destination)
		{
			GetCurrentHashCore(destination);
			Reset();
		}

		/// <summary>
		/// 禁止将对象哈希码用作校验结果，请调用 GetCurrentHash。
		/// </summary>
		/// <returns>始终抛出不支持此操作的异常。</returns>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public override int GetHashCode()
		{
			throw new NotSupportedException("[CrcHelper] 请通过 GetCurrentHash 获取校验结果。");
		}

		/// <summary>
		/// 目标缓冲区过小时报告参数错误。
		/// </summary>
		private protected static void ThrowDestinationTooShort()
		{
			throw new ArgumentException("[CrcHelper] 缓冲区不足以写入完整校验值。", "destination");
		}
	}
}
