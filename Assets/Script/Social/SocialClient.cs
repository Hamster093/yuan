using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public struct SocialPlayerInfo
{
    public int id;
    public string name;
}

public struct SocialChatLine
{
    public int senderId;
    public string senderName;
    public string text;
    public bool isPrivate;
}

/// <summary>
/// 客户端社交状态：在线玩家表、好友表、待处理请求、聊天记录。
///
/// 输入框支持命令（最小版好友 UI）：
///   /add 2        发送好友请求
///   /accept 2     接受玩家 2 的请求
///   /del 2        删除好友
///   /w 2 你好     给玩家 2 发私聊
/// 其它内容按世界频道发送。
///
/// Mirror Shutdown 会清空 handler，所以每次 OnStartLocalPlayer 都重新注册一次。
/// </summary>
public static class SocialClient
{
    public static readonly List<SocialPlayerInfo> Players = new List<SocialPlayerInfo>();
    public static readonly List<SocialPlayerInfo> Friends = new List<SocialPlayerInfo>();
    public static readonly List<SocialPlayerInfo> Pending = new List<SocialPlayerInfo>();
    public static readonly List<SocialChatLine> Lines = new List<SocialChatLine>();
    public static readonly Dictionary<int, List<SocialChatLine>> PrivateThreads =
        new Dictionary<int, List<SocialChatLine>>();
    public static readonly Dictionary<int, int> UnreadPrivate = new Dictionary<int, int>();
    public static readonly List<SocialPlayerInfo> PartyMembers = new List<SocialPlayerInfo>();
    public static readonly List<SocialPlayerInfo> PartyInvites = new List<SocialPlayerInfo>();

    private static bool _friendListInitialized;

    public static int PartyLeaderId { get; private set; }

    public static bool PartyReadyActive { get; private set; }

    public static string PartyReadyLeaderName { get; private set; } = string.Empty;

    public static bool IsInParty => PartyLeaderId != 0;

    public static bool IsPartyLeader => !IsInParty || PartyLeaderId == LocalPlayerId;

    public static bool CanStartDungeon => IsPartyLeader;

    /// <summary>当前打开的私聊对象 id；0 表示没有。</summary>
    public static int ActiveChatPeer { get; set; }

    private const int MaxLines = 100;

    public static event Action Changed;
    public static event Action<SocialPlayerInfo> PartyInviteReceived;
    public static event Action PartyReadyChanged;
    public static event Action<int> DungeonCleared;

    public static void NotifyChanged()
    {
        Changed?.Invoke();
    }

    public static int LocalPlayerId
    {
        get
        {
            var player = LocalPlayer;
            return player != null ? player.SocialPlayerId : 0;
        }
    }

    private static Player LocalPlayer
    {
        get
        {
            var identity = NetworkClient.localPlayer;
            if (identity == null) return null;

            return identity.GetComponent<Player>();
        }
    }

    /// <summary>Mirror 断开时会清空 handler，所以每次进入游戏都重新注册。</summary>
    public static void EnsureHandlers()
    {
        NetworkClient.RegisterHandler<SocialPlayerListMessage>(OnPlayerList);
        NetworkClient.RegisterHandler<SocialChatMessage>(OnChat);
        NetworkClient.RegisterHandler<SocialFriendListMessage>(OnFriendList);
        NetworkClient.RegisterHandler<SocialFriendRequestMessage>(OnFriendRequest);
        NetworkClient.RegisterHandler<SocialPrivateChatMessage>(OnPrivateChat);
        NetworkClient.RegisterHandler<SocialPartyMessage>(OnParty);
        NetworkClient.RegisterHandler<SocialPartyInviteMessage>(OnPartyInvite);
        NetworkClient.RegisterHandler<SocialPartyReadyMessage>(OnPartyReady);
        NetworkClient.RegisterHandler<SocialNoticeMessage>(OnNotice);
        NetworkClient.RegisterHandler<DungeonClearMessage>(OnDungeonClear);
    }

    // ---------------------------------------------------------------- 发送

    public static void HandleInput(string input)
    {
        string text = (input ?? string.Empty).Trim();
        if (text.Length == 0) return;

        var player = LocalPlayer;
        if (player == null) return;

        if (text.StartsWith("/add ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(5), out int id)) player.SendFriendRequest(id);
            else AddSystemLine("用法：/add 玩家ID");
            return;
        }

        if (text.StartsWith("/accept ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(8), out int id)) player.AcceptFriend(id);
            else AddSystemLine("用法：/accept 玩家ID");
            return;
        }

        if (text.StartsWith("/del ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(5), out int id)) player.RemoveFriend(id);
            else AddSystemLine("用法：/del 玩家ID");
            return;
        }

        if (text.StartsWith("/invite ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(8), out int id)) player.SendPartyInvite(id);
            else AddSystemLine("用法：/invite 玩家ID");
            return;
        }

        if (text.StartsWith("/partyaccept ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(13), out int id)) player.AcceptPartyInvite(id);
            else AddSystemLine("用法：/partyaccept 玩家ID");
            return;
        }

        if (text.StartsWith("/paccept ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(9), out int id)) player.AcceptPartyInvite(id);
            else AddSystemLine("用法：/paccept 玩家ID");
            return;
        }

        if (text.StartsWith("/partyreject ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(13), out int id)) player.RejectPartyInvite(id);
            else AddSystemLine("用法：/partyreject 玩家ID");
            return;
        }

        if (text == "/leaveparty")
        {
            player.LeaveParty();
            return;
        }

        if (text.StartsWith("/kick ", StringComparison.Ordinal))
        {
            if (TryParseId(text.Substring(6), out int id)) player.KickPartyMember(id);
            else AddSystemLine("用法：/kick 玩家ID");
            return;
        }

        if (text.StartsWith("/w ", StringComparison.Ordinal))
        {
            string rest = text.Substring(3);
            int space = rest.IndexOf(' ');
            if (space <= 0)
            {
                AddSystemLine("用法：/w 玩家ID 内容");
                return;
            }

            if (!int.TryParse(rest.Substring(0, space), out int id))
            {
                AddSystemLine("用法：/w 玩家ID 内容");
                return;
            }

            string message = rest.Substring(space + 1).Trim();
            if (message.Length == 0)
            {
                AddSystemLine("用法：/w 玩家ID 内容");
                return;
            }

            player.SendPrivateChat(id, message);
            return;
        }

        player.SendChat(text);
    }

    public static void SendFriendRequest(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.SendFriendRequest(playerId);
    }

    public static void AcceptFriend(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.AcceptFriend(playerId);
    }

    public static void RejectFriend(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.RejectFriend(playerId);
    }

    public static void RemoveFriend(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.RemoveFriend(playerId);
    }

    public static void SendPrivateChat(int playerId, string text)
    {
        var player = LocalPlayer;
        if (player != null) player.SendPrivateChat(playerId, text);
    }

    public static void InviteToParty(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.SendPartyInvite(playerId);
    }

    public static void AcceptPartyInvite(int fromId)
    {
        var player = LocalPlayer;
        if (player != null) player.AcceptPartyInvite(fromId);

        RemovePartyInvite(fromId);
    }

    public static void RejectPartyInvite(int fromId)
    {
        var player = LocalPlayer;
        if (player != null) player.RejectPartyInvite(fromId);

        RemovePartyInvite(fromId);
    }

    public static void LeaveParty()
    {
        var player = LocalPlayer;
        if (player != null) player.LeaveParty();
    }

    public static void KickPartyMember(int playerId)
    {
        var player = LocalPlayer;
        if (player != null) player.KickPartyMember(playerId);
    }

    public static void SendPartyReady(bool ready)
    {
        var player = LocalPlayer;
        if (player != null) player.SendPartyReady(ready);
    }

    public static void ConfirmDungeonSettlement()
    {
        var player = LocalPlayer;
        if (player != null) player.ConfirmDungeonSettlement();
    }

    public static void ShowSystem(string text)
    {
        AddSystemLine(text);
    }

    public static void RemovePartyInvite(int fromId)
    {
        for (int i = PartyInvites.Count - 1; i >= 0; i--)
        {
            if (PartyInvites[i].id == fromId) PartyInvites.RemoveAt(i);
        }

        Changed?.Invoke();
    }

    public static List<SocialChatLine> GetThread(int playerId)
    {
        if (!PrivateThreads.TryGetValue(playerId, out var thread))
        {
            thread = new List<SocialChatLine>();
            PrivateThreads[playerId] = thread;
        }

        return thread;
    }

    public static int GetUnread(int playerId)
    {
        return UnreadPrivate.TryGetValue(playerId, out int count) ? count : 0;
    }

    public static void MarkRead(int playerId)
    {
        if (playerId == 0) return;
        if (!UnreadPrivate.Remove(playerId)) return;

        Changed?.Invoke();
    }

    public static void Clear()
    {
        Players.Clear();
        Friends.Clear();
        Pending.Clear();
        _friendListInitialized = false;
        Lines.Clear();
        PrivateThreads.Clear();
        UnreadPrivate.Clear();
        PartyMembers.Clear();
        PartyInvites.Clear();
        PartyLeaderId = 0;
        PartyReadyActive = false;
        PartyReadyLeaderName = string.Empty;
        ActiveChatPeer = 0;
        Changed?.Invoke();
        PartyReadyChanged?.Invoke();
    }

    // ---------------------------------------------------------------- 消息

    private static void OnPlayerList(SocialPlayerListMessage message)
    {
        Players.Clear();

        if (message.ids != null && message.names != null)
        {
            int count = Mathf.Min(message.ids.Length, message.names.Length);

            for (int i = 0; i < count; i++)
            {
                Players.Add(new SocialPlayerInfo
                {
                    id = message.ids[i],
                    name = message.names[i],
                });
            }
        }

        Changed?.Invoke();
    }

    private static void OnFriendList(SocialFriendListMessage message)
    {
        var previous = new HashSet<int>();
        foreach (var friend in Friends) previous.Add(friend.id);

        Friends.Clear();
        Pending.Clear();

        Fill(Friends, message.friendIds, message.friendNames);
        Fill(Pending, message.pendingIds, message.pendingNames);

        if (_friendListInitialized)
        {
            foreach (var friend in Friends)
            {
                if (!previous.Contains(friend.id)) QuestEvents.AddFriend(friend.id);
            }
        }
        else
        {
            _friendListInitialized = true;
        }

        Changed?.Invoke();
    }

    private static void OnFriendRequest(SocialFriendRequestMessage message)
    {
        if (!Contains(Pending, message.fromId))
        {
            Pending.Add(new SocialPlayerInfo { id = message.fromId, name = message.fromName });
        }

        AddSystemLine($"{message.fromName} 请求加你为好友（输入 /accept {message.fromId}）");
    }

    private static void OnPrivateChat(SocialPrivateChatMessage message)
    {
        int localId = LocalPlayerId;
        int peerId = message.fromId == localId ? message.toId : message.fromId;

        var line = new SocialChatLine
        {
            senderId = message.fromId,
            senderName = message.fromName,
            text = message.text,
            isPrivate = true,
        };

        Lines.Add(line);
        TrimLines();

        GetThread(peerId).Add(line);

        if (message.toId == localId && !message.isHistory && ActiveChatPeer != peerId)
        {
            UnreadPrivate[peerId] = GetUnread(peerId) + 1;
        }

        // 服务器回显给发送者时推进"发送一次私聊"任务
        if (message.fromId == localId && !message.isHistory)
        {
            QuestEvents.PrivateChat(peerId);
        }

        Changed?.Invoke();
    }

    private static void OnChat(SocialChatMessage message)
    {
        Lines.Add(new SocialChatLine
        {
            senderId = message.senderId,
            senderName = message.senderName,
            text = message.text,
            isPrivate = false,
        });

        TrimLines();
        Changed?.Invoke();
    }

    private static void OnParty(SocialPartyMessage message)
    {
        PartyLeaderId = message.leaderId;
        PartyMembers.Clear();

        if (message.leaderId != 0)
        {
            Fill(PartyMembers, message.memberIds, message.memberNames);

            if (message.leaderId == LocalPlayerId) PartyInvites.Clear();
        }

        Changed?.Invoke();
    }

    private static void OnPartyInvite(SocialPartyInviteMessage message)
    {
        if (!Contains(PartyInvites, message.fromId))
        {
            PartyInvites.Add(new SocialPlayerInfo
            {
                id = message.fromId,
                name = message.fromName,
            });
        }

        AddSystemLine($"{message.fromName} 邀请你组队（打开队伍面板查看）");

        PartyInviteReceived?.Invoke(new SocialPlayerInfo
        {
            id = message.fromId,
            name = message.fromName,
        });
    }

    private static void OnPartyReady(SocialPartyReadyMessage message)
    {
        PartyReadyActive = message.active;
        PartyReadyLeaderName = message.leaderName ?? string.Empty;

        PartyReadyChanged?.Invoke();
    }

    private static void OnNotice(SocialNoticeMessage message)
    {
        if (string.IsNullOrEmpty(message.text)) return;

        FloatingToast.Show(message.text);
    }

    private static void OnDungeonClear(DungeonClearMessage message)
    {
        DungeonCleared?.Invoke(message.gold);
    }

    // ---------------------------------------------------------------- 工具

    private static void AddSystemLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        FloatingToast.Show(text);
    }

    private static void TrimLines()
    {
        if (Lines.Count > MaxLines) Lines.RemoveRange(0, Lines.Count - MaxLines);
    }

    private static void Fill(List<SocialPlayerInfo> target, int[] ids, string[] names)
    {
        if (ids == null || names == null) return;

        int count = Mathf.Min(ids.Length, names.Length);

        for (int i = 0; i < count; i++)
        {
            target.Add(new SocialPlayerInfo { id = ids[i], name = names[i] });
        }
    }

    private static bool Contains(List<SocialPlayerInfo> list, int id)
    {
        foreach (var item in list)
        {
            if (item.id == id) return true;
        }

        return false;
    }

    private static bool TryParseId(string text, out int id)
    {
        return int.TryParse((text ?? string.Empty).Trim(), out id);
    }
}
