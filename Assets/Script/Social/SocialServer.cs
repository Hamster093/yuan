using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// 主机权威的在线玩家表 + 好友 + 世界/私聊。
///
/// 身份：客户端本地账号校验（方案 B）通过后，把 accountKey/nickname 发给主机；
/// 主机用 SocialPersistence 把 accountKey 映射成稳定的数字 ID，重连不变。
///
/// 持久化：账号映射、好友、待处理申请、最近世界/私聊写入主机 JSON；
/// 登录时回放最近世界消息和自己的私聊。
///
/// 社交握手：客户端先注册 handler，再 BindAccount + 请求快照；
/// 服务器只给已完成握手的连接发自定义消息，避免重连 Unknown message id。
/// </summary>
public static class SocialServer
{
    private const float ChatInterval = 0.4f;
    private const int MaxChatLength = 120;

    private static readonly List<Player> Players = new List<Player>();
    private static readonly Dictionary<int, Player> ById = new Dictionary<int, Player>();
    private static readonly Dictionary<Player, float> LastChatAt = new Dictionary<Player, float>();
    private static readonly Dictionary<Player, float> LastPrivateAt = new Dictionary<Player, float>();
    private static readonly HashSet<int> SocialReadyConnections = new HashSet<int>();

    // ---------------------------------------------------------------- 登录绑定

    public static void Bind(Player player, string accountKey, string nickname)
    {
        if (player == null || Players.Contains(player)) return;

        var connection = player.connectionToClient;
        if (connection == null) return;

        SocialReadyConnections.Remove(connection.connectionId);

        int playerId = SocialPersistence.GetOrCreateAccount(accountKey, nickname, out string displayName);

        // 同一个账号旧实例还在线（异常重连）时先移除旧引用
        if (ById.TryGetValue(playerId, out var previous) && previous != null && previous != player)
        {
            Players.Remove(previous);

            // 切场景重建 Player 时保留队伍；真正重连/顶号才清
            if (!NetworkServer.isLoadingScene) SocialPartyServer.OnPlayerLeft(playerId);
        }

        player.SocialAssign(playerId, displayName);

        Players.Add(player);
        ById[playerId] = player;

        BroadcastPlayerList();
        BroadcastSystem($"{displayName} 加入了游戏");

        Debug.Log($"[SOCIAL] 账号 {displayName}(#{playerId}) 上线，在线 {Players.Count}");
    }

    public static void Unregister(Player player)
    {
        if (player == null) return;
        if (!Players.Remove(player)) return;

        int playerId = player.SocialPlayerId;
        ById.Remove(playerId);
        LastChatAt.Remove(player);
        LastPrivateAt.Remove(player);

        // 切场景时 Mirror 会销毁并重建 Player；不能把这种情况当成掉线解散队伍
        bool sceneChange = NetworkServer.isLoadingScene;

        if (!sceneChange) SocialPartyServer.OnPlayerLeft(playerId);

        if (player.connectionToClient != null)
        {
            SocialReadyConnections.Remove(player.connectionToClient.connectionId);
        }

        if (sceneChange) return;

        BroadcastPlayerList();
        BroadcastSystem($"{SocialPersistence.GetNickname(playerId)} 离开了游戏");
    }

    /// <summary>客户端 handler 注册完成后调用：标记 ready + 在线表 + 好友表 + 聊天回放。</summary>
    public static void SendSnapshotTo(Player player)
    {
        if (player == null || !NetworkServer.active) return;

        var connection = player.connectionToClient;
        if (connection == null) return;

        SocialReadyConnections.Add(connection.connectionId);

        connection.Send(BuildPlayerList());
        SendFriendListTo(player);
        SendHistoryTo(player);
        SocialPartyServer.SendStateToPlayer(player);
    }

    // ---------------------------------------------------------------- 聊天

    public static void HandleChat(Player sender, string text)
    {
        if (sender == null || !NetworkServer.active) return;

        text = Sanitize(text);
        if (text.Length == 0) return;
        if (!TryRateLimit(LastChatAt, sender)) return;

        SocialPersistence.AddWorld(sender.SocialPlayerId, sender.SocialDisplayName, text);

        SendToSocialReady(new SocialChatMessage
        {
            senderId = sender.SocialPlayerId,
            senderName = sender.SocialDisplayName,
            text = text,
        });
    }

    public static void HandlePrivateChat(Player sender, int targetId, string text)
    {
        if (sender == null || !NetworkServer.active) return;

        int senderId = sender.SocialPlayerId;

        if (targetId == senderId)
        {
            Notice(sender, "不能给自己发私聊");
            return;
        }

        if (!SocialPersistence.AreFriends(senderId, targetId))
        {
            Notice(sender, "只能给好友发私聊");
            return;
        }

        if (!ById.TryGetValue(targetId, out var target) || target == null)
        {
            Notice(sender, "对方不在线");
            return;
        }

        text = Sanitize(text);
        if (text.Length == 0) return;
        if (!TryRateLimit(LastPrivateAt, sender)) return;

        SocialPersistence.AddPrivate(senderId, targetId, sender.SocialDisplayName, text);

        var message = new SocialPrivateChatMessage
        {
            fromId = senderId,
            fromName = sender.SocialDisplayName,
            toId = targetId,
            text = text,
            isHistory = false,
        };

        SendToPlayer(sender, message);
        SendToPlayer(target, message);
    }

    // ---------------------------------------------------------------- 好友

    public static void HandleFriendRequest(Player from, int targetId)
    {
        if (from == null || !NetworkServer.active) return;

        int fromId = from.SocialPlayerId;

        if (targetId == fromId)
        {
            Notice(from, "不能加自己为好友");
            return;
        }

        if (!SocialPersistence.HasAccount(targetId))
        {
            Notice(from, "找不到这个数字 ID");
            return;
        }

        if (SocialPersistence.AreFriends(fromId, targetId))
        {
            Notice(from, "已经是好友了");
            return;
        }

        if (!SocialPersistence.AddRequest(fromId, targetId))
        {
            Notice(from, "已经发过好友请求");
            return;
        }

        Notice(from, $"已向 {KnownName(targetId)} 发送好友请求");

        if (ById.TryGetValue(targetId, out var target) && target != null)
        {
            SendToPlayer(target, new SocialFriendRequestMessage
            {
                fromId = fromId,
                fromName = from.SocialDisplayName,
            });

            SendFriendListTo(target);
        }
    }

    public static void HandleFriendAccept(Player player, int requesterId)
    {
        if (player == null || !NetworkServer.active) return;

        int playerId = player.SocialPlayerId;

        if (!SocialPersistence.HasRequest(requesterId, playerId))
        {
            Notice(player, "没有这条好友请求");
            return;
        }

        SocialPersistence.AddFriend(playerId, requesterId);

        Notice(player, $"你和 {KnownName(requesterId)} 已成为好友");
        SendFriendListTo(player);

        if (ById.TryGetValue(requesterId, out var requester) && requester != null)
        {
            Notice(requester, $"{player.SocialDisplayName} 接受了你的好友请求");
            SendFriendListTo(requester);
        }
    }

    public static void HandleFriendReject(Player player, int requesterId)
    {
        if (player == null || !NetworkServer.active) return;

        int playerId = player.SocialPlayerId;

        if (!SocialPersistence.HasRequest(requesterId, playerId))
        {
            Notice(player, "没有这条好友请求");
            return;
        }

        SocialPersistence.RemoveRequest(requesterId, playerId);

        Notice(player, $"已拒绝 {KnownName(requesterId)} 的好友请求");
        SendFriendListTo(player);

        if (ById.TryGetValue(requesterId, out var requester) && requester != null)
        {
            Notice(requester, $"{player.SocialDisplayName} 拒绝了好友请求");
        }
    }

    public static void HandleFriendRemove(Player player, int friendId)
    {
        if (player == null || !NetworkServer.active) return;

        int playerId = player.SocialPlayerId;

        if (!SocialPersistence.AreFriends(playerId, friendId))
        {
            Notice(player, "对方不是你的好友");
            return;
        }

        SocialPersistence.RemoveFriend(playerId, friendId);

        Notice(player, $"已删除好友 {KnownName(friendId)}");
        SendFriendListTo(player);

        if (ById.TryGetValue(friendId, out var other) && other != null)
        {
            Notice(other, $"{player.SocialDisplayName} 把你移除了好友");
            SendFriendListTo(other);
        }
    }

    // ---------------------------------------------------------------- 内部

    internal static Player FindOnline(int playerId)
    {
        return ById.TryGetValue(playerId, out var player) ? player : null;
    }

    internal static void SendSystem(Player player, string text)
    {
        Notice(player, text);
    }

    internal static void SendPartyMessage(Player player, SocialPartyMessage message)
    {
        SendToPlayer(player, message);
    }

    internal static void SendPartyInvite(Player player, SocialPartyInviteMessage message)
    {
        SendToPlayer(player, message);
    }

    internal static void SendPartyReady(Player player, SocialPartyReadyMessage message)
    {
        SendToPlayer(player, message);
    }

    internal static string NameOf(int playerId)
    {
        return KnownName(playerId);
    }

    private static void SendHistoryTo(Player player)
    {
        if (player == null) return;

        var connection = player.connectionToClient;
        if (connection == null) return;

        foreach (var message in SocialPersistence.GetWorldHistory())
        {
            connection.Send(new SocialChatMessage
            {
                senderId = message.from,
                senderName = message.fromName,
                text = message.text,
            });
        }

        int playerId = player.SocialPlayerId;

        foreach (var message in SocialPersistence.GetPrivateHistory(playerId))
        {
            connection.Send(new SocialPrivateChatMessage
            {
                fromId = message.from,
                fromName = message.fromName,
                toId = message.to,
                text = message.text,
                isHistory = true,
            });
        }
    }

    private static void SendFriendListTo(Player player)
    {
        if (player == null) return;

        var connection = player.connectionToClient;
        if (connection == null) return;
        if (!SocialReadyConnections.Contains(connection.connectionId)) return;

        connection.Send(BuildFriendList(player.SocialPlayerId));
    }

    private static SocialFriendListMessage BuildFriendList(int playerId)
    {
        var friendIds = SocialPersistence.GetFriends(playerId);
        var pendingIds = SocialPersistence.GetRequests(playerId);

        var message = new SocialFriendListMessage
        {
            friendIds = friendIds.ToArray(),
            friendNames = new string[friendIds.Count],
            pendingIds = pendingIds.ToArray(),
            pendingNames = new string[pendingIds.Count],
        };

        for (int i = 0; i < friendIds.Count; i++) message.friendNames[i] = KnownName(friendIds[i]);
        for (int i = 0; i < pendingIds.Count; i++) message.pendingNames[i] = KnownName(pendingIds[i]);

        return message;
    }

    private static void Notice(Player player, string text)
    {
        SendToPlayer(player, new SocialNoticeMessage { text = text });
    }

    private static void SendToPlayer<T>(Player player, T message) where T : struct, NetworkMessage
    {
        if (player == null) return;

        var connection = player.connectionToClient;
        if (connection == null || !connection.isReady) return;
        if (!SocialReadyConnections.Contains(connection.connectionId)) return;

        connection.Send(message);
    }

    private static void BroadcastPlayerList()
    {
        SendToSocialReady(BuildPlayerList());
    }

    private static void BroadcastSystem(string text)
    {
        SendToSocialReady(new SocialNoticeMessage { text = text });
    }

    private static void SendToSocialReady<T>(T message) where T : struct, NetworkMessage
    {
        if (!NetworkServer.active) return;

        foreach (var connection in NetworkServer.connections.Values)
        {
            if (connection == null || !connection.isReady) continue;
            if (!SocialReadyConnections.Contains(connection.connectionId)) continue;

            connection.Send(message);
        }
    }

    private static SocialPlayerListMessage BuildPlayerList()
    {
        for (int i = Players.Count - 1; i >= 0; i--)
        {
            if (Players[i] == null) Players.RemoveAt(i);
        }

        var ids = new int[Players.Count];
        var names = new string[Players.Count];

        for (int i = 0; i < Players.Count; i++)
        {
            ids[i] = Players[i].SocialPlayerId;
            names[i] = Players[i].SocialDisplayName;
        }

        return new SocialPlayerListMessage { ids = ids, names = names };
    }

    private static string KnownName(int playerId)
    {
        return SocialPersistence.GetNickname(playerId);
    }

    private static string Sanitize(string text)
    {
        text = (text ?? string.Empty).Replace('\n', ' ').Replace('\r', ' ').Trim();

        if (text.Length > MaxChatLength) text = text.Substring(0, MaxChatLength);

        return text;
    }

    private static bool TryRateLimit(Dictionary<Player, float> table, Player player)
    {
        float now = Time.unscaledTime;

        if (table.TryGetValue(player, out float last) && now - last < ChatInterval) return false;

        table[player] = now;
        return true;
    }
}
