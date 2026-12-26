// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 向量的常用取值和近零判断阈值。
/// </summary>
public partial struct FPVector4
{
	/// <summary>
	/// 判断向量接近零时使用的长度平方上限。
	/// </summary>
	private static readonly FP sr_zeroEpsilonSq;

	/// <summary>
	/// 供内部按引用传递的零向量副本。
	/// </summary>
	internal static FPVector4 InternalZero;

	/// <summary>
	/// 分量为 (0,0,0,0) 的向量。
	/// </summary>
	public static readonly FPVector4 zero;

	/// <summary>
	/// 分量为 (1,1,1,1) 的向量。
	/// </summary>
	public static readonly FPVector4 one;

	/// <summary>
	/// 分量为 (FP.MinValue,FP.MinValue,FP.MinValue) 的向量。
	/// </summary>
	public static readonly FPVector4 MinValue;

	/// <summary>
	/// 分量为 (FP.MaxValue,FP.MaxValue,FP.MaxValue) 的向量。
	/// </summary>
	public static readonly FPVector4 MaxValue;

	/// <summary>
	/// 初始化方向向量、各分量的取值边界和近零判断阈值。
	/// </summary>
	static FPVector4()
	{
		sr_zeroEpsilonSq = FPMath.Epsilon;
		one              = new FPVector4(1, 1, 1, 1);
		zero             = new FPVector4(0, 0, 0, 0);
		MinValue         = new FPVector4(FP.MinValue);
		MaxValue         = new FPVector4(FP.MaxValue);
		InternalZero     = zero;
	}
}
