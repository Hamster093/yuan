using UnityEngine;

/// <summary>
/// 伤害入口：单机/服务器直接结算，客户端对“联机敌人”改为把伤害上报服务器。
/// 攻击方脚本（MeleeAttack / AttackHitbox / WeaponHitbox）统一走这里。
/// </summary>
public static class CombatNetwork
{
    public static void ApplyDamage(IDamageable target, int amount, Vector3 point, Vector3 direction, Component source)
    {
        if (target == null) return;

        var enemy = target as EnemyHealth;

        if (enemy != null)
        {
            var networked = enemy.GetComponent<NetworkEnemy>();

            if (networked != null && !networked.isServer)
            {
                var player = source != null ? source.GetComponentInParent<Player>() : null;

                if (player != null && player.isLocalPlayer)
                {
                    player.RequestEnemyDamage(networked.netId, amount, point, direction);
                }

                return;
            }
        }

        target.TakeDamage(amount, point, direction);
    }
}
