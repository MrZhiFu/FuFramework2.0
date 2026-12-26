// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 供二维向量属性复用的常用方向和坐标。
/// </summary>
public partial struct FPVector2
{
	/// <summary>
	/// 零向量 (0, 0) 的私有静态实例。
	/// </summary>
	private static FPVector2 s_zeroVector = new(0, 0);

	/// <summary>
	/// 两个分量均为一的向量，供逐分量缩放使用。
	/// </summary>
	private static readonly FPVector2 sr_oneVector = new(1, 1);

	/// <summary>
	/// 右方向向量 (1, 0) 的私有静态实例。
	/// </summary>
	private static readonly FPVector2 sr_rightVector = new(1, 0);

	/// <summary>
	/// 左方向向量 (-1, 0) 的私有静态实例。
	/// </summary>
	private static readonly FPVector2 sr_leftVector = new(-1, 0);

	/// <summary>
	/// 上方向向量 (0, 1) 的私有静态实例。
	/// </summary>
	private static readonly FPVector2 sr_upVector = new(0, 1);

	/// <summary>
	/// 下方向向量 (0, -1) 的私有静态实例。
	/// </summary>
	private static readonly FPVector2 sr_downVector = new(0, -1);
}
