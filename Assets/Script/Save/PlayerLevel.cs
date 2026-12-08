using System;
using UnityEngine;

/// <summary>
/// 角色等级：点击 LevelUp 升一级，每级 攻击+2 / 生命+10 / 防御+1。
/// 数值通过 PlayerStats 的等级加成通道生效，面板文字由 StatsLabel 刷新。
/// </summary>
public sealed class PlayerLevel : MonoBehaviour
{
    [SerializeField, Min(1)] private int level = 1;

    [SerializeField, Min(1)] private int maxLevel = 90;

    [SerializeField, Min(0), Tooltip("每级攻击加成")]
    private int attackPerLevel = 2;

    [SerializeField, Min(0), Tooltip("每级生命加成")]
    private int healthPerLevel = 10;

    [SerializeField, Min(0), Tooltip("每级防御加成")]
    private int defensePerLevel = 1;

    [SerializeField, Tooltip("属性目标；留空自动取本物体上的 PlayerStats")]
    private PlayerStats stats;

    public event Action<int> Changed;

    public int Level => level;

    public int MaxLevel => maxLevel;

    private void Awake()
    {
        if (stats == null) stats = GetComponent<PlayerStats>();

        ApplyStats();
    }

    /// <summary>读档用：直接设置等级并重算属性。</summary>
    public void SetLevel(int value)
    {
        level = Mathf.Clamp(value, 1, maxLevel);
        ApplyStats();
        Changed?.Invoke(level);
    }

    /// <summary>升一级；已满级返回 false。</summary>
    public bool LevelUp()
    {
        if (level >= maxLevel) return false;

        level++;
        ApplyStats();
        Changed?.Invoke(level);
        QuestEvents.Report(QuestEventType.LevelUp, null, 1);

        return true;
    }

    /// <summary>把等级加成推给 PlayerStats。</summary>
    private void ApplyStats()
    {
        if (stats == null) return;

        int steps = level - 1;

        stats.SetLevelBonus(steps * attackPerLevel, steps * healthPerLevel, steps * defensePerLevel);
    }
}
