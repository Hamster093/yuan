using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一条任务的配置。任务是唯一的"知情方"：
/// 它知道自己由哪个 NPC 发布、交给谁、对话说什么；
/// NPC 只知道自己的 id，不认识任务。
///
/// 新建：右键 Create → 任务 → 任务数据，或跑 Tools/任务/生成示例任务。
/// </summary>
[CreateAssetMenu(menuName = "任务/任务数据", fileName = "Quest_New")]
public sealed class QuestData : ScriptableObject
{
    [Header("标识")]
    [SerializeField] private string questId = "quest_01";
    [SerializeField] private string title = "新任务";

    [TextArea(2, 4)]
    [SerializeField] private string description = "任务描述";

    [Header("NPC（填 npcId）")]
    [SerializeField, Tooltip("谁发布这条任务，例如 npc_chief")]
    private string giverNpcId = "npc_chief";

    [SerializeField, Tooltip("交给谁；留空表示同发布者")]
    private string turnInNpcId;

    [Header("目标（按顺序完成）")]
    [SerializeField] private List<QuestObjective> objectives = new List<QuestObjective>();

    [Header("对话台词")]
    [SerializeField, Tooltip("首次接取时的台词")]
    private List<string> acceptLines = new List<string>();

    [SerializeField, Tooltip("交付时的台词")]
    private List<string> turnInLines = new List<string>();

    [SerializeField, Tooltip("任务进行中再对话时的台词（可留空）")]
    private List<string> inProgressLines = new List<string>();

    [Header("奖励与前置")]
    [SerializeField, Min(0)] private int rewardGold = 100;

    [SerializeField, Tooltip("前置任务 id；完成它之后才能接")]
    private string prerequisiteQuestId;

    [SerializeField, Tooltip("交付后自动接取的下一条任务 id（留空则不接）")]
    private string nextQuestId;

    [SerializeField, Tooltip("同一 NPC 有多条任务时，数字小的优先")]
    private int sortOrder;

    [SerializeField, Tooltip("开局自动接取（用于'去找村长聊聊'这类引导任务）")]
    private bool autoAccept;

    public string QuestId => questId;
    public string Title => title;
    public string Description => description;
    public IReadOnlyList<QuestObjective> Objectives => objectives;
    public int RewardGold => rewardGold;
    public string PrerequisiteQuestId => prerequisiteQuestId;
    public string NextQuestId => nextQuestId;
    public int SortOrder => sortOrder;
    public bool AutoAccept => autoAccept;

    public string GiverNpcId => string.IsNullOrEmpty(giverNpcId) ? "npc_chief" : giverNpcId;

    public string TurnInNpcId => string.IsNullOrEmpty(turnInNpcId) ? GiverNpcId : turnInNpcId;

    public IReadOnlyList<string> AcceptLines => acceptLines;
    public IReadOnlyList<string> TurnInLines => turnInLines;
    public IReadOnlyList<string> InProgressLines => inProgressLines;

    public bool HasTurnInLines => turnInLines != null && turnInLines.Count > 0;
    public bool HasAcceptLines => acceptLines != null && acceptLines.Count > 0;

    /// <summary>一句话目标说明（给 HUD 用，取当前目标）。</summary>
    public string ObjectiveLine(int index)
    {
        if (objectives == null || objectives.Count == 0) return description;

        index = Mathf.Clamp(index, 0, objectives.Count - 1);
        var objective = objectives[index];

        if (!string.IsNullOrEmpty(objective.note)) return objective.note;

        return $"{TypeName(objective.type)} ×{objective.required}";
    }

    public static string TypeName(QuestEventType type)
    {
        switch (type)
        {
            case QuestEventType.Kill: return "击败敌人";
            case QuestEventType.Gather: return "采集";
            case QuestEventType.OpenChest: return "开启宝箱";
            case QuestEventType.UnlockAnchor: return "解锁锚点";
            case QuestEventType.Plant: return "种植";
            case QuestEventType.Harvest: return "收获";
            case QuestEventType.Gacha: return "抽卡";
            case QuestEventType.Fish: return "钓鱼";
            case QuestEventType.Buy: return "购买";
            case QuestEventType.Talk: return "对话";
            case QuestEventType.Teleport: return "传送";
            case QuestEventType.Equip: return "装备";
            case QuestEventType.Upgrade: return "强化";
            case QuestEventType.LevelUp: return "角色升级";
            case QuestEventType.AddFriend: return "添加好友";
            case QuestEventType.PrivateChat: return "发送私聊";
            case QuestEventType.DungeonClear: return "完成副本";
            default: return "事件";
        }
    }
}
