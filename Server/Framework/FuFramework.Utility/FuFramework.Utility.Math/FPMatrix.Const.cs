// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 三阶矩阵的公共初始值。
/// </summary>
public partial struct FPMatrix
{
	/// <summary>
	/// 供内部按引用传递的单位矩阵副本。
	/// </summary>
	internal static FPMatrix InternalIdentity;

	/// <summary>
	/// 单位矩阵。
	/// </summary>
	public static readonly FPMatrix Identity;

	/// <summary>
	/// 零矩阵。
	/// </summary>
	public static readonly FPMatrix Zero;

	/// <summary>
	/// 初始化零矩阵和主对角线为一的单位矩阵。
	/// </summary>
	static FPMatrix()
	{
		Zero             = default(FPMatrix);
		Identity         = default(FPMatrix);
		Identity.M11     = FP.One;
		Identity.M22     = FP.One;
		Identity.M33     = FP.One;
		InternalIdentity = Identity;
	}
}
