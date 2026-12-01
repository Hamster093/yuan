using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 跨场景的玩家进度（金币 / 等级 / 装备）。
///
/// 为什么需要它：Player 在切场景时是重新生成的实例，
/// 组件上的运行时数据会丢。这里把最新值存在静态字段里，
/// 新场景的 Player 一出现就套用回去。
///
/// 不需要在场景里挂任何东西，启动时自动运行。
/// </summary>
public static class PlayerProgress
{
    public static bool HasState { get; private set; }

    public static int Gold { get; private set; }
    public static int Level { get; private set; } = 1;
    public static List<EquippedItem> Equipped { get; private set; } = new List<EquippedItem>();

    /// <summary>把当前数值记下来（每次变化都会被调用）。</summary>
    public static void Store(int gold, int level, List<EquippedItem> equipped)
    {
        Gold = gold;
        Level = level;
        Equipped = equipped ?? new List<EquippedItem>();
        HasState = true;
    }

    /// <summary>从场景里的 Player 读取并存储。</summary>
    public static void CaptureFrom(GameObject player)
    {
        if (player == null) return;

        var wallet = player.GetComponent<PlayerWallet>();
        var level = player.GetComponent<PlayerLevel>();
        var equipment = player.GetComponent<PlayerEquipment>();

        Store(
            wallet != null ? wallet.Gold : Gold,
            level != null ? level.Level : Level,
            equipment != null ? equipment.Snapshot() : Equipped);
    }

    /// <summary>把存下来的数值套到新场景的 Player 上。</summary>
    public static void ApplyTo(GameObject player)
    {
        if (player == null || !HasState) return;

        var wallet = player.GetComponent<PlayerWallet>();
        if (wallet != null && wallet.Gold != Gold) wallet.SetGold(Gold);

        var level = player.GetComponent<PlayerLevel>();
        if (level != null && level.Level != Level) level.SetLevel(Level);

        var equipment = player.GetComponent<PlayerEquipment>();
        if (equipment != null) equipment.LoadFrom(Equipped);
    }

    /// <summary>读档时用：直接覆盖状态。</summary>
    public static void Restore(int gold, int level, List<EquippedItem> equipped)
    {
        Store(gold, level, equipped);
    }

    public static void Reset()
    {
        HasState = false;
        Gold = 0;
        Level = 1;
        Equipped = new List<EquippedItem>();
    }
}

/// <summary>
/// 自动把 PlayerProgress 接到每个场景新生成的 Player 上。
/// 用 SceneManager.sceneLoaded，不依赖场景里挂脚本。
/// </summary>
public static class PlayerProgressSync
{
    private static GameObject _bound;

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
        var player = Object.FindObjectOfType<Player>(true);
        if (player == null) return;

        var root = player.gameObject;
        if (_bound == root) return;

        _bound = root;

        // 先套用上个场景留下的进度，再挂监听记录新变化
        PlayerProgress.ApplyTo(root);

        var wallet = root.GetComponent<PlayerWallet>();
        if (wallet != null) wallet.Changed += OnGoldChanged;

        var level = root.GetComponent<PlayerLevel>();
        if (level != null) level.Changed += OnLevelChanged;

        var equipment = root.GetComponent<PlayerEquipment>();
        if (equipment != null) equipment.Changed += OnEquipmentChanged;

        // 首个场景也要先记一次，否则第一次切场景时状态还是空的
        Capture();

        Debug.Log($"[PROGRESS] 已同步到新场景的 Player：金币 {PlayerProgress.Gold}，等级 {PlayerProgress.Level}");
    }

    private static void OnGoldChanged(int _)
    {
        Capture();
    }

    private static void OnLevelChanged(int _)
    {
        Capture();
    }

    private static void OnEquipmentChanged()
    {
        Capture();
    }

    private static void Capture()
    {
        if (_bound == null) return;

        PlayerProgress.CaptureFrom(_bound);
    }
}
