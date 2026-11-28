using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌人登记表：避免每帧/每次挥刀都 FindObjectsOfType 扫全场。
/// EnemyHealth 在 OnEnable/OnDisable 里自动登记与注销。
/// </summary>
public static class EnemyRegistry
{
    private static readonly List<EnemyHealth> Enemies = new List<EnemyHealth>();

    /// <summary>当前登记的敌人（可能包含已死亡的，用 Count 判断存活请调用 Alive）。</summary>
    public static IReadOnlyList<EnemyHealth> All => Enemies;

    /// <summary>存活敌人数量（会顺手清理空引用）。</summary>
    public static int AliveCount
    {
        get
        {
            Prune();
            int count = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i] != null && !Enemies[i].IsDead) count++;
            }

            return count;
        }
    }

    public static void Register(EnemyHealth enemy)
    {
        if (enemy == null || Enemies.Contains(enemy)) return;

        Enemies.Add(enemy);
    }

    public static void Unregister(EnemyHealth enemy)
    {
        if (enemy == null) return;

        Enemies.Remove(enemy);
    }

    /// <summary>找离 origin 最近的存活敌人，没有则返回 null。</summary>
    public static EnemyHealth FindNearest(Vector3 origin, float maxDistance)
    {
        Prune();

        EnemyHealth best = null;
        float bestDistance = maxDistance;

        for (int i = 0; i < Enemies.Count; i++)
        {
            var enemy = Enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            float distance = Vector3.Distance(origin, enemy.transform.position);
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = enemy;
        }

        return best;
    }

    private static void Prune()
    {
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            if (Enemies[i] == null) Enemies.RemoveAt(i);
        }
    }
}
