using UnityEngine;

/// <summary>
/// 玩家属性读数：把 CharacterData 包一层，供战斗代码取用。
/// 没配表时退回基准值（攻击 100 / 防御 0 / 暴击 0），行为与改造前一致。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerStats : MonoBehaviour
{
    [SerializeField, Tooltip("角色数据表；留空则使用基准值")]
    private CharacterData data;

    public CharacterData Data => data;

    public float Attack => (data != null ? data.Attack : DamageCalculator.ReferenceAttack) + _equipmentAttackBonus;

    private float _equipmentAttackBonus;

    /// <summary>装备提供的攻击力加成（由 PlayerEquipment 推送）。</summary>
    public void SetEquipmentAttackBonus(float bonus)
    {
        _equipmentAttackBonus = Mathf.Max(0f, bonus);
    }

    public float Defense => data != null ? data.Defense : 0f;

    public float CritRate => data != null ? data.CritRate : 0f;

    public float CritDamage => data != null ? data.CritDamage : 0f;

    /// <summary>表里配的最大生命；没配表返回 0，由调用方决定用什么兜底。</summary>
    public float MaxHealth => data != null ? data.MaxHealth : 0f;

    /// <summary>运行时替换数据表（换角色/读档时用）。</summary>
    public void SetData(CharacterData value)
    {
        data = value;
    }
}
