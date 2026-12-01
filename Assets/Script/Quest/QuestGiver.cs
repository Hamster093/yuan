using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 任务 NPC：按 F 对话。
/// 对话内容按状态选：
///   1. 有"可交付"的任务 → 交付对话（播完发奖）
///   2. 有"可接取"的任务 → 接取对话（播完接任务）
///   3. 都没有 → 闲聊对话
///
/// 对话结束时由 DialogueData 里的 turnIn / accept 列表驱动任务状态，
/// 所以"去找 XXX 聊聊"这种环节不需要特殊代码，只要在那段对话里 accept 下一个任务。
/// </summary>
public sealed class QuestGiver : InteractableBase
{
    [SerializeField, Tooltip("这个 NPC 提供的任务 id（按顺序）")]
    private List<string> questIds = new List<string>();

    [SerializeField, Tooltip("任务系统；留空自动找")]
    private QuestManager manager;

    [Header("对话")]
    [SerializeField, Tooltip("交付任务时的对话（可留空，留空则直接交付）")]
    private DialogueData turnInDialogue;

    [SerializeField, Tooltip("接任务时的对话（可留空，留空则直接接取）")]
    private DialogueData acceptDialogue;

    [SerializeField, Tooltip("没有可接/可交任务时的闲聊")]
    private DialogueData idleDialogue;

    private void Start()
    {
        if (manager == null) manager = FindObjectOfType<QuestManager>(true);

        if (manager == null)
        {
            Debug.LogWarning("[NPC] 场景里没有 QuestManager", this);
        }
    }

    public override bool CanInteract => manager != null;

    protected override void Interact()
    {
        if (manager == null) return;

        var turnIn = NextTurnIn();

        if (turnIn != null)
        {
            if (turnInDialogue != null)
            {
                DialogueUI.Play(turnInDialogue);
                return;
            }

            manager.TurnIn(turnIn);
            FloatingToast.Show($"完成任务：{TitleOf(turnIn)}");
            return;
        }

        var accept = NextAccept();

        if (accept != null)
        {
            if (acceptDialogue != null)
            {
                DialogueUI.Play(acceptDialogue);
                return;
            }

            if (manager.Accept(accept)) FloatingToast.Show($"接受任务：{TitleOf(accept)}");
            return;
        }

        if (idleDialogue != null)
        {
            DialogueUI.Play(idleDialogue);
            return;
        }

        FloatingToast.Show("暂无任务");
    }

    /// <summary>对话结束时统一处理任务交接（由 DialogueUI 调用）。</summary>
    public static void ApplyDialogueActions(DialogueData data)
    {
        if (data == null) return;

        var manager = Object.FindObjectOfType<QuestManager>(true);
        if (manager == null) return;

        foreach (var id in data.TurnInQuests)
        {
            if (string.IsNullOrEmpty(id)) continue;

            if (manager.TurnIn(id)) Debug.Log($"[DIALOGUE] 交付任务 {id}");
        }

        foreach (var id in data.AcceptQuests)
        {
            if (string.IsNullOrEmpty(id)) continue;

            if (manager.Accept(id)) Debug.Log($"[DIALOGUE] 接受任务 {id}");
        }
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
