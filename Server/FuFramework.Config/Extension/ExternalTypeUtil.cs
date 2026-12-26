using System.Numerics;
using FuFramework.Config;

/// <summary>
/// 供配置生成器将表中的坐标转换为服务端使用的向量。
/// </summary>
public static class ExternalTypeUtil
{
	/// <summary>
	/// 按表中坐标的顺序构造二维向量。
	/// </summary>
	/// <param name="v">配置中的二维坐标。</param>
	/// <returns>保留横纵坐标的向量。</returns>
	public static Vector2 NewVector2(vec2 v) => new(v.X, v.Y);

	/// <summary>
	/// 按表中坐标的顺序构造三维向量。
	/// </summary>
	/// <param name="v">配置中的三维坐标。</param>
	/// <returns>保留三个坐标分量的向量。</returns>
	public static Vector3 NewVector3(vec3 v) => new(v.X, v.Y, v.Z);

	/// <summary>
	/// 按表中坐标的顺序构造四维向量。
	/// </summary>
	/// <param name="v">配置中的四维坐标。</param>
	/// <returns>保留四个坐标分量的向量。</returns>
	public static Vector4 NewVector4(vec4 v) => new(v.X, v.Y, v.Z, v.W);
}
