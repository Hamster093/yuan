using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 生成示例对话并把它们接到任务 NPC 上。
///
/// 生成的对话（Assets/Data/Dialogues/）：
///   dlg_accept_01  接「初访」
///   dlg_turnin_01  交「初访」，同时接「拾荒」「寻宝」「清剿」
///   dlg_accept_02  接「拾荒」
///   dlg_turnin_02  交「拾荒」
///   dlg_accept_03  接「寻宝」
///   dlg_turnin_03  交「寻宝」
///   dlg_accept_04  接「清剿」
///   dlg_turnin_04  交「清剿」
///   dlg_idle       闲聊
///
/// 菜单：Tools/任务/生成示例对话
/// </summary>
public static class DialogueSetupMenu
{
    const string Folder = "Assets/Data/Dialogues";

    [MenuItem("Tools/任务/生成示例对话", false, 122)]
    public static void Generate()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        Create("dlg_accept_01", "村长", new[]
        {
            "旅行者，你终于来了。",
            "这片大陆的传送锚点已经失修很久了。",
            "去把任意一处锚点重新点亮吧，路上小心。",
        }, null, new[] { "quest_01" });

        Create("dlg_turnin_01", "村长", new[]
        {
            "锚点亮了？做得好。",
            "既然你已经熟悉了路，下一件事就交给你。",
            "去附近采几株草药回来。",
        }, new[] { "quest_01" }, new[] { "quest_02" });

        Create("dlg_accept_02", "村长", new[]
        {
            "附近的草药长得不错。",
            "去采五株回来，我教你怎么用。",
        }, null, new[] { "quest_02" });

        Create("dlg_turnin_02", "村长", new[]
        {
            "这些草药品质很好。",
            "收下这点报酬，别嫌少。",
        }, new[] { "quest_02" }, new[] { "quest_03" });

        Create("dlg_accept_03", "村长", new[]
        {
            "听说附近的宝箱还没被人动过。",
            "去开两个看看，里面有金币。",
        }, null, new[] { "quest_03" });

        Create("dlg_turnin_03", "村长", new[]
        {
            "满载而归啊。",
            "这些给你，算是分账。",
        }, new[] { "quest_03" }, new[] { "quest_04" });

        Create("dlg_accept_04", "村长", new[]
        {
            "野外的敌人越来越多了。",
            "清掉五个，让商路安全点。",
        }, null, new[] { "quest_04" });

        Create("dlg_turnin_04", "村长", new[]
        {
            "干净利落。",
            "这是你的报酬。",
        }, new[] { "quest_04" }, null);

        Create("dlg_idle", "村长", new[]
        {
            "路还长，慢慢来。",
        }, null, null);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BindToNpc();

        Debug.Log("[DIALOGUE] 示例对话已生成并接到 NPC_Quest 上。");
    }

    static DialogueData Create(string id, string speaker, string[] lines, string[] turnIn, string[] accept)
    {
        var path = $"{Folder}/Dialogue_{id}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<DialogueData>(path);

        // 已存在也覆盖，改台词/改链后重跑即可生效
        var dialogue = existing != null ? existing : ScriptableObject.CreateInstance<DialogueData>();

        if (existing == null) AssetDatabase.CreateAsset(dialogue, path);

        var so = new SerializedObject(dialogue);
        so.FindProperty("dialogueId").stringValue = id;
        so.FindProperty("speakerName").stringValue = speaker;

        var lineList = so.FindProperty("lines");
        lineList.arraySize = lines.Length;

        for (int i = 0; i < lines.Length; i++)
        {
            lineList.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = lines[i];
        }

        FillList(so.FindProperty("turnInQuests"), turnIn);
        FillList(so.FindProperty("acceptQuests"), accept);

        so.ApplyModifiedPropertiesWithoutUndo();

        return dialogue;
    }

    static void FillList(SerializedProperty list, string[] values)
    {
        list.arraySize = values != null ? values.Length : 0;

        for (int i = 0; i < list.arraySize; i++)
        {
            list.GetArrayElementAtIndex(i).stringValue = values[i];
        }
    }

    static void BindToNpc()
    {
        var npc = GameObject.Find("NPC_Quest");
        if (npc == null)
        {
            Debug.LogWarning("[DIALOGUE] 场景里没有 NPC_Quest，先跑 Tools/任务/放置任务 NPC");
            return;
        }

        var giver = npc.GetComponent<QuestGiver>();
        if (giver == null)
        {
            Debug.LogWarning("[DIALOGUE] NPC_Quest 上没有 QuestGiver");
            return;
        }

        var idle = AssetDatabase.LoadAssetAtPath<DialogueData>($"{Folder}/Dialogue_dlg_idle.asset");

        var so = new SerializedObject(giver);

        // 每个任务一段接取/交付对话
        var list = so.FindProperty("dialogues");
        list.arraySize = 4;

        for (int i = 0; i < 4; i++)
        {
            string questId = $"quest_0{i + 1}";
            var entry = list.GetArrayElementAtIndex(i);

            entry.FindPropertyRelative("questId").stringValue = questId;
            entry.FindPropertyRelative("acceptDialogue").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<DialogueData>($"{Folder}/Dialogue_dlg_accept_0{i + 1}.asset");
            entry.FindPropertyRelative("turnInDialogue").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<DialogueData>($"{Folder}/Dialogue_dlg_turnin_0{i + 1}.asset");
        }

        so.FindProperty("idleDialogue").objectReferenceValue = idle;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(giver);
    }
}
