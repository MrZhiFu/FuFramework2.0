// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 表示零旋转的单位四元数。
/// </summary>
public partial struct FPQuaternion
{
	/// <summary>
	/// 不改变方向的单位四元数。
	/// </summary>
	public static readonly FPQuaternion identity;

	/// <summary>
	/// 令向量部分为零、标量部分为一，表示不旋转。
	/// </summary>
	static FPQuaternion()
	{
		identity = new FPQuaternion(0, 0, 0, 1);
	}
}
