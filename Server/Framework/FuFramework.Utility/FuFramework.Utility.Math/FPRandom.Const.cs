// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 随机序列的状态规模、位掩码和种子。
/// </summary>
public sealed partial class FPRandom
{
	/// <summary>
	/// 保存随机序列状态所用的 32 位整数个数。
	/// </summary>
	private const int N = 624;

	/// <summary>
	/// 递推下一批状态时，参与异或的另一项与当前项的间距。
	/// </summary>
	private const int M = 397;

	/// <summary>
	/// 拼接后的最低位为一时需异或的掩码。
	/// </summary>
	private const uint MATRIX_A = 2567483615u;

	/// <summary>
	/// 取当前状态字的最高位。
	/// </summary>
	private const uint UPPER_MASK = 2147483648u;

	/// <summary>
	/// 取下一状态字的低 31 位。
	/// </summary>
	private const uint LOWER_MASK = 2147483647u;

	/// <summary>
	/// 对外提供的非负随机整数上限。
	/// </summary>
	private const int MAX_RAND_INT = int.MaxValue;

	/// <summary>
	/// 共享序列在启动和重置时使用的种子。
	/// </summary>
	private const int DEFAULT_SEED = 1;

	/// <summary>
	/// 浮点范围采样保留的千分位倍数。
	/// </summary>
	private const int RANGE_SCALE = 1000;
}
