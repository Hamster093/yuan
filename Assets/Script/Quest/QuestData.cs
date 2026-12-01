using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一条任务的配置。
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

    [Header("目标")]
    [SerializeField] private List<QuestObjective> objectives = new List<QuestObjective>();

    [Header("奖励与前置")]
    [SerializeField, Min(0)] private int rewardGold = 100;
    [SerializeField, Tooltip("前置任务 id；完成它之后才能接")]
    private string prerequisiteQuestId;

    [SerializeField, Tooltip("是否进场景自动接取（调试用；正常应找 NPC 接）")]
    private bool autoAccept;

    public string QuestId => questId;
    public string Title => title;
    public string Description => description;
    public IReadOnlyList<QuestObjective> Objectives => objectives;
    public int RewardGold => rewardGold;
    public string PrerequisiteQuestId => prerequisiteQuestId;
    public bool AutoAccept => autoAccept;

    /// <summary>一句话目标说明（给 HUD 用）。</summary>
    public string ObjectiveLine()
    {
        if (objectives == null || objectives.Count == 0) return description;

        var objective = objectives[0];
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
            default: return "事件";
        }
    }
}
