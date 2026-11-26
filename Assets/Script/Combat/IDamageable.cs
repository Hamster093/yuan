using UnityEngine;

/// <summary>可受击对象的最小接口。敌人、木桩实现它即可接收伤害。</summary>
public interface IDamageable
{
    void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection);
}
