using UnityEditor;
using UnityEngine;

/// <summary>
/// 背包/仓库/存档的调试入口：
///   - 把物品总表里的所有物品放进仓库（每种至少一份）
///   - 保存 / 读取本地存档
///
/// 菜单在 Tools/存档 下。
/// </summary>
public static class InventoryDebugMenu
{
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    [MenuItem("Tools/存档/把物品全部放入仓库", false, 70)]
    public static void SeedWarehouse()
    {
        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
        if (database == null)
        {
            Debug.LogError($"[SEED] 找不到 {DatabasePath}");
            return;
        }

        Inventory warehouse = null;
        foreach (var inventory in Object.FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == "WarehouseInventory") { warehouse = inventory; break; }
        }

        if (warehouse == null)
        {
            Debug.LogError("[SEED] 场景里没有 WarehouseInventory");
            return;
        }

        int added = 0;
        int[] amounts = { 348, 578, 633, 1485, 27700, 66, 486, 482, 258, 180, 140, 185 };

        foreach (var item in database.All)
        {
            if (item == null) continue;

            int have = warehouse.CountOf(item.ItemId);
            if (have > 0) continue;   // 已有就不重复塞

            int amount = item.MaxStack > 1 ? amounts[added % amounts.Length] : 1;
            warehouse.Add(item, amount);
            added++;
        }

        Debug.Log($"[SEED] 仓库新增 {added} 种物品，当前 {warehouse.SlotCount}/{warehouse.SlotCapacity}");
    }

    [MenuItem("Tools/存档/保存当前进度", false, 71)]
    public static void SaveNow()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[SAVE] 请在 Play 模式下保存（需要运行时的玩家/背包状态）");
            return;
        }

        var data = SaveSystem.Capture();

        bool ok = SaveSystem.Save(data);
        Debug.Log(ok
            ? $"[SAVE] 已保存：场景 {data.sceneName}，金币 {data.gold}，背包 {data.inventory.Count} 格 → {SaveSystem.DefaultPath}"
            : "[SAVE] 保存失败，看上面的错误");
    }

    [MenuItem("Tools/存档/读取存档", false, 72)]
    public static void LoadNow()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[SAVE] 请在 Play 模式下读取");
            return;
        }

        var data = SaveSystem.Load();
        if (data == null)
        {
            Debug.LogWarning("[SAVE] 没有存档文件");
            return;
        }

        SaveSystem.Apply(data);
        Debug.Log($"[SAVE] 已读取：金币 {data.gold}，背包 {data.inventory.Count} 格");
    }

    [MenuItem("Tools/存档/删除存档", false, 73)]
    public static void DeleteSave()
    {
        bool ok = SaveSystem.Delete();
        Debug.Log(ok ? "[SAVE] 已删除存档" : "[SAVE] 没有存档文件");
    }
}
