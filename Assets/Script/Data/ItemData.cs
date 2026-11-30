using UnityEngine;

/// <summary>
/// 物品数据表。背包只存 itemId + 数量，显示时按 id 查这张表，
/// 所以存档里不冗余存名字/图标，改表就能统一改所有同类物品。
/// </summary>
[CreateAssetMenu(fileName = "ItemData", menuName = "Game/物品数据", order = 2)]
public sealed class ItemData : ScriptableObject
{
    public enum Category
    {
        Material = 0,    // 材料：矿石、植物，可堆叠
        Consumable = 1,  // 消耗品：料理、药
        Weapon = 2,      // 武器：不可堆叠，可装备
        Quest = 3,       // 任务道具：不可丢弃
        Equipment = 4,   // 装备：护甲/配件等，可在强化页筛选
    }

    [SerializeField, Tooltip("程序内唯一标识，存档按它存")]
    private string itemId = "item_01";

    [SerializeField] private string displayName = "物品";

    [SerializeField] private Category category = Category.Material;

    [SerializeField, Range(1, 5), Tooltip("品质 1~5 星")]
    private int rarity = 1;

    [SerializeField, Min(1), Tooltip("单格堆叠上限。武器这类填 1")]
    private int maxStack = 999;

    [SerializeField, Tooltip("背包图标，可留空")]
    private Sprite icon;

    [SerializeField, TextArea(1, 3)] private string description;

    [Header("装备数值（武器才用）")]
    [SerializeField, Min(0), Tooltip("基础攻击力；强化每级按 weaponAttackPerLevel 递增")]
    private int attackBonus;

    [SerializeField, Min(0), Tooltip("强化一级需要的金币基数，实际消耗 = 基数 × 当前等级")]
    private int enhanceCostBase = 500;

    [Header("装备槽位（武器/装备用）")]
    [SerializeField, Tooltip("武器填 Weapon；101~105 分别填 Slot1~Slot5")]
    private EquipSlot equipSlot = EquipSlot.None;

    /// <summary>装备槽位，数值顺序与 PlayerEquipment.Slot 一致。</summary>
    public enum EquipSlot
    {
        None = 0,
        Weapon = 1,
        Slot1 = 2,
        Slot2 = 3,
        Slot3 = 4,
        Slot4 = 5,
        Slot5 = 6,
    }

    public EquipSlot EquipSlotKind => equipSlot;

    public string ItemId => itemId;
    public string DisplayName => displayName;
    public Category ItemCategory => category;
    public int Rarity => rarity;
    public int MaxStack => maxStack;
    public Sprite Icon => icon;
    public string Description => description;
    public int AttackBonus => attackBonus;
    public int EnhanceCostBase => enhanceCostBase;

    /// <summary>能不能在背包里叠在一起。</summary>
    public bool Stackable => maxStack > 1;

    public bool IsWeapon => category == Category.Weapon;
}
