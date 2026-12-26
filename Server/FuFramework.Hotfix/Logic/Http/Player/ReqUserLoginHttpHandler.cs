// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using FuFramework.Apps.Account.Login.Entity;
using FuFramework.DataBase.Mongo;
using FuFramework.Monitor.Account;
using Microsoft.AspNetCore.Identity;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 以唯一账号名区分首次注册和已有账号验证。
/// </summary>
[HttpMessageMapping(typeof(ReqUserLoginHttpHandler))]
[Description("账号登录,仅限前端调用")]
public sealed class ReqUserLoginHttpHandler : ProtoBufHttpHandler
{
	/// <summary>
	/// 使用平台提供的口令存储格式，支持识别需要升级的旧摘要。
	/// </summary>
	private static readonly PasswordHasher<LoginState> sr_hasher = new();

	/// <summary>
	/// 查无账号才允许注册，错误口令不会触发新建。
	/// </summary>
	/// <param name="ip">请求来源。</param>
	/// <param name="url">请求地址。</param>
	/// <param name="parameters">附加查询参数。</param>
	/// <param name="messageObject">账号登录请求。</param>
	/// <returns>带原请求编号的响应，失败时不返回任何账号信息。</returns>
	public override async Task<MessageObject> Action(string ip, string url, Dictionary<string, object> parameters, MessageObject messageObject)
	{
		var request = messageObject as ReqUserLogin;
		var response = new RspUserLogin { UniqueId = request?.UniqueId ?? 0 };
		if (!Valid(request)) return Fail(response, OperationStatusCode.AccountCannotBeNull);

		try
		{
			var state = await FindAccountAsync(request.UserName);
			state = state == null
				? await Register(IdGenerator.GetNextUniqueId(), request)
				: await VerifyAsync(state, request.Password);
			if (state == null) return Fail(response, OperationStatusCode.Forbidden);

			response.Code = state.State;
			response.CreateTime = state.CreateTime;
			response.Level = state.Level;
			response.Id = state.Id;
			response.RoleName = state.NickName;
			MetricsAccountHelper.LoginCounterOptions.Inc();
			return response;
		}
		catch (Exception exception)
		{
			LogHelper.Error($"账号登录失败，异常类型 {exception.GetType().Name}");
			return Fail(response, OperationStatusCode.InternalServerError);
		}
	}

	/// <summary>
	/// 仅验证已有账号，保留原查询入口的只登录语义。
	/// </summary>
	/// <param name="reqUserLogin">登录请求。</param>
	/// <returns>通过验证的账号，未命中或验证失败时为空。</returns>
	public async Task<LoginState> OnUserLogin(ReqUserLogin reqUserLogin)
	{
		if (!Valid(reqUserLogin)) return null;
		var state = await FindAccountAsync(reqUserLogin.UserName);
		return state == null ? null : await VerifyAsync(state, reqUserLogin.Password);
	}

	/// <summary>
	/// 确认唯一索引存在再插入。遇到并发创建时重新验证胜出的账号。
	/// </summary>
	/// <param name="accountId">本次分配的账号编号。</param>
	/// <param name="reqUserLogin">账号名和待校验的口令。</param>
	/// <returns>新账号或通过验证的同名账号，验证失败时为空。</returns>
	public async Task<LoginState> Register(long accountId, ReqUserLogin reqUserLogin)
	{
		if (!Valid(reqUserLogin)) return null;
		var database = GameDb.As<MongoDbService>();
		await database.EnsureUniqueIndexAsync<LoginState>(nameof(LoginState.UserName));
		var account = new LoginState { Id = accountId, UserName = reqUserLogin.UserName };
		account.PasswordHash = sr_hasher.HashPassword(account, reqUserLogin.Password);
		try
		{
			await database.AddAsync(account);
			MetricsAccountHelper.RegisterCounterOptions.Inc();
			return account;
		}
		catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
		{
			MetricsAccountHelper.DuplicateCounter.Inc();
			var current = await FindAccountAsync(reqUserLogin.UserName);
			if (current == null) throw;
			return await VerifyAsync(current, reqUserLogin.Password);
		}
	}

	/// <summary>
	/// 验证成功才清除旧版口令。口令升级并发冲突时核对最新摘要。
	/// </summary>
	/// <param name="state">数据库已有的账号。</param>
	/// <param name="password">本次请求的口令。</param>
	/// <returns>验证成功的账号，验证失败时为空。</returns>
	private static async ValueTask<LoginState> VerifyAsync(LoginState state, string password)
	{
		if (state.PasswordHash != null)
		{
			var result = sr_hasher.VerifyHashedPassword(state, state.PasswordHash, password);
			if (result == PasswordVerificationResult.Failed) return null;
			if (result == PasswordVerificationResult.Success && state.Password == null) return state;
		}
		else if (!CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(state.Password.AsSpan()), MemoryMarshal.AsBytes(password.AsSpan())))
		{
			return null;
		}

		state.PasswordHash = sr_hasher.HashPassword(state, password);
		state.Password = null;
		try
		{
			return await GameDb.UpdateAsync(state);
		}
		catch (InvalidOperationException)
		{
			var latest = await FindAccountAsync(state.UserName);
			if (latest?.Id != state.Id || latest.PasswordHash == null) return null;
			return sr_hasher.VerifyHashedPassword(latest, latest.PasswordHash, password) == PasswordVerificationResult.Failed ? null : latest;
		}
	}

	/// <summary>
	/// 按账号名查询，禁止为不存在的记录生成临时编号。
	/// </summary>
	/// <param name="userName">登录名。</param>
	/// <returns>现有账号，未找到时为空。</returns>
	private static async ValueTask<LoginState> FindAccountAsync(string userName)
	{
		return await GameDb.FindAsync<LoginState>(state => state.UserName == userName, false);
	}

	/// <summary>
	/// 拒绝缺失账号或口令的请求。
	/// </summary>
	/// <param name="request">登录请求。</param>
	/// <returns>是否提供了账号与口令。</returns>
	private static bool Valid(ReqUserLogin request)
	{
		return !string.IsNullOrWhiteSpace(request?.UserName) && !string.IsNullOrEmpty(request.Password);
	}

	/// <summary>
	/// 失败响应只设置错误码，避免暴露登录名或凭据。
	/// </summary>
	/// <param name="response">带请求编号的响应。</param>
	/// <param name="code">失败原因。</param>
	/// <returns>可直接序列化的错误响应。</returns>
	private static RspUserLogin Fail(RspUserLogin response, OperationStatusCode code)
	{
		MetricsAccountHelper.LoginFailureCounter.Inc();
		response.ErrorCode = (int)code;
		return response;
	}
}
