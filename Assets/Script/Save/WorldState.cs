using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 跨场景的世界状态：背包、仓库、任务进度、已解锁锚点。
/// 由 GameBootstrap 负责"切换时套用 / 变化时记录"，这里只存数据。
/// </summary>
public static class WorldState
{
    public static bool HasState { get; private set; }

    public static List<ItemStack> Backpack { get; private set; } = new List<ItemStack>();
    public static List<ItemStack> Warehouse { get; private set; } = new List<ItemStack>();
    public static List<QuestProgress> Quests { get; private set; } = new List<QuestProgress>();
    public static List<string> Anchors { get; private set; } = new List<string>();

    public static void Store(List<ItemStack> backpack, List<ItemStack> warehouse,
        List<QuestProgress> quests, List<string> anchors)
    {
        Backpack = backpack ?? new List<ItemStack>();
        Warehouse = warehouse ?? new List<ItemStack>();
        Quests = quests ?? new List<QuestProgress>();
        Anchors = anchors ?? new List<string>();
        HasState = true;
    }

    /// <summary>从当前场景抓一份状态。</summary>
    public static void CaptureFromScene()
    {
        var backpack = FindInventory("BackpackInventory");
        var warehouse = FindInventory("WarehouseInventory");
        var quests = Object.FindObjectOfType<QuestManager>(true);

        Store(
            backpack != null ? backpack.Snapshot() : Backpack,
            warehouse != null ? warehouse.Snapshot() : Warehouse,
            quests != null ? quests.Snapshot() : Quests,
            AnchorRegistry.Snapshot());
    }

    /// <summary>把状态套到当前场景。</summary>
    public static void ApplyToScene()
    {
        if (!HasState) return;

        var backpack = FindInventory("BackpackInventory");
        if (backpack != null && Backpack.Count > 0) backpack.LoadFrom(Backpack);

        var warehouse = FindInventory("WarehouseInventory");
        if (warehouse != null && Warehouse.Count > 0) warehouse.LoadFrom(Warehouse);

        var quests = Object.FindObjectOfType<QuestManager>(true);
        if (quests != null) quests.LoadFrom(Quests);

        AnchorRegistry.LoadUnlocked(Anchors);
    }

    public static void Restore(List<ItemStack> backpack, List<ItemStack> warehouse,
        List<QuestProgress> quests, List<string> anchors)
    {
        Store(backpack, warehouse, quests, anchors);
    }

    public static void Reset()
    {
        HasState = false;
        Backpack = new List<ItemStack>();
        Warehouse = new List<ItemStack>();
        Quests = new List<QuestProgress>();
        Anchors = new List<string>();
    }

    public static Inventory FindInventory(string name)
    {
        foreach (var inventory in Object.FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == name) return inventory;
        }

        return null;
    }
}
