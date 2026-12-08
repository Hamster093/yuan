using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// 主机内存里的队伍状态：
///   - 队长 + 队员（最多 4 人）
///   - 邀请（只能邀请好友，且只有队长能邀请）
///   - 队长离队/掉线 = 解散
///
/// 队伍不写盘；重进游戏/重启主机后重新组。
/// </summary>
public static class SocialPartyServer
{
    public const int MaxMembers = 4;

    private sealed class Party
    {
        public int LeaderId;
        public readonly List<int> Members = new List<int>();
    }

    private static readonly Dictionary<int, Party> Parties = new Dictionary<int, Party>();
    private static readonly Dictionary<int, int> PartyOf = new Dictionary<int, int>();
    private static readonly Dictionary<int, int> Invites = new Dictionary<int, int>();

    private static bool _readyActive;
    private static int _readyLeaderId;
    private static readonly HashSet<int> _readyMembers = new HashSet<int>();

    // ---------------------------------------------------------------- 查询

    public static bool IsInParty(int playerId)
    {
        return PartyOf.ContainsKey(playerId);
    }

    public static bool IsLeader(int playerId)
    {
        return PartyOf.TryGetValue(playerId, out int leaderId) && leaderId == playerId;
    }

    /// <summary>没有队伍视为单人队，允许自己进本/开怪；在队伍里必须是队长。</summary>
    public static bool CanStartDungeon(int playerId)
    {
        return !PartyOf.TryGetValue(playerId, out int leaderId) || leaderId == playerId;
    }

    // ---------------------------------------------------------------- 准备确认

    /// <summary>队长请求进副本：单人直接切；有队友先发准备确认。</summary>
    public static void RequestDungeon(Player player)
    {
        if (player == null) return;

        int playerId = player.SocialPlayerId;

        if (!CanStartDungeon(playerId))
        {
            SocialServer.SendSystem(player, "只有队长可以带队伍进副本");
            return;
        }

        if (!PartyOf.TryGetValue(playerId, out int leaderId) || leaderId != playerId)
        {
            ChangeToDungeon();
            return;
        }

        if (!Parties.TryGetValue(playerId, out var party) || party.Members.Count <= 1)
        {
            ChangeToDungeon();
            return;
        }

        BeginReadyCheck(party);
    }

    public static void SetReady(Player player, bool ready)
    {
        if (!_readyActive || player == null) return;

        int playerId = player.SocialPlayerId;

        if (!PartyOf.TryGetValue(playerId, out int leaderId) || leaderId != _readyLeaderId) return;
        if (!Parties.TryGetValue(_readyLeaderId, out var party))
        {
            CancelReadyCheck("队伍已变化，准备确认取消");
            return;
        }

        if (!ready)
        {
            CancelReadyCheck($"{player.SocialDisplayName} 取消准备");
            return;
        }

        _readyMembers.Add(playerId);
        NotifyParty(party, $"{player.SocialDisplayName} 已准备（{_readyMembers.Count}/{party.Members.Count}）");

        if (_readyMembers.Count < party.Members.Count) return;

        _readyActive = false;
        _readyMembers.Clear();

        ChangeToDungeon();
    }

    private static void BeginReadyCheck(Party party)
    {
        _readyActive = true;
        _readyLeaderId = party.LeaderId;
        _readyMembers.Clear();
        _readyMembers.Add(party.LeaderId);

        SendReadyState(party, true);

        var leader = SocialServer.FindOnline(party.LeaderId);
        if (leader != null) SocialServer.SendSystem(leader, "已发起准备确认，等待队友准备");
    }

    private static void CancelReadyCheck(string reason)
    {
        if (!_readyActive) return;

        _readyActive = false;
        _readyMembers.Clear();

        if (Parties.TryGetValue(_readyLeaderId, out var party))
        {
            SendReadyState(party, false);
            NotifyParty(party, reason);
        }
    }

    private static void SendReadyState(Party party, bool active)
    {
        if (party == null) return;

        var message = new SocialPartyReadyMessage
        {
            active = active,
            leaderId = party.LeaderId,
            leaderName = SocialServer.NameOf(party.LeaderId),
        };

        foreach (int memberId in party.Members)
        {
            var member = SocialServer.FindOnline(memberId);
            if (member != null) SocialServer.SendPartyReady(member, message);
        }
    }

    private static void NotifyParty(Party party, string text)
    {
        if (party == null) return;

        foreach (int memberId in party.Members)
        {
            var member = SocialServer.FindOnline(memberId);
            if (member != null) SocialServer.SendSystem(member, text);
        }
    }

    private static void ChangeToDungeon()
    {
        if (NetworkManager.singleton != null)
        {
            NetworkManager.singleton.ServerChangeScene("BossArena");
        }
    }

    /// <summary>切场景重建 Player 后，把原队伍状态补发给同一个账号。</summary>
    public static void SendStateToPlayer(Player player)
    {
        if (player == null) return;

        int playerId = player.SocialPlayerId;

        if (!PartyOf.TryGetValue(playerId, out int leaderId)) return;
        if (!Parties.TryGetValue(leaderId, out var party)) return;

        SocialServer.SendPartyMessage(player, BuildPartyMessage(party));
    }

    // ---------------------------------------------------------------- 邀请

    public static void Invite(Player from, int targetId)
    {
        if (from == null) return;

        int fromId = from.SocialPlayerId;

        if (targetId == fromId)
        {
            SocialServer.SendSystem(from, "不能邀请自己");
            return;
        }

        if (PartyOf.TryGetValue(fromId, out int leaderId) && leaderId != fromId)
        {
            SocialServer.SendSystem(from, "只有队长可以邀请队友");
            return;
        }

        if (!SocialPersistence.HasAccount(targetId))
        {
            SocialServer.SendSystem(from, "找不到这个数字 ID");
            return;
        }

        if (!SocialPersistence.AreFriends(fromId, targetId))
        {
            SocialServer.SendSystem(from, "只能邀请好友");
            return;
        }

        if (PartyOf.ContainsKey(targetId))
        {
            SocialServer.SendSystem(from, "对方已经在队伍中");
            return;
        }

        if (Parties.TryGetValue(fromId, out var party) && party.Members.Count >= MaxMembers)
        {
            SocialServer.SendSystem(from, $"队伍已满（最多 {MaxMembers} 人）");
            return;
        }

        if (Invites.TryGetValue(targetId, out int pendingFrom) && pendingFrom == fromId)
        {
            SocialServer.SendSystem(from, "已经邀请过对方了");
            return;
        }

        var target = SocialServer.FindOnline(targetId);
        if (target == null)
        {
            SocialServer.SendSystem(from, "对方不在线");
            return;
        }

        Invites[targetId] = fromId;

        SocialServer.SendPartyInvite(target, new SocialPartyInviteMessage
        {
            fromId = fromId,
            fromName = from.SocialDisplayName,
        });

        SocialServer.SendSystem(from, $"已邀请 {SocialServer.NameOf(targetId)}");
    }

    public static void Accept(Player player, int fromId)
    {
        if (player == null) return;

        int targetId = player.SocialPlayerId;

        if (!Invites.TryGetValue(targetId, out int inviter) || inviter != fromId)
        {
            SocialServer.SendSystem(player, "这条组队邀请已失效");
            return;
        }

        Invites.Remove(targetId);

        if (PartyOf.ContainsKey(targetId))
        {
            SocialServer.SendSystem(player, "你已经在队伍中");
            return;
        }

        if (_readyActive) CancelReadyCheck("队伍成员变化，准备确认取消");

        var leaderPlayer = SocialServer.FindOnline(fromId);
        if (leaderPlayer == null)
        {
            SocialServer.SendSystem(player, "对方不在线");
            return;
        }

        if (PartyOf.TryGetValue(fromId, out int leaderId) && leaderId != fromId)
        {
            SocialServer.SendSystem(player, "对方不是队长");
            return;
        }

        var party = GetOrCreateParty(fromId);

        if (party.Members.Count >= MaxMembers)
        {
            SocialServer.SendSystem(player, "队伍已满");
            return;
        }

        if (!party.Members.Contains(targetId))
        {
            party.Members.Add(targetId);
            PartyOf[targetId] = fromId;
        }

        SendPartyState(party);

        SocialServer.SendSystem(player, $"你加入了 {SocialServer.NameOf(fromId)} 的队伍");
        SocialServer.SendSystem(leaderPlayer, $"{player.SocialDisplayName} 加入了队伍");
    }

    public static void Reject(Player player, int fromId)
    {
        if (player == null) return;

        int targetId = player.SocialPlayerId;

        if (!Invites.TryGetValue(targetId, out int inviter) || inviter != fromId)
        {
            SocialServer.SendSystem(player, "这条组队邀请已失效");
            return;
        }

        Invites.Remove(targetId);
        SocialServer.SendSystem(player, "已拒绝组队邀请");

        var leaderPlayer = SocialServer.FindOnline(fromId);
        if (leaderPlayer != null)
        {
            SocialServer.SendSystem(leaderPlayer, $"{player.SocialDisplayName} 拒绝了组队邀请");
        }
    }

    // ---------------------------------------------------------------- 离队/踢人

    public static void Leave(Player player)
    {
        if (player == null) return;

        int playerId = player.SocialPlayerId;

        if (!PartyOf.TryGetValue(playerId, out int leaderId))
        {
            SocialServer.SendSystem(player, "你不在队伍中");
            return;
        }

        if (_readyActive) CancelReadyCheck("队伍成员变化，准备确认取消");

        if (leaderId == playerId)
        {
            Disband(leaderId, playerId);
            return;
        }

        if (!Parties.TryGetValue(leaderId, out var party)) return;

        party.Members.Remove(playerId);
        PartyOf.Remove(playerId);

        SendPartyState(party);
        SendEmptyParty(player);

        SocialServer.SendSystem(player, "你离开了队伍");

        var leaderPlayer = SocialServer.FindOnline(leaderId);
        if (leaderPlayer != null)
        {
            SocialServer.SendSystem(leaderPlayer, $"{player.SocialDisplayName} 离开了队伍");
        }
    }

    public static void Kick(Player leader, int targetId)
    {
        if (leader == null) return;

        int leaderId = leader.SocialPlayerId;

        if (!PartyOf.TryGetValue(leaderId, out int actualLeader) || actualLeader != leaderId)
        {
            SocialServer.SendSystem(leader, "只有队长可以踢人");
            return;
        }

        if (!Parties.TryGetValue(leaderId, out var party)) return;
        if (!party.Members.Contains(targetId) || targetId == leaderId) return;

        if (_readyActive) CancelReadyCheck("队伍成员变化，准备确认取消");

        party.Members.Remove(targetId);
        PartyOf.Remove(targetId);

        SendPartyState(party);

        var target = SocialServer.FindOnline(targetId);
        if (target != null)
        {
            SendEmptyParty(target);
            SocialServer.SendSystem(target, "你被队长移出了队伍");
        }

        SocialServer.SendSystem(leader, $"已移出 {SocialServer.NameOf(targetId)}");
    }

    // ---------------------------------------------------------------- 掉线

    public static void OnPlayerLeft(int playerId)
    {
        if (_readyActive && PartyOf.TryGetValue(playerId, out int readyLeader) && readyLeader == _readyLeaderId)
        {
            CancelReadyCheck("队员掉线，准备确认取消");
        }

        if (PartyOf.TryGetValue(playerId, out int leaderId))
        {
            if (leaderId == playerId) Disband(playerId, playerId);
            else
            {
                if (Parties.TryGetValue(leaderId, out var party))
                {
                    party.Members.Remove(playerId);
                    PartyOf.Remove(playerId);
                    SendPartyState(party);

                    var leaderPlayer = SocialServer.FindOnline(leaderId);
                    if (leaderPlayer != null)
                    {
                        SocialServer.SendSystem(leaderPlayer, $"{SocialServer.NameOf(playerId)} 掉线离开了队伍");
                    }
                }
            }
        }

        // 清理和他相关的邀请
        Invites.Remove(playerId);

        var staleTargets = new List<int>();
        foreach (var pair in Invites)
        {
            if (pair.Value == playerId) staleTargets.Add(pair.Key);
        }

        foreach (int targetId in staleTargets) Invites.Remove(targetId);
    }

    // ---------------------------------------------------------------- 内部

    private static Party GetOrCreateParty(int leaderId)
    {
        if (Parties.TryGetValue(leaderId, out var party)) return party;

        party = new Party { LeaderId = leaderId };
        party.Members.Add(leaderId);

        Parties[leaderId] = party;
        PartyOf[leaderId] = leaderId;

        return party;
    }

    private static void Disband(int leaderId, int exceptPlayerId)
    {
        if (_readyActive && _readyLeaderId == leaderId) CancelReadyCheck("队伍解散，准备确认取消");

        if (!Parties.TryGetValue(leaderId, out var party))
        {
            PartyOf.Remove(leaderId);
            return;
        }

        foreach (int memberId in party.Members)
        {
            PartyOf.Remove(memberId);

            var member = SocialServer.FindOnline(memberId);

            if (member != null)
            {
                SendEmptyParty(member);

                if (memberId != exceptPlayerId)
                {
                    SocialServer.SendSystem(member, "队伍已解散");
                }
            }
        }

        Parties.Remove(leaderId);

        var staleTargets = new List<int>();
        foreach (var pair in Invites)
        {
            if (pair.Value == leaderId) staleTargets.Add(pair.Key);
        }

        foreach (int targetId in staleTargets) Invites.Remove(targetId);
    }

    private static void SendPartyState(Party party)
    {
        if (party == null || party.Members.Count == 0) return;

        var message = BuildPartyMessage(party);

        foreach (int memberId in party.Members)
        {
            var member = SocialServer.FindOnline(memberId);
            if (member != null) SocialServer.SendPartyMessage(member, message);
        }
    }

    private static SocialPartyMessage BuildPartyMessage(Party party)
    {
        var message = new SocialPartyMessage
        {
            leaderId = party.LeaderId,
            memberIds = party.Members.ToArray(),
            memberNames = new string[party.Members.Count],
        };

        for (int i = 0; i < party.Members.Count; i++)
        {
            message.memberNames[i] = SocialServer.NameOf(party.Members[i]);
        }

        return message;
    }

    private static void SendEmptyParty(Player player)
    {
        SocialServer.SendPartyMessage(player, new SocialPartyMessage
        {
            leaderId = 0,
            memberIds = new int[0],
            memberNames = new string[0],
        });
    }
}
