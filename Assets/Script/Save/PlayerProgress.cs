using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 跨场景的玩家进度（金币 / 等级 / 装备）。
///
/// Player 在切场景时是重新生成的实例，组件上的运行时数据会丢。
/// 这里把最新值存在静态字段里，由 GameBootstrap 在新场景套用回去。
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
