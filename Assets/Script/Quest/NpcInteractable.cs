using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC 只是载体：id、名字、闲聊台词。
/// 它不认识任务——玩家交互时去问 QuestSystem "我这儿有没有事做"。
///
/// 任务通过 giverNpcId / turnInNpcId 单向引用这里的 NpcId。
/// </summary>
public sealed class NpcInteractable : InteractableBase
{
    [SerializeField, Tooltip("唯一 id，任务里填这个（例如 npc_chief）")]
    private string npcId = "npc_chief";

    [SerializeField, Tooltip("对话里显示的名字")]
    private string speakerName = "村民";

    [SerializeField, Tooltip("没有可接/可交任务时的闲聊")]
    private List<string> idleLines = new List<string>();

    public string NpcId => npcId;
    public string SpeakerName => string.IsNullOrEmpty(speakerName) ? name : speakerName;

    /// <summary>提示显示名用 speakerName，方便统一。</summary>
    protected override string PromptLabel => SpeakerName;

    protected override void Interact()
    {
        QuestSystem.InteractWithNpc(npcId, SpeakerName, idleLines);

        // 对话类任务：交互即上报
        QuestEvents.Talk(npcId);
    }
}
