using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Math;

/// <summary>
/// 按弧度计算三角函数及其反函数。
/// </summary>
public partial struct FP
{
	/// <summary>
	/// 按最近的采样点查正弦表，并按象限恢复符号。
	/// </summary>
	/// <param name="x">以弧度表示的角。</param>
	/// <returns>该角的正弦近似值。</returns>
	public static FP Sin(FP x)
	{
		var angle = ClampSinValue(x.RawValue, out var flipHorizontal, out var flipVertical);
		var index = (int)(long)Round(FastMul(FromRaw(angle), LutInterval));
		var raw   = SinLut[flipHorizontal ? SinLut.Length - 1 - index : index];
		return FromRaw(flipVertical ? -raw : raw);
	}

	/// <summary>
	/// 将弧度原始值右移后直接查正弦表。
	/// </summary>
	/// <param name="x">以弧度表示的角。</param>
	/// <returns>按截断索引取得的正弦近似值。</returns>
	public static FP FastSin(FP x)
	{
		bool flipHorizontal;
		bool flipVertical;
		var num = (uint)(ClampSinValue(x._serializedValue, out flipHorizontal, out flipVertical) >> 15);
		if (num >= LUT_SIZE)
		{
			num = LUT_SIZE - 1;
		}
		var num2                = SinLut[flipHorizontal ? (SinLut.Length - 1 - (int)num) : ((int)num)];
		var result              = default(FP);
		result._serializedValue = (flipVertical ? (-num2) : num2);
		return result;
	}

	/// <summary>
	/// 将角度归入第一象限的查表区间并记录对称关系。
	/// </summary>
	/// <param name="angle">弧度的原始值。</param>
	/// <param name="flipHorizontal">需要从表尾反向取样时为真。</param>
	/// <param name="flipVertical">需要将查表结果取反时为真。</param>
	/// <returns>当前象限内的弧度偏移原始值。</returns>
	public static long ClampSinValue(long angle, out bool flipHorizontal, out bool flipVertical)
	{
		var offset = angle % PI_TIMES_2;
		if (angle < 0)
		{
			offset += PI_TIMES_2;
		}

		flipVertical = offset >= PI;
		offset %= PI;
		flipHorizontal = offset >= PI_OVER_2;
		return flipHorizontal ? offset - PI_OVER_2 : offset;
	}

	/// <summary>
	/// 利用相位差查正弦表求余弦。
	/// </summary>
	/// <param name="x">以弧度表示的角。</param>
	/// <returns>该角的余弦近似值。</returns>
	public static FP Cos(FP x)
	{
		var serializedValue = x._serializedValue;
		return Sin(new FP(serializedValue + ((serializedValue > 0) ? -PI - PI_OVER_2 : PI_OVER_2)));
	}

	/// <summary>
	/// 通过快速正弦计算余弦。
	/// </summary>
	/// <param name="x">以弧度表示的角。</param>
	/// <returns>按截断索引取得的余弦近似值。</returns>
	public static FP FastCos(FP x)
	{
		var serializedValue = x._serializedValue;
		return FastSin(new FP(serializedValue + ((serializedValue > 0) ? -PI - PI_OVER_2 : PI_OVER_2)));
	}

	/// <summary>
	/// 在相邻的正切采样点间插值。
	/// </summary>
	/// <param name="x">以弧度表示的角。</param>
	/// <returns>该角的正切近似值。</returns>
	public static FP Tan(FP x)
	{
		var num  = x._serializedValue % PI;
		var flag = false;
		if (num < 0)
		{
			num  = -num;
			flag = true;
		}
		if (num > PI_OVER_2)
		{
			flag = !flag;
			num  = PI_OVER_2 - (num - PI_OVER_2);
		}
		var fP              = FastMul(new FP(num), LutInterval);
		var fP2             = Round(fP);
		var fP3             = FastSub(fP, fP2);
		var x2              = new FP(TanLut[(int)(long)fP2]);
		var serializedValue = FastMul(fP3, FastAbs(FastSub(y: new FP(TanLut[(int)(long)fP2 + Sign(fP3)]), x: x2)))._serializedValue;
		var num2            = x2._serializedValue + serializedValue;
		var rawValue        = (flag ? (-num2) : num2);
		return new FP(rawValue);
	}

	/// <summary>
	/// 将绝对值大于一的输入取倒数后用级数求反正切。
	/// </summary>
	/// <param name="z">正切值。</param>
	/// <returns>反正切角，单位为弧度。</returns>
	public static FP Atan(FP z)
	{
		if (z.RawValue == 0L)
		{
			return Zero;
		}
		var flag = z.RawValue < 0;
		if (flag)
		{
			z = -z;
		}
		FP fP     = 2;
		FP fP2    = 3;
		var flag2 = z > One;
		if (flag2)
		{
			z = One / z;
		}
		var one  = One;
		var one2 = One;
		var fP3  = z * z;
		var fP4  = fP3 * fP;
		var fP5  = fP3 + One;
		var fP6  = fP5 * fP;
		var fP7  = fP4;
		var fP8  = fP5 * fP2;
		for (var i = 2; i < 30; i++)
		{
			one2 *= fP7 / fP8;
			one += one2;
			fP7 += fP4;
			fP8 += fP6;
			if (one2.RawValue == 0L)
			{
				break;
			}
		}
		one = one * z / fP5;
		if (flag2)
		{
			one = PiOver2 - one;
		}
		if (flag)
		{
			one = -one;
		}
		return one;
	}

	/// <summary>
	/// 根据向量所在象限和斜率近似求极角。
	/// </summary>
	/// <param name="y">纵坐标。</param>
	/// <param name="x">横坐标。</param>
	/// <returns>从正横轴起算的弧度角，原点返回零。</returns>
	public static FP Atan2(FP y, FP x)
	{
		var serializedValue  = y._serializedValue;
		var serializedValue2 = x._serializedValue;
		if (serializedValue2 == 0L)
		{
			if (serializedValue > 0)
			{
				return PiOver2;
			}
			if (serializedValue == 0L)
			{
				return Zero;
			}
			return -PiOver2;
		}
		var fP  = y / x;
		var fP2 = EN2 * 28;
		if (One + fP2 * fP * fP == MaxValue)
		{
			if (!(y < Zero))
			{
				return PiOver2;
			}
			return -PiOver2;
		}
		FP fP3;
		if (Abs(fP) < One)
		{
			fP3 = fP / (One + fP2 * fP * fP);
			if (serializedValue2 < 0)
			{
				if (serializedValue < 0)
				{
					return fP3 - Pi;
				}
				return fP3 + Pi;
			}
		}
		else
		{
			fP3 = PiOver2 - fP / (fP * fP + fP2);
			if (serializedValue < 0)
			{
				return fP3 - Pi;
			}
		}
		return fP3;
	}

	/// <summary>
	/// 利用余角关系求反正弦。
	/// </summary>
	/// <param name="value">范围为负一到一的正弦值。</param>
	/// <returns>反正弦角，单位为弧度。</returns>
	public static FP Asin(FP value)
	{
		return FastSub(PiOver2, Acos(value));
	}

	/// <summary>
	/// 通过反正切和平方根求反余弦。
	/// </summary>
	/// <param name="x">范围为负一到一的余弦值。</param>
	/// <returns>零到 π 之间的弧度角。</returns>
	public static FP Acos(FP x)
	{
		if (x < -One || x > One)
		{
			throw new ArgumentOutOfRangeException(nameof(x), "[FP] 反余弦的输入必须在负一和一之间。");
		}
		if (x.RawValue == 0L)
		{
			return PiOver2;
		}
		var fP = Atan(Sqrt(One - x * x) / x);
		if (x.RawValue >= 0)
		{
			return fP;
		}
		return fP + Pi;
	}
}
