// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 向量的常用取值和近零判断阈值。
/// </summary>
public partial struct FPVector3
{
	/// <summary>
	/// 判断向量接近零时使用的长度平方上限。
	/// </summary>
	private static readonly FP sr_zeroEpsilonSq;

	/// <summary>
	/// 供内部按引用传递的零向量副本。
	/// </summary>
	internal static FPVector3 InternalZero;

	/// <summary>
	/// 各分量为一的内部参考方向。
	/// </summary>
	internal static FPVector3 Arbitrary;

	/// <summary>
	/// 分量为 (0,0,0) 的向量。
	/// </summary>
	public static readonly FPVector3 zero;

	/// <summary>
	/// 分量为 (-1,0,0) 的向量。
	/// </summary>
	public static readonly FPVector3 left;

	/// <summary>
	/// 分量为 (1,0,0) 的向量。
	/// </summary>
	public static readonly FPVector3 right;

	/// <summary>
	/// 分量为 (0,1,0) 的向量。
	/// </summary>
	public static readonly FPVector3 up;

	/// <summary>
	/// 分量为 (0,-1,0) 的向量。
	/// </summary>
	public static readonly FPVector3 down;

	/// <summary>
	/// 分量为 (0,0,-1) 的向量。
	/// </summary>
	public static readonly FPVector3 back;

	/// <summary>
	/// 分量为 (0,0,1) 的向量。
	/// </summary>
	public static readonly FPVector3 forward;

	/// <summary>
	/// 分量为 (1,1,1) 的向量。
	/// </summary>
	public static readonly FPVector3 one;

	/// <summary>
	/// 分量为 (FP.MinValue,FP.MinValue,FP.MinValue) 的向量。
	/// </summary>
	public static readonly FPVector3 MinValue;

	/// <summary>
	/// 分量为 (FP.MaxValue,FP.MaxValue,FP.MaxValue) 的向量。
	/// </summary>
	public static readonly FPVector3 MaxValue;

	/// <summary>
	/// 初始化方向向量、各分量的取值边界和近零判断阈值。
	/// </summary>
	static FPVector3()
	{
		sr_zeroEpsilonSq = FPMath.Epsilon;
		one              = new FPVector3(1, 1, 1);
		zero             = new FPVector3(0, 0, 0);
		left             = new FPVector3(-1, 0, 0);
		right            = new FPVector3(1, 0, 0);
		up               = new FPVector3(0, 1, 0);
		down             = new FPVector3(0, -1, 0);
		back             = new FPVector3(0, 0, -1);
		forward          = new FPVector3(0, 0, 1);
		MinValue         = new FPVector3(FP.MinValue);
		MaxValue         = new FPVector3(FP.MaxValue);
		Arbitrary        = new FPVector3(1, 1, 1);
		InternalZero     = zero;
	}
}
