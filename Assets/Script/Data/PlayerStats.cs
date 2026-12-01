using UnityEngine;

/// <summary>
/// 玩家属性读数：把 CharacterData 包一层，叠加「装备」与「等级」两类加成。
/// 没配表时退回基准值（攻击 100 / 防御 0 / 暴击 0），行为与改造前一致。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerStats : MonoBehaviour
{
    [SerializeField, Tooltip("角色数据表；留空则使用基准值")]
    private CharacterData data;

    public CharacterData Data => data;

    /// <summary>攻击 = 基础 + 装备 + 等级。</summary>
    public float Attack => (data != null ? data.Attack : DamageCalculator.ReferenceAttack) + _equipmentAttackBonus + _levelAttack;

    /// <summary>防御 = 基础 + 等级。</summary>
    public float Defense => (data != null ? data.Defense : 0f) + _levelDefense;

    public float CritRate => data != null ? data.CritRate : 0f;

    public float CritDamage => data != null ? data.CritDamage : 0f;

    /// <summary>最大生命 = 基础 + 等级。</summary>
    public float MaxHealth => (data != null ? data.MaxHealth : 0f) + _levelHealth;

    /// <summary>装备提供的攻击力加成（由 PlayerEquipment 推送）。</summary>
    public void SetEquipmentAttackBonus(float bonus)
    {
        _equipmentAttackBonus = Mathf.Max(0f, bonus);
    }

    /// <summary>等级带来的属性加成（由 PlayerLevel 推送）。</summary>
    public void SetLevelBonus(float attack, float health, float defense)
    {
        _levelAttack = Mathf.Max(0f, attack);
        _levelHealth = Mathf.Max(0f, health);
        _levelDefense = Mathf.Max(0f, defense);
    }

    private float _equipmentAttackBonus;
    private float _levelAttack;
    private float _levelHealth;
    private float _levelDefense;

    /// <summary>诊断用：装备提供的攻击加成。</summary>
    public float EquipmentAttackBonus => _equipmentAttackBonus;

    /// <summary>诊断用：等级提供的攻击加成。</summary>
    public float LevelAttackBonus => _levelAttack;

    /// <summary>诊断用：表里的基础攻击。</summary>
    public float BaseAttack => data != null ? data.Attack : DamageCalculator.ReferenceAttack;

    /// <summary>运行时替换数据表（换角色/读档时用）。</summary>
    public void SetData(CharacterData value)
    {
        data = value;
    }
}
