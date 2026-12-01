using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 任务 NPC：按 F 接任务 / 交付任务。
/// 一个 NPC 可以挂多条任务，按顺序处理：
///   1. 有"可交付"的任务 → 交付（发奖）
///   2. 有"可接取"的任务（前置已完成）→ 接取
///   3. 都没有 → 提示"暂无可接任务"
///
/// 挂在带触发器 Collider 的 NPC 物体上（菜单 Tools/任务/放置任务 NPC 会自动生成）。
/// </summary>
public sealed class QuestGiver : InteractableBase
{
    [SerializeField, Tooltip("这个 NPC 提供的任务 id（按顺序）")]
    private List<string> questIds = new List<string>();

    [SerializeField, Tooltip("任务系统；留空自动找")]
    private QuestManager manager;

    private void Start()
    {
        if (manager == null) manager = FindObjectOfType<QuestManager>(true);

        if (manager == null)
        {
            Debug.LogWarning("[NPC] 场景里没有 QuestManager", this);
        }
    }

    public override bool CanInteract => manager != null && (NextTurnIn() != null || NextAccept() != null);

    protected override void Interact()
    {
        if (manager == null) return;

        var turnIn = NextTurnIn();

        if (turnIn != null)
        {
            manager.TurnIn(turnIn);
            FloatingToast.Show($"完成任务：{TitleOf(turnIn)}");
            InteractionPrompt.Hide();
            return;
        }

        var accept = NextAccept();

        if (accept != null)
        {
            if (manager.Accept(accept))
            {
                FloatingToast.Show($"接受任务：{TitleOf(accept)}");
                QuestEvents.Report(QuestEventType.Talk, DisplayName);

                // 接完一条就停，避免一次 F 把所有任务都接了
                return;
            }
        }

        FloatingToast.Show("暂无可接任务");
    }

    /// <summary>可交付的任务（目标已完成）。</summary>
    private string NextTurnIn()
    {
        foreach (var id in questIds)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (manager.IsReadyToTurnIn(id)) return id;
        }

        return null;
    }

    /// <summary>可接取的任务（未接、未完成、前置已完成）。</summary>
    private string NextAccept()
    {
        foreach (var id in questIds)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (manager.IsAccepted(id) || manager.IsCompleted(id)) continue;

            var quest = FindQuest(id);
            if (quest == null) continue;

            var prerequisite = quest.PrerequisiteQuestId;
            if (!string.IsNullOrEmpty(prerequisite) && !manager.IsCompleted(prerequisite)) continue;

            return id;
        }

        return null;
    }

    private QuestData FindQuest(string id)
    {
        foreach (var quest in manager.Quests)
        {
            if (quest != null && quest.QuestId == id) return quest;
        }

        return null;
    }

    private string TitleOf(string id)
    {
        var quest = FindQuest(id);

        return quest != null ? quest.Title : id;
    }
}
