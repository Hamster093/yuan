using UnityEngine;

/// <summary>
/// 角色数据表：玩家与可玩角色的基础属性。
/// 数值从 prefab 迁到资产之后，调平衡只改这里，不用动预制体。
/// </summary>
[CreateAssetMenu(fileName = "CharacterData", menuName = "Game/角色数据", order = 0)]
public sealed class CharacterData : ScriptableObject
{
    [SerializeField, Tooltip("程序内标识，存档/装备用")]
    private string characterId = "player";

    [SerializeField] private string displayName = "主角";

    [Header("生命")]
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    [Header("攻击")]
    [SerializeField, Min(0f), Tooltip("攻击力基准。100 = 与迁表之前的伤害数值完全一致")]
    private float attack = 100f;

    [SerializeField, Min(0f), Tooltip("防御。减伤公式 100 / (100 + 防御)")]
    private float defense;

    [Header("暴击")]
    [SerializeField, Range(0f, 1f)] private float critRate;

    [SerializeField, Min(0f), Tooltip("暴击伤害增量，0.5 表示 1.5 倍")]
    private float critDamage = 0.5f;

    public string CharacterId => characterId;
    public string DisplayName => displayName;
    public float MaxHealth => maxHealth;
    public float Attack => attack;
    public float Defense => defense;
    public float CritRate => critRate;
    public float CritDamage => critDamage;
}
