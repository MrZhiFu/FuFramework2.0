using FairyGUI;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// FUI包管理器的引用计数分部：AddPkgRef/SubPkgRef 及依赖包引用递归。
	/// </summary>
	public partial class FuiPkgManager
	{
		/// <summary>
		/// 添加包引用（Win 实例存活时调用，OnInit 处）。
		/// 计数 0→1 时 ReloadAssets 恢复纹理/音频并清除卸载标记；递归递增依赖包引用（对称于 SubPkgRef）。
		/// 递归栈（m_addPkgRefStack）防护循环依赖：已在栈中则跳过，循环依赖整环仅增一次。
		/// </summary>
		/// <param name="pkgName">包名。</param>
		public void AddPkgRef(string pkgName)
		{
			if (!m_addPkgRefStack.Add(pkgName)) return; // 已在递归栈中（循环依赖），跳过

			try
			{
				var wasZero = !m_pkgRefCountDict.TryGetValue(pkgName, out var count) || count == 0;

				// 已存在且未归零 → 自增；不存在或已归零 → 初始化为 1
				m_pkgRefCountDict[pkgName] = wasZero ? 1 : count + 1;

				FuLogger.LogInfo($"增加UIPackage包资源引用: {pkgName}，当前引用计数: {m_pkgRefCountDict[pkgName]}");

				// 0→1 时恢复纹理/音频资源 + 递归递增依赖包引用
				if (m_loadedPkgDict.TryGetValue(pkgName, out var pkg))
				{
					if (wasZero)
					{
						pkg.ReloadAssets();
						m_unloadedAssetPkgSet.Remove(pkgName); // 资源已恢复，清除标记
					}

					foreach (var dep in pkg.dependencies)
					{
						if (dep.TryGetValue("name", out var depPkgName))
						{
							AddPkgRef(depPkgName);
						}
					}
				}
			}
			finally
			{
				m_addPkgRefStack.Remove(pkgName);
			}
		}

		/// <summary>
		/// 减少包引用（Win 实例销毁时调用，Dispose 处）。
		/// 每次递归递减依赖包引用（对称于 AddPkgRef）；计数归零时：
		///   UnloadAssets 释放纹理/音频（元数据保留）+ 标记 m_unloadedAssetPkgSet + UnloadAll 释放 YooAsset 句柄。
		/// 递归栈防护循环依赖：整环一起递减，最后一个引用释放整环卸载。
		/// </summary>
		/// <param name="pkgName">包名。</param>
		public void SubPkgRef(string pkgName)
		{
			// 已在递归栈中（循环依赖），跳过
			if (!m_subPkgRefStack.Add(pkgName)) return;

			try
			{
				if (!m_pkgRefCountDict.TryGetValue(pkgName, out var count)) return;

				// 已归零：防止循环依赖导致重复卸载
				if (count <= 0) return;

				count = --m_pkgRefCountDict[pkgName];
				FuLogger.LogInfo($"减少UIPackage包资源引用: {pkgName}，当前引用计数: {count}");

				// 递归递减依赖包引用（对称于 AddPkgRef）+ 归零时卸载资源
				if (m_loadedPkgDict.TryGetValue(pkgName, out var pkg))
				{
					foreach (var dep in pkg.dependencies)
					{
						if (dep.TryGetValue("name", out var depPkgName))
						{
							SubPkgRef(depPkgName);
						}
					}

					if (count == 0)
					{
						pkg.UnloadAssets();
						m_unloadedAssetPkgSet.Add(pkgName); // 标记资源已卸载，缓存命中时需恢复
						FuLogger.LogInfo($"卸载UIPackage资源: {pkgName}（包元数据保留）");

						// 释放 YooAsset 资源句柄，让 AssetBundle 得以卸载（避免句柄悬挂导致内存泄漏）
						if (m_pkgAssetLoaderDict.TryGetValue(pkgName, out var loader))
						{
							loader.UnloadAll();
						}
					}
				}
			}
			finally
			{
				m_subPkgRefStack.Remove(pkgName);
			}
		}
	}
}
