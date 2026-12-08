using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家装备栏：武器 1 个 + 装备 5 个部位。
/// 只存 itemId，数值从 ItemDatabase 还原；穿脱后把攻击力加成同步给 PlayerStats。
///
/// 槽位规则（按你的约定，不做扩展）：
///   武器类 → Weapon
///   装备 101~105 → Slot1~Slot5
/// </summary>
public sealed class PlayerEquipment : MonoBehaviour
{
    public enum Slot
    {
        None = 0,
        Weapon = 1,
        Slot1 = 2,
        Slot2 = 3,
        Slot3 = 4,
        Slot4 = 5,
        Slot5 = 6,
    }

    [SerializeField, Tooltip("物品总表，用来按 id 还原 ItemData")]
    private ItemDatabase database;

    [SerializeField, Tooltip("属性目标；留空自动取本物体上的 PlayerStats")]
    private PlayerStats stats;

    [SerializeField, Tooltip("强化等级来源；留空自动在场景里找，找不到就只用基础攻击")]
    private WeaponProgress progress;

    /// <summary>任意槽位变化时触发。</summary>
    public event Action Changed;

    private readonly Dictionary<Slot, string> _equipped = new Dictionary<Slot, string>();

    public ItemDatabase Database => database;

    private void Awake()
    {
        if (stats == null) stats = GetComponent<PlayerStats>();
        if (database == null) database = FindDatabase();
        if (progress == null) progress = FindObjectOfType<WeaponProgress>(true);
    }

    private void OnEnable()
    {
        if (progress != null) progress.Changed += OnProgressChanged;
    }

    private void OnDisable()
    {
        if (progress != null) progress.Changed -= OnProgressChanged;
    }

    /// <summary>强化等级变化后重算属性并通知界面。</summary>
    private void OnProgressChanged(string _)
    {
        ApplyStats();
        Changed?.Invoke();
    }

    private ItemDatabase FindDatabase()
    {
        // 场景里没有直接引用时，退而求其次找一次
        var all = Resources.FindObjectsOfTypeAll<ItemDatabase>();
        return all.Length > 0 ? all[0] : null;
    }

    public string GetEquippedId(Slot slot)
    {
        return _equipped.TryGetValue(slot, out var id) ? id : null;
    }

    public ItemData GetEquipped(Slot slot)
    {
        var id = GetEquippedId(slot);
        if (string.IsNullOrEmpty(id) || database == null) return null;

        return database.Find(id);
    }

    /// <summary>该 id 是否正被装备（任意槽位）。</summary>
    public bool IsEquipped(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;

        foreach (var pair in _equipped)
        {
            if (pair.Value == itemId) return true;
        }

        return false;
    }

    /// <summary>能否装备：必须有槽位、且不是任务/材料。</summary>
    public bool CanEquip(ItemData item, out Slot slot)
    {
        slot = Slot.None;
        if (item == null) return false;

        slot = ResolveSlot(item);

        return slot != Slot.None;
    }

    /// <summary>物品对应的槽位；不该进装备栏的返回 None。</summary>
    public static Slot ResolveSlot(ItemData item)
    {
        if (item == null) return Slot.None;

        if (item.ItemCategory == ItemData.Category.Weapon) return Slot.Weapon;
        if (item.ItemCategory != ItemData.Category.Equipment) return Slot.None;

        return (Slot)(int)item.EquipSlotKind;
    }

    /// <summary>装备（自动替换同槽位）。返回是否成功。</summary>
    public bool Equip(ItemData item)
    {
        if (item == null) return false;

        var slot = ResolveSlot(item);
        if (slot == Slot.None) return false;

        _equipped[slot] = item.ItemId;
        ApplyStats();
        Changed?.Invoke();

        QuestEvents.Report(QuestEventType.Equip, item.ItemId);

        return true;
    }

    /// <summary>卸下某个槽位。</summary>
    public bool Unequip(Slot slot)
    {
        if (!_equipped.Remove(slot)) return false;

        ApplyStats();
        Changed?.Invoke();

        return true;
    }

    /// <summary>卸下指定物品（不管在哪个槽）。</summary>
    public bool Unequip(string itemId)
    {
        Slot found = Slot.None;

        foreach (var pair in _equipped)
        {
            if (pair.Value == itemId) { found = pair.Key; break; }
        }

        return found != Slot.None && Unequip(found);
    }

    /// <summary>所有装备的攻击力总和，推给 PlayerStats。</summary>
    private void ApplyStats()
    {
        if (stats == null) return;

        float bonus = 0f;

        foreach (var pair in _equipped)
        {
            if (database == null) break;

            var item = database.Find(pair.Value);
            if (item == null) continue;

            // 有强化进度就以「含强化成长」的攻击为准，否则用基础攻击
            bonus += progress != null ? progress.GetAttack(item) : item.AttackBonus;
        }

        stats.SetEquipmentAttackBonus(bonus);
    }

    /// <summary>导出给存档用。</summary>
    public System.Collections.Generic.List<EquippedItem> Snapshot()
    {
        var list = new System.Collections.Generic.List<EquippedItem>();

        foreach (var pair in _equipped)
        {
            list.Add(new EquippedItem { slot = (int)pair.Key, itemId = pair.Value });
        }

        return list;
    }

    /// <summary>读档还原装备。</summary>
    public void LoadFrom(System.Collections.Generic.List<EquippedItem> items)
    {
        _equipped.Clear();

        if (items != null)
        {
            foreach (var entry in items)
            {
                if (entry == null || string.IsNullOrEmpty(entry.itemId)) continue;

                _equipped[(Slot)entry.slot] = entry.itemId;
            }
        }

        ApplyStats();
        Changed?.Invoke();
    }
}
