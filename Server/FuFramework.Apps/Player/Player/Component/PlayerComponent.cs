// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Player.Player.Entity;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Player.Player.Component;

/// <summary>
/// 只允许登录已经创建的角色。
/// </summary>
[ComponentType(GlobalConst.ActorTypePlayer)]
public sealed class PlayerComponent : StateComponent<PlayerState>
{
	/// <summary>
	/// 登录时不得把不存在的角色作为空记录写回。
	/// </summary>
	protected override bool IsCreateDefaultState { get; set; } = false;

	/// <summary>
	/// 再次登录时核对角色是否仍然存在，禁止使用已删除的缓存记录。
	/// </summary>
	/// <param name="reqLogin">客户端选择的角色。</param>
	/// <returns>仍属于当前角色队列的记录，未命中或编号不一致时返回空。</returns>
	public async Task<PlayerState> OnPlayerLogin(ReqPlayerLogin reqLogin)
	{
		if (reqLogin == null || reqLogin.Id <= 0 || reqLogin.Id != Actor.Id) return null;
		await ReadStateAsync();
		return State?.Id == reqLogin.Id ? State : null;
	}
}
