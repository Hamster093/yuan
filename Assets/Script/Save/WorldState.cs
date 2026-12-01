using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 跨场景的世界状态：背包、仓库、任务进度。
///
/// 和 PlayerProgress 一样是静态缓存：
///   数据变化 → 存下来；新场景加载完 → 套回去。
/// 文件和存档系统（SaveSystem）互相独立，它只负责"切场景不丢"。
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

/// <summary>
/// 自动把 WorldState 接到每个新场景：加载后套用，变化后记录。
/// 不依赖场景里挂脚本。
/// </summary>
public static class WorldStateSync
{
    private static Inventory _backpack;
    private static Inventory _warehouse;
    private static QuestManager _quests;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        Bind();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Bind();
    }

    private static void Bind()
    {
        _backpack = WorldState.FindInventory("BackpackInventory");
        _warehouse = WorldState.FindInventory("WarehouseInventory");
        _quests = Object.FindObjectOfType<QuestManager>(true);

        // 先套用上一场景的状态
        WorldState.ApplyToScene();

        // 再订阅变化，随时记录
        if (_backpack != null) _backpack.Changed += Capture;
        if (_warehouse != null) _warehouse.Changed += Capture;
        if (_quests != null) _quests.Changed += Capture;

        AnchorRegistry.UnlockChanged -= CaptureAnchors;
        AnchorRegistry.UnlockChanged += CaptureAnchors;

        // 首个场景也要记一次，避免第一次切场景时状态是空的
        WorldState.CaptureFromScene();

        Debug.Log("[WORLD] 世界状态已同步：背包 "
                  + (_backpack != null ? _backpack.Stacks.Count : 0) + " 格，仓库 "
                  + (_warehouse != null ? _warehouse.Stacks.Count : 0) + " 格");
    }

    private static void Capture()
    {
        WorldState.CaptureFromScene();
    }

    private static void CaptureAnchors()
    {
        WorldState.CaptureFromScene();
    }
}
