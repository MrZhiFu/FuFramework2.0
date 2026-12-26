// ReSharper disable once CheckNamespace
namespace FuFramework.Utility;

/// <summary>
/// 单例类
/// </summary>
/// <typeparam name="T">每种派生类型单独共享一个实例，需要公开的无参构造。</typeparam>
public abstract class Singleton<T> where T : Singleton<T>, new()
{
	/// <summary>
	/// 首次访问时创建，发布后其余线程可以直接读取。
	/// </summary>
	private static volatile T s_instance;

	/// <summary>
	/// 仅在首次创建实例时串行执行构造函数。
	/// </summary>
	private static readonly object sr_gate = new();

	/// <summary>
	/// 单例对象
	/// </summary>
	public static T Instance
	{
		get
		{
			if (s_instance == null)
			{
				lock (sr_gate)
				{
					if (s_instance == null)
					{
						s_instance = new T();
					}
				}
			}
			return s_instance;
		}
	}
}
