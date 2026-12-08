using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// 副本结算：清场后每个客户端独立弹结算，全部确认后服务器统一切回主城。
///
/// 注意：Mirror 单场景服务器不能让不同玩家同时处于不同 Scene，
/// 所以这里做的是“独立确认、全部确认后统一离场”，不是真正各自回主城。
/// </summary>
public static class DungeonSettlementServer
{
    public const int RewardGold = 10086;

    private static bool _active;
    private static readonly HashSet<int> _confirmed = new HashSet<int>();

    public static void Begin(int gold)
    {
        if (!NetworkServer.active) return;

        _active = true;
        _confirmed.Clear();

        NetworkServer.SendToAll(new DungeonClearMessage { gold = gold });

        Debug.Log($"[DUNGEON] 结算面板已发送，金币 {gold}");
    }

    public static void Confirm(Player player)
    {
        if (!_active || player == null) return;

        _confirmed.Add(player.SocialPlayerId);

        if (!AllConfirmed()) return;

        _active = false;
        _confirmed.Clear();

        if (NetworkManager.singleton != null)
        {
            NetworkManager.singleton.ServerChangeScene("GameScenes");
        }
    }

    public static void Reset()
    {
        _active = false;
        _confirmed.Clear();
    }

    private static bool AllConfirmed()
    {
        int count = 0;

        foreach (var player in Object.FindObjectsOfType<Player>())
        {
            if (player == null || player.connectionToClient == null) continue;

            count++;

            if (!_confirmed.Contains(player.SocialPlayerId)) return false;
        }

        return count > 0;
    }
}
