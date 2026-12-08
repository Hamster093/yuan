using Mirror;
using UnityEngine;

/// <summary>
/// 社交层的玩家身份：服务器分配的数字 ID + 显示名 + 聊天/好友入口。
/// 在线玩家表、好友关系、聊天内容由 SocialServer / SocialClient 维护。
/// </summary>
public sealed partial class Player
{
    [SyncVar(hook = nameof(OnSocialPlayerIdChanged))]
    private int socialPlayerId;

    [SyncVar]
    private string socialDisplayName = "";

    public int SocialPlayerId => socialPlayerId;

    public string SocialDisplayName => socialDisplayName;

    private void OnSocialPlayerIdChanged(int oldValue, int newValue)
    {
        SocialClient.NotifyChanged();
    }

    /// <summary>服务器调用：写入分配好的 ID 和显示名。</summary>
    internal void SocialAssign(int id, string displayName)
    {
        socialPlayerId = id;
        socialDisplayName = displayName;
    }

    // ---------------------------------------------------------------- 握手

    /// <summary>进入游戏后绑定本地账号并要一次在线表/好友表。</summary>
    internal void InitAccountSync()
    {
        if (!isLocalPlayer) return;

        // 重新登录/重连时先清掉上一个会话的客户端缓存，再由快照和聊天回放填充
        SocialClient.Clear();
        SocialClient.EnsureHandlers();

        string accountKey = AccountSession.IsLoggedIn
            ? AccountSession.Current.accountKey
            : AccountSession.GuestKey;

        string nickname = AccountSession.IsLoggedIn
            ? AccountSession.Current.nickname
            : AccountSession.GuestNickname;

        CmdBindAccount(accountKey, nickname);
        CmdRequestSocialSnapshot();
    }

    [Command]
    private void CmdBindAccount(string accountKey, string nickname)
    {
        SocialServer.Bind(this, accountKey, nickname);
    }

    /// <summary>重新要一次在线表/好友表（调试或断线恢复用）。</summary>
    public void RequestSocialSnapshot()
    {
        if (!isLocalPlayer) return;

        SocialClient.EnsureHandlers();
        CmdRequestSocialSnapshot();
    }

    [Command]
    private void CmdRequestSocialSnapshot()
    {
        SocialServer.SendSnapshotTo(this);
    }

    // ---------------------------------------------------------------- 聊天

    public void SendChat(string text)
    {
        if (!isLocalPlayer || string.IsNullOrWhiteSpace(text)) return;

        CmdSendChat(text);
    }

    [Command]
    private void CmdSendChat(string text)
    {
        SocialServer.HandleChat(this, text);
    }

    public void SendPrivateChat(int targetId, string text)
    {
        if (!isLocalPlayer || string.IsNullOrWhiteSpace(text)) return;

        CmdSendPrivateChat(targetId, text);
    }

    [Command]
    private void CmdSendPrivateChat(int targetId, string text)
    {
        SocialServer.HandlePrivateChat(this, targetId, text);
    }

    // ---------------------------------------------------------------- 好友

    public void SendFriendRequest(int targetId)
    {
        if (!isLocalPlayer) return;

        CmdFriendRequest(targetId);
    }

    [Command]
    private void CmdFriendRequest(int targetId)
    {
        SocialServer.HandleFriendRequest(this, targetId);
    }

    public void AcceptFriend(int requesterId)
    {
        if (!isLocalPlayer) return;

        CmdFriendAccept(requesterId);
    }

    [Command]
    private void CmdFriendAccept(int requesterId)
    {
        SocialServer.HandleFriendAccept(this, requesterId);
    }

    public void RemoveFriend(int friendId)
    {
        if (!isLocalPlayer) return;

        CmdFriendRemove(friendId);
    }

    [Command]
    private void CmdFriendRemove(int friendId)
    {
        SocialServer.HandleFriendRemove(this, friendId);
    }

    public void RejectFriend(int requesterId)
    {
        if (!isLocalPlayer) return;

        CmdFriendReject(requesterId);
    }

    [Command]
    private void CmdFriendReject(int requesterId)
    {
        SocialServer.HandleFriendReject(this, requesterId);
    }

    public override void OnStopServer()
    {
        SocialServer.Unregister(this);
    }
}
