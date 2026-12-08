using System;

/// <summary>
/// 全局任务事件总线。
///
/// 任何玩法系统只要在"事情发生"时调一次：
///   QuestEvents.Report(QuestEventType.Fish, "fish_carp", 1);
/// 任务系统就会自动匹配、推进、完成。新系统接入不需要改任务代码。
///
/// 已有系统已经接好：
///   敌人死亡 / 采集 / 开宝箱 / 解锁锚点
/// </summary>
public static class QuestEvents
{
    public struct Notice
    {
        public QuestEventType Type;
        public string TargetId;
        public int Amount;
    }

    /// <summary>发生了一次任务事件（任务系统订阅它）。</summary>
    public static event Action<Notice> Occurred;

    public static void Report(QuestEventType type, string targetId = null, int amount = 1)
    {
        if (amount <= 0) return;

        Occurred?.Invoke(new Notice { Type = type, TargetId = targetId, Amount = amount });
    }

    // 便捷入口：语义清楚一点，也方便以后统一改名
    public static void Kill(string enemyId = null, int amount = 1) => Report(QuestEventType.Kill, enemyId, amount);

    public static void Gather(string itemId = null, int amount = 1) => Report(QuestEventType.Gather, itemId, amount);

    public static void OpenChest(string chestId = null) => Report(QuestEventType.OpenChest, chestId);

    public static void UnlockAnchor(string anchorId = null) => Report(QuestEventType.UnlockAnchor, anchorId);

    public static void Plant(string seedId = null) => Report(QuestEventType.Plant, seedId);

    public static void Harvest(string cropId = null, int amount = 1) => Report(QuestEventType.Harvest, cropId, amount);

    public static void Gacha(int count = 1) => Report(QuestEventType.Gacha, null, count);

    public static void Fish(string fishId = null) => Report(QuestEventType.Fish, fishId);

    public static void Buy(string itemId = null, int amount = 1) => Report(QuestEventType.Buy, itemId, amount);

    public static void Talk(string npcId = null) => Report(QuestEventType.Talk, npcId);

    public static void Teleport(string anchorId = null) => Report(QuestEventType.Teleport, anchorId);

    public static void Equip(string itemId = null) => Report(QuestEventType.Equip, itemId);

    public static void Upgrade(string itemId = null) => Report(QuestEventType.Upgrade, itemId);

    public static void LevelUp(int level = 1) => Report(QuestEventType.LevelUp, null, level);

    public static void AddFriend(int playerId = 0) => Report(QuestEventType.AddFriend, playerId.ToString());

    public static void PrivateChat(int playerId = 0) => Report(QuestEventType.PrivateChat, playerId.ToString());

    public static void DungeonClear() => Report(QuestEventType.DungeonClear);
}
