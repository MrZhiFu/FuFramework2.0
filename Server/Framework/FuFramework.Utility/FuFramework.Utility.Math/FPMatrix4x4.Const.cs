// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 四阶矩阵的公共初始值。
/// </summary>
public partial struct FPMatrix4x4
{
	/// <summary>
	/// 供内部按引用传递的单位矩阵副本。
	/// </summary>
	internal static FPMatrix4x4 InternalIdentity;

	/// <summary>
	/// 单位矩阵。
	/// </summary>
	public static readonly FPMatrix4x4 Identity;

	/// <summary>
	/// 零矩阵。
	/// </summary>
	public static readonly FPMatrix4x4 Zero;

	/// <summary>
	/// 初始化零矩阵和主对角线为一的单位矩阵。
	/// </summary>
	static FPMatrix4x4()
	{
		Zero             = default(FPMatrix4x4);
		Identity         = default(FPMatrix4x4);
		Identity.M11     = FP.One;
		Identity.M22     = FP.One;
		Identity.M33     = FP.One;
		Identity.M44     = FP.One;
		InternalIdentity = Identity;
	}
}
