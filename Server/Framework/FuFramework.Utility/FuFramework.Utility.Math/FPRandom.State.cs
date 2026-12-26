// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 随机序列的状态初始化和递推。
/// </summary>
public sealed partial class FPRandom
{
	/// <summary>
	/// 以拼接值的最低位为下标，选择本轮递推的异或掩码。
	/// </summary>
	private readonly uint[] m_twist = { 0u, MATRIX_A };

	/// <summary>
	/// 当前轮生成随机整数所用的状态字。
	/// </summary>
	private readonly uint[] m_state = new uint[N];

	/// <summary>
	/// 下一次读取的状态字下标，达到数组长度时先更新整批状态。
	/// </summary>
	private int m_index = N + 1;

	/// <summary>
	/// 从一个种子填满所有状态字。
	/// </summary>
	/// <param name="seed">决定初始序列的种子。</param>
	private void SeedState(uint seed)
	{
		m_state[0] = seed;
		for (m_index = 1; m_index < N; m_index++)
		{
			m_state[m_index] = (uint)(1812433253 * (m_state[m_index - 1] ^ (m_state[m_index - 1] >> 30)) + m_index);
		}
	}

	/// <summary>
	/// 将一组种子循环混入初始状态。
	/// </summary>
	/// <param name="seeds">按原始位模式转换的种子数组。</param>
	private void SeedFromArray(int[] seeds)
	{
		SeedState(19650218u);
		var index     = 1;
		var seedIndex = 0;
		for (var remaining = System.Math.Max(N, seeds.Length); remaining > 0; remaining--)
		{
			m_state[index] = (uint)((m_state[index] ^ ((m_state[index - 1] ^ (m_state[index - 1] >> 30)) * 1664525)) + (uint)seeds[seedIndex] + seedIndex);
			index++;
			seedIndex++;
			if (index >= N)
			{
				m_state[0] = m_state[N - 1];
				index      = 1;
			}
			if (seedIndex >= seeds.Length)
			{
				seedIndex = 0;
			}
		}
		for (var remaining = N - 1; remaining > 0; remaining--)
		{
			m_state[index] = (uint)((m_state[index] ^ ((m_state[index - 1] ^ (m_state[index - 1] >> 30)) * 1566083941)) - index);
			index++;
			if (index >= N)
			{
				m_state[0] = m_state[N - 1];
				index      = 1;
			}
		}
		m_state[0] = UPPER_MASK;
	}

	/// <summary>
	/// 取出下一个状态字并混合各位，读完整批时递推下一批。
	/// </summary>
	/// <returns>包含全部 32 个随机位的无符号整数。</returns>
	private uint NextUInt32()
	{
		if (m_index >= N)
		{
			// 分段处理回到数组起点的下标，递推时无需逐项取余。
			if (m_index == N + 1)
			{
				SeedState(5489u);
			}
			var index = 0;
			for (; index < N - M; index++)
			{
				Twist(index, index + 1, index + M);
			}

			for (; index < N - 1; index++)
			{
				Twist(index, index + 1, index + M - N);
			}

			Twist(N - 1, 0, M - 1);
			m_index = 0;
		}

		var value = m_state[m_index++];
		value ^= value >> 11;
		value ^= (value << 7) & 0x9D2C5680u;
		value ^= (value << 15) & 0xEFC60000u;
		return value ^ (value >> 18);
	}

	/// <summary>
	/// 拼接相邻状态字并与间隔固定的另一状态字混合。
	/// </summary>
	/// <param name="index">待更新的状态字下标。</param>
	/// <param name="next">提供低 31 位的下一状态字下标。</param>
	/// <param name="offset">参与异或的状态字下标。</param>
	private void Twist(int index, int next, int offset)
	{
		var bits       = (m_state[index] & UPPER_MASK) | (m_state[next] & LOWER_MASK);
		m_state[index] = m_state[offset] ^ (bits >> 1) ^ m_twist[bits & 1];
	}
}
