using UnityEngine;

/// <summary>
/// 伤害公式集中处。以前攻击力、防御、暴击散落在各个脚本里，这里统一：
///
///   实际伤害 = 基础伤害 × (攻击力 / 100) × 暴击倍率 × 100 / (100 + 目标防御)
///
/// 其中「攻击力 / 100」这一项是刻意设计的：攻击力默认 100，
/// 所以迁表之后所有现有数值的伤害结果与改造前**完全一致**，
/// 以后再靠装备/等级把攻击力堆上去，伤害才会跟着涨。
/// </summary>
public static class DamageCalculator
{
    /// <summary>攻击力基准值。等于它时，伤害与改造前一致。</summary>
    public const float ReferenceAttack = 100f;

    /// <summary>防御减伤常数：防御 = 100 时受到的伤害减半。</summary>
    public const float DefenseConstant = 100f;

    /// <summary>
    /// 计算出手方的伤害（不含目标防御，防御由受击方结算）。
    /// </summary>
    /// <param name="baseDamage">招式表里的伤害基数</param>
    /// <param name="attack">出手方攻击力</param>
    /// <param name="critRate">暴击率 0~1</param>
    /// <param name="critDamage">暴击伤害增量</param>
    /// <param name="crit">本次是否暴击</param>
    public static int ComputeOutgoing(int baseDamage, float attack, float critRate, float critDamage, out bool crit)
    {
        crit = critRate > 0f && Random.value < critRate;

        float damage = baseDamage * Mathf.Max(0f, attack) / ReferenceAttack;
        if (crit) damage *= 1f + Mathf.Max(0f, critDamage);

        // 至少 1 点，避免高防御把伤害压成 0 之后看起来像"没打中"
        return Mathf.Max(1, Mathf.RoundToInt(damage));
    }

    /// <summary>受击方结算防御减伤。</summary>
    public static int ApplyDefense(int damage, float defense)
    {
        if (defense <= 0f) return damage;

        float factor = DefenseConstant / (DefenseConstant + defense);
        return Mathf.Max(1, Mathf.RoundToInt(damage * factor));
    }
}
