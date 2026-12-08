using System;
using UnityEngine;

/// <summary>
/// 任务可监听的事件类型。
/// 新系统（种植/钓鱼/抽卡/商店）接入时，在这里加一个枚举值即可，不用改任务逻辑。
/// </summary>
public enum QuestEventType
{
    Kill = 0,
    Gather = 1,
    OpenChest = 2,
    UnlockAnchor = 3,
    Plant = 4,
    Harvest = 5,
    Gacha = 6,
    Fish = 7,
    Buy = 8,
    Talk = 9,
    Custom = 10,
    Teleport = 11,
    Equip = 12,
    Upgrade = 13,
    LevelUp = 14,
    AddFriend = 15,
    PrivateChat = 16,
    DungeonClear = 17,
}

/// <summary>
/// 单条任务目标：某种事件发生 N 次。
/// targetId 可选：留空表示"任意目标"，填了就只统计指定目标（比如特定敌人 id）。
/// </summary>
[Serializable]
public sealed class QuestObjective
{
    public QuestEventType type = QuestEventType.Kill;

    [Tooltip("留空 = 任意目标；填了就只统计这个 id")]
    public string targetId;

    [Min(1)] public int required = 1;

    [Tooltip("给自己看的说明，比如“击败 5 个敌人”")]
    public string note;

    [Tooltip("方向指示要指向的场景物体名（按名字模糊匹配）；留空则不显示箭头")]
    public string trackTargetName;

    public bool Matches(QuestEventType eventType, string eventTargetId)
    {
        if (eventType != type) return false;
        if (string.IsNullOrEmpty(targetId)) return true;

        return targetId == eventTargetId;
    }
}
