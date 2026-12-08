using Mirror;

/// <summary>服务器 → 客户端：当前在线玩家表。</summary>
public struct SocialPlayerListMessage : NetworkMessage
{
    public int[] ids;
    public string[] names;
}

/// <summary>服务器 → 客户端：一条世界/私聊/系统消息（senderId = 0 表示系统）。</summary>
public struct SocialChatMessage : NetworkMessage
{
    public int senderId;
    public string senderName;
    public string text;
}

/// <summary>服务器 → 客户端：好友列表 + 待处理的好友请求。</summary>
public struct SocialFriendListMessage : NetworkMessage
{
    public int[] friendIds;
    public string[] friendNames;
    public int[] pendingIds;
    public string[] pendingNames;
}

/// <summary>服务器 → 客户端：收到一条好友请求。</summary>
public struct SocialFriendRequestMessage : NetworkMessage
{
    public int fromId;
    public string fromName;
}

/// <summary>服务器 → 客户端：一条私聊（发送者和接收者都会收到回显）。</summary>
public struct SocialPrivateChatMessage : NetworkMessage
{
    public int fromId;
    public string fromName;
    public int toId;
    public string text;
    public bool isHistory;
}

/// <summary>服务器 → 队伍成员：当前队伍状态（leaderId = 0 表示没有队伍）。</summary>
public struct SocialPartyMessage : NetworkMessage
{
    public int leaderId;
    public int[] memberIds;
    public string[] memberNames;
}

/// <summary>服务器 → 客户端：收到组队邀请。</summary>
public struct SocialPartyInviteMessage : NetworkMessage
{
    public int fromId;
    public string fromName;
}

/// <summary>服务器 → 队伍成员：准备确认开始/取消。</summary>
public struct SocialPartyReadyMessage : NetworkMessage
{
    public bool active;
    public int leaderId;
    public string leaderName;
}

/// <summary>服务器 → 客户端：右下角提示（不进世界聊天）。</summary>
public struct SocialNoticeMessage : NetworkMessage
{
    public string text;
}

/// <summary>服务器 → 客户端：副本清场，显示结算。</summary>
public struct DungeonClearMessage : NetworkMessage
{
    public int gold;
}
