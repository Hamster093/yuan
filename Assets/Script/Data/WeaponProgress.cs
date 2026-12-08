using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器强化等级：按物品 id 记等级，不占用背包格子。
/// 攻击力成长与金币消耗都从这里算，UI 只读不算。
/// </summary>
public sealed class WeaponProgress : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxLevel = 20;

    [SerializeField, Min(0), Tooltip("每升一级加多少攻击力")]
    private int attackPerLevel = 3;

    /// <summary>等级变化时触发，参数为物品 id。</summary>
    public event Action<string> Changed;

    private readonly Dictionary<string, int> _levels = new Dictionary<string, int>();

    public int MaxLevel => maxLevel;

    public int AttackPerLevel => attackPerLevel;

    public int GetLevel(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 1;

        return _levels.TryGetValue(itemId, out int level) ? level : 1;
    }

    /// <summary>强化后攻击力 = 基础攻击 + (等级-1) × 每级成长。</summary>
    public int GetAttack(ItemData weapon)
    {
        if (weapon == null) return 0;

        return weapon.AttackBonus + (GetLevel(weapon.ItemId) - 1) * attackPerLevel;
    }

    /// <summary>本次强化消耗 = 武器基数 × 当前等级。</summary>
    public int GetCost(ItemData weapon)
    {
        if (weapon == null) return 0;

        return weapon.EnhanceCostBase * GetLevel(weapon.ItemId);
    }

    public bool IsMaxLevel(ItemData weapon)
    {
        return weapon == null || GetLevel(weapon.ItemId) >= maxLevel;
    }

    /// <summary>升一级（不管金币，金币由调用方先扣）。返回新等级。</summary>
    public int LevelUp(ItemData weapon)
    {
        if (weapon == null) return 1;

        int level = Mathf.Min(maxLevel, GetLevel(weapon.ItemId) + 1);
        _levels[weapon.ItemId] = level;

        Changed?.Invoke(weapon.ItemId);
        QuestEvents.Report(QuestEventType.Upgrade, weapon.ItemId);

        return level;
    }
}
