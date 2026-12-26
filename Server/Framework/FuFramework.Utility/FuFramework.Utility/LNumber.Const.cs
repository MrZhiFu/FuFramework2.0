// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 定点数的缩放比例、位掩码和常用取值。
/// </summary>
public partial struct LNumber
{
	/// <summary>
	/// 原始值低位中用于表示小数的位数。
	/// </summary>
	public const int FRACTION_BITS = 14;

	/// <summary>
	/// 提取原始值小数部分的掩码。
	/// </summary>
	private const int FRACTION_MASK = FRACTION_RANGE - 1;

	/// <summary>
	/// 将低 14 位清零以保留整数部分的掩码。
	/// </summary>
	private const int INTEGER_MASK = ~FRACTION_MASK;

	/// <summary>
	/// 数值一对应的原始整数。
	/// </summary>
	private const int FRACTION_RANGE = 1 << FRACTION_BITS;

	/// <summary>
	/// 可表示的最大正整数部分。
	/// </summary>
	public const long Max = 562949953421311L;

	/// <summary>
	/// 使用四位十进制小数构造数值时的小数部分上限。
	/// </summary>
	public const long FMax = 9999L;

	/// <summary>
	/// 原始值等于最大正整数部分的正边界标记。
	/// </summary>
	public static readonly LNumber MaxValue = Create_Row(Max);

	/// <summary>
	/// 与正边界标记绝对值相同的负边界标记。
	/// </summary>
	public static readonly LNumber MinValue = Create_Row(-Max);

	/// <summary>
	/// 加法的单位元零。
	/// </summary>
	public static readonly LNumber zero = Create_Row(0L);

	/// <summary>
	/// 乘法的单位元一。
	/// </summary>
	public static readonly LNumber one = 1;

	/// <summary>
	/// 乘以该值可对定点数取反。
	/// </summary>
	public static readonly LNumber minus_one = -one;

	/// <summary>
	/// 原始值相差一时对应的最小步长。
	/// </summary>
	public static readonly LNumber epsilon = Create_Row(1L);

	/// <summary>
	/// 由结构默认值表示的零。
	/// </summary>
	public static readonly LNumber Zero = default(LNumber);
}
