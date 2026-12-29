using System;
using ProtoBuf;
using System.Collections.Generic;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;

namespace FuFramework.Proto.Proto
{
    /// <summary>
    /// 角色信息定义
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("角色信息定义")]
    public sealed class PlayerInfo
    {
        /// <summary>
        /// 角色ID
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("角色ID")]
        public long Id { get; set; }

        /// <summary>
        /// 角色名
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("角色名")]
        public string Name { get; set; }

        /// <summary>
        /// 角色等级
        /// </summary>
        [ProtoMember(3)]
        [System.ComponentModel.Description("角色等级")]
        public uint Level { get; set; }

        /// <summary>
        /// 角色状态
        /// </summary>
        [ProtoMember(4)]
        [System.ComponentModel.Description("角色状态")]
        public int State { get; set; }

        /// <summary>
        /// 角色头像
        /// </summary>
        [ProtoMember(5)]
        [System.ComponentModel.Description("角色头像")]
        public uint Avatar { get; set; }

        /// <summary>
        /// 角色当前经验
        /// </summary>
        [ProtoMember(6)]
        [System.ComponentModel.Description("角色当前经验")]
        public ulong CurrentExp { get; set; }
    }

    /// <summary>
    /// 请求账号登录
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("请求账号登录")]
    [MessageId(MessageIds.User.ReqUserLogin)]
    public sealed class ReqUserLogin : MessageObject, IRequestMessage
    {
        /// <summary>
        /// 用户名
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("用户名")]
        public string UserName { get; set; }

        /// <summary>
        /// 平台
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("平台")]
        public string Platform { get; set; }

        /// <summary>
        /// sdk类型
        /// </summary>
        [ProtoMember(3)]
        [System.ComponentModel.Description("sdk类型")]
        public int SdkType { get; set; }

        /// <summary>
        /// SdkToken
        /// </summary>
        [ProtoMember(4)]
        [System.ComponentModel.Description("SdkToken")]
        public string SdkToken { get; set; }

        /// <summary>
        /// 设备
        /// </summary>
        [ProtoMember(5)]
        [System.ComponentModel.Description("设备")]
        public string Device { get; set; }

        /// <summary>
        /// 密码
        /// </summary>
        [ProtoMember(6)]
        [System.ComponentModel.Description("密码")]
        public string Password { get; set; }
    }

    /// <summary>
    /// 账号登录响应
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("账号登录响应")]
    [MessageId(MessageIds.User.RspUserLogin)]
    public sealed class RspUserLogin : MessageObject, IResponseMessage
    {
        /// <summary>
        /// 返回码
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("返回码")]
        public int Code { get; set; }

        /// <summary>
        /// 账号名
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("账号名")]
        public string RoleName { get; set; }

        /// <summary>
        /// 账号ID
        /// </summary>
        [ProtoMember(3)]
        [System.ComponentModel.Description("账号ID")]
        public long Id { get; set; }

        /// <summary>
        /// 账号等级
        /// </summary>
        [ProtoMember(4)]
        [System.ComponentModel.Description("账号等级")]
        public uint Level { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        [ProtoMember(5)]
        [System.ComponentModel.Description("创建时间")]
        public long CreateTime { get; set; }

        /// <summary>
        /// 网关签发的账号凭证，直连单服时为空
        /// </summary>
        [ProtoMember(20)]
        [System.ComponentModel.Description("网关签发的账号凭证，直连单服时为空")]
        public string AccessToken { get; set; }

        /// <summary>
        /// 返回的错误码
        /// </summary>
        [ProtoMember(2047)]
        [System.ComponentModel.Description("返回的错误码")]
        public int ErrorCode { get; set; }
    }

    /// <summary>
    /// 请求角色创建
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("请求角色创建")]
    [MessageId(MessageIds.User.ReqPlayerCreate)]
    public sealed class ReqPlayerCreate : MessageObject, IRequestMessage
    {
        /// <summary>
        /// 账号ID
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("账号ID")]
        public long Id { get; set; }

        /// <summary>
        /// 角色名
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("角色名")]
        public string Name { get; set; }

        /// <summary>
        /// 区服和账号绑定的网关凭证
        /// </summary>
        [ProtoMember(20)]
        [System.ComponentModel.Description("区服和账号绑定的网关凭证")]
        public string AccessToken { get; set; }
    }

    /// <summary>
    /// 角色创建响应
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("角色创建响应")]
    [MessageId(MessageIds.User.RspPlayerCreate)]
    public sealed class RspPlayerCreate : MessageObject, IResponseMessage
    {
        /// <summary>
        /// 角色信息
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("角色信息")]
        public PlayerInfo PlayerInfo { get; set; }

        /// <summary>
        /// 返回的错误码
        /// </summary>
        [ProtoMember(2047)]
        [System.ComponentModel.Description("返回的错误码")]
        public int ErrorCode { get; set; }
    }

    /// <summary>
    /// 请求角色列表
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("请求角色列表")]
    [MessageId(MessageIds.User.ReqPlayerList)]
    public sealed class ReqPlayerList : MessageObject, IRequestMessage
    {
        /// <summary>
        /// 账号ID
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("账号ID")]
        public long Id { get; set; }

        /// <summary>
        /// 区服和账号绑定的网关凭证
        /// </summary>
        [ProtoMember(20)]
        [System.ComponentModel.Description("区服和账号绑定的网关凭证")]
        public string AccessToken { get; set; }
    }

    /// <summary>
    /// 角色列表响应
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("角色列表响应")]
    [MessageId(MessageIds.User.RspPlayerList)]
    public sealed class RspPlayerList : MessageObject, IResponseMessage
    {
        /// <summary>
        /// 角色列表
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("角色列表")]
        public List<PlayerInfo> PlayerList { get; set; } = new List<PlayerInfo>();

        /// <summary>
        /// 返回的错误码
        /// </summary>
        [ProtoMember(2047)]
        [System.ComponentModel.Description("返回的错误码")]
        public int ErrorCode { get; set; }
    }

    /// <summary>
    /// 请求玩家登录
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("请求玩家登录")]
    [MessageId(MessageIds.User.ReqPlayerLogin)]
    public sealed class ReqPlayerLogin : MessageObject, IRequestMessage
    {
        /// <summary>
        /// 角色ID
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("角色ID")]
        public long Id { get; set; }

        /// <summary>
        /// 绑定当前角色的一次性入场凭证
        /// </summary>
        [ProtoMember(20)]
        [System.ComponentModel.Description("绑定当前角色的一次性入场凭证")]
        public string Ticket { get; set; }
    }

    /// <summary>
    /// 玩家登录响应
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("玩家登录响应")]
    [MessageId(MessageIds.User.RspPlayerLogin)]
    public sealed class RspPlayerLogin : MessageObject, IResponseMessage
    {
        /// <summary>
        /// 返回码
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("返回码")]
        public int Code { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("创建时间")]
        public long CreateTime { get; set; }

        /// <summary>
        /// 角色信息
        /// </summary>
        [ProtoMember(3)]
        [System.ComponentModel.Description("角色信息")]
        public PlayerInfo PlayerInfo { get; set; }

        /// <summary>
        /// 返回的错误码
        /// </summary>
        [ProtoMember(2047)]
        [System.ComponentModel.Description("返回的错误码")]
        public int ErrorCode { get; set; }
    }

    /// <summary>
    /// 错误码通知（每个请求的旁路错误回复）
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("错误码通知（每个请求的旁路错误回复）")]
    [MessageId(MessageIds.User.NotifyErrorCode)]
    public sealed class NotifyErrorCode : MessageObject, INotifyMessage
    {
        /// <summary>
        /// 0:表示无错误
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("0:表示无错误")]
        public long ErrCode { get; set; }

        /// <summary>
        /// 错误描述（不为0时有效）
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("错误描述（不为0时有效）")]
        public string Desc { get; set; }
    }

    /// <summary>
    /// 提示信息通知
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("提示信息通知")]
    [MessageId(MessageIds.User.NotifyPrompt)]
    public sealed class NotifyPrompt : MessageObject, INotifyMessage
    {
        /// <summary>
        /// 提示信息类型（1Tip提示，2跑马灯，3插队跑马灯，4弹窗，5弹窗回到登陆，6弹窗退出游戏）
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("提示信息类型（1Tip提示，2跑马灯，3插队跑马灯，4弹窗，5弹窗回到登陆，6弹窗退出游戏）")]
        public int Type { get; set; }

        /// <summary>
        /// 提示内容
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("提示内容")]
        public string Content { get; set; }
    }

    /// <summary>
    /// 角色资料保存后的最终值，客户端只更新当前登录的角色
    /// </summary>
    [ProtoContract]
    [System.ComponentModel.Description("角色资料保存后的最终值，客户端只更新当前登录的角色")]
    [MessageId(MessageIds.User.NotifyPlayerProfileChanged)]
    public sealed class NotifyPlayerProfileChanged : MessageObject, INotifyMessage
    {
        /// <summary>
        /// 角色ID
        /// </summary>
        [ProtoMember(1)]
        [System.ComponentModel.Description("角色ID")]
        public long Id { get; set; }

        /// <summary>
        /// 角色等级
        /// </summary>
        [ProtoMember(2)]
        [System.ComponentModel.Description("角色等级")]
        public uint Level { get; set; }

        /// <summary>
        /// 角色头像
        /// </summary>
        [ProtoMember(3)]
        [System.ComponentModel.Description("角色头像")]
        public uint Avatar { get; set; }
    }

}
