using System;

/// <summary>战斗相关的全局事件：怪物死亡时广播，副本物体/UI 可以订阅。</summary>
public static class CombatEvents
{
    /// <summary>任意敌人死亡时触发（参数是死亡的敌人）。</summary>
    public static event Action<EnemyHealth> EnemyDied;

    public static void RaiseEnemyDied(EnemyHealth enemy)
    {
        EnemyDied?.Invoke(enemy);
    }
}
