using UnityEditor;
using UnityEngine;

/// <summary>
/// 按物品 id 补全装备槽位：
///   weapon_xxx → Weapon
///   equip_101~105 → Slot1~Slot5（按末尾编号 1~5）
///
/// 菜单：Tools/素材/补全装备槽位
/// 可重复执行；只改 equipSlot，不动其他字段。
/// </summary>
public static class EquipSlotFixMenu
{
    const string ItemFolder = "Assets/Data/Items";

    [MenuItem("Tools/素材/补全装备槽位", false, 61)]
    public static void Fix()
    {
        var guids = AssetDatabase.FindAssets("t:ItemData", new[] { ItemFolder });
        int fixedCount = 0;

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null) continue;

            var slot = Resolve(item);
            if (slot == ItemData.EquipSlot.None) continue;

            var so = new SerializedObject(item);
            var prop = so.FindProperty("equipSlot");
            if (prop == null) continue;
            if (prop.enumValueIndex == (int)slot) continue;

            prop.enumValueIndex = (int)slot;
            so.ApplyModifiedPropertiesWithoutUndo();
            fixedCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[EQUIP] 补全完成，更新 {fixedCount} 个物品的槽位");
    }

    static ItemData.EquipSlot Resolve(ItemData item)
    {
        string id = item.ItemId;

        if (item.ItemCategory == ItemData.Category.Weapon) return ItemData.EquipSlot.Weapon;

        if (item.ItemCategory != ItemData.Category.Equipment) return ItemData.EquipSlot.None;

        // equip_101 → Slot1 …… equip_105 → Slot5
        if (id.Length >= 3 && int.TryParse(id.Substring(id.Length - 3), out int number))
        {
            int slotIndex = number % 100;   // 101 → 1

            if (slotIndex >= 1 && slotIndex <= 5)
            {
                return (ItemData.EquipSlot)((int)ItemData.EquipSlot.Slot1 + slotIndex - 1);
            }
        }

        return ItemData.EquipSlot.Slot1;
    }
}
