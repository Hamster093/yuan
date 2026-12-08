using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 联机战斗/场景请求：
///   - 客户端攻击联机敌人 → 上报服务器结算
///   - 客户端请求进副本 / 离开副本 → 服务器 ServerChangeScene
///   - 客户端请求开怪 → 服务器让 DungeonPortal 刷网络敌人
/// </summary>
public sealed partial class Player
{
    public void RequestEnemyDamage(uint enemyNetId, int amount, Vector3 point, Vector3 direction)
    {
        if (!isLocalPlayer) return;

        CmdRequestEnemyDamage(enemyNetId, amount, point, direction);
    }

    [Command]
    private void CmdRequestEnemyDamage(uint enemyNetId, int amount, Vector3 point, Vector3 direction)
    {
        if (!NetworkServer.active) return;

        if (amount <= 0 || amount > 10000) return;

        if (!NetworkServer.spawned.TryGetValue(enemyNetId, out var identity) || identity == null) return;

        // 基础距离校验，避免远程改包打全图
        if (Vector3.Distance(transform.position, identity.transform.position) > 12f) return;

        var enemy = identity.GetComponent<NetworkEnemy>();
        if (enemy == null) return;

        enemy.ServerApplyDamage(amount, point, direction);
    }

    public void RequestDungeonStart()
    {
        if (!isLocalPlayer) return;

        CmdRequestDungeonStart();
    }

    [Command]
    private void CmdRequestDungeonStart()
    {
        if (!NetworkServer.active) return;
        if (SceneManager.GetActiveScene().name != "BossArena") return;

        if (!SocialPartyServer.CanStartDungeon(SocialPlayerId))
        {
            SocialServer.SendSystem(this, "只有队长可以开怪");
            return;
        }

        var portal = FindObjectOfType<DungeonPortal>();
        if (portal != null) portal.ServerStartFight();
    }

    public void RequestScene(string sceneName)
    {
        if (!isLocalPlayer) return;

        CmdRequestScene(sceneName);
    }

    [Command]
    private void CmdRequestScene(string sceneName)
    {
        if (!NetworkServer.active) return;

        if (sceneName != "BossArena" && sceneName != "GameScenes")
        {
            Debug.LogWarning($"[NET] 拒绝切换到场景：{sceneName}");
            return;
        }

        // 进副本：队长可能要先发起准备确认
        if (sceneName == "BossArena")
        {
            SocialPartyServer.RequestDungeon(this);
            return;
        }

        if (!SocialPartyServer.CanStartDungeon(SocialPlayerId))
        {
            SocialServer.SendSystem(this, "只有队长可以带队伍离开副本");
            return;
        }

        NetworkManager.singleton.ServerChangeScene(sceneName);
    }
}
