using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>一句对话。</summary>
[Serializable]
public sealed class DialogueLine
{
    [TextArea(1, 4)]
    public string text = "……";
}

/// <summary>
/// 一段对话。用唯一 id 标识，NPC 只存 id，不直接拖资源引用。
///
/// 对话结束时执行两件事：
///   turnInQuests —— 先交付这些任务（发奖）
///   acceptQuests —— 再接受这些任务（链式推进）
///
/// "去找 XXX 聊聊" 这种环节，就是上一环对话结束时 accept 一个
/// "去找 XXX" 的任务，而那个任务的目标类型是 Talk ×1，目标 id 填 NPC 的 id。
/// </summary>
[CreateAssetMenu(menuName = "对话/对话数据", fileName = "Dialogue_New")]
public sealed class DialogueData : ScriptableObject
{
    [SerializeField] private string dialogueId = "dialogue_01";

    [SerializeField] private string speakerName = "NPC";

    [SerializeField] private List<DialogueLine> lines = new List<DialogueLine>();

    [Header("对话结束时执行")]
    [SerializeField, Tooltip("先交付这些任务（需处于待交付状态）")]
    private List<string> turnInQuests = new List<string>();

    [SerializeField, Tooltip("再接受这些任务")]
    private List<string> acceptQuests = new List<string>();

    public string DialogueId => dialogueId;
    public string SpeakerName => speakerName;
    public IReadOnlyList<DialogueLine> Lines => lines;
    public IReadOnlyList<string> TurnInQuests => turnInQuests;
    public IReadOnlyList<string> AcceptQuests => acceptQuests;

    public bool IsValid => lines != null && lines.Count > 0;
}
