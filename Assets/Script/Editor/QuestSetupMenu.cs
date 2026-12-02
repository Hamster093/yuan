using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成 5 条主线任务（含种植链），并同步任务目录。
///
/// 任务只引用 npcId（giverNpcId / turnInNpcId），NPC 不认识任务。
/// 第一个任务是"去找村长聊聊"（Talk 目标 + 开局自动接）。
///
/// 菜单：Tools/任务/生成示例任务
/// </summary>
public static class QuestSetupMenu
{
    const string Folder = "Assets/Data/Quests";
    const string ChiefNpcId = "npc_chief";
    const string FarmerNpcId = "npc_farmer";

    [MenuItem("Tools/任务/生成示例任务", false, 120)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("任务", "请先退出 Play 模式", "好");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        // 1 去找村长聊聊（开局自动接，对话完成）
        CreateQuest("quest_01", "初访", "先去找村长聊聊，他会给你安排第一件事。",
            QuestEventType.UnlockAnchor, null, 1, 200, null, ChiefNpcId, nextQuestId: "quest_02");

        // 2 采集
        CreateQuest("quest_02", "拾荒", "采集 5 次，攒点金币。",
            QuestEventType.Gather, null, 5, 200, "quest_01", ChiefNpcId, nextQuestId: "quest_03");

        // 3 开箱
        CreateQuest("quest_03", "寻宝", "打开 2 个宝箱。",
            QuestEventType.OpenChest, null, 2, 400, "quest_02", ChiefNpcId, nextQuestId: "quest_04");

        // 4 击杀
        CreateQuest("quest_04", "清剿", "击败 5 个敌人。",
            QuestEventType.Kill, null, 5, 300, "quest_03", ChiefNpcId, nextQuestId: "quest_05");

        // 5 种植（三个串行目标，交给农民）
        CreateQuest("quest_05", "种植", "去农场找农民，按他的要求种一批甜甜花。",
            QuestEventType.Buy, "mat_012", 10, 600, "quest_04", FarmerNpcId,
            turnInNpcId: FarmerNpcId, nextQuestId: null, extraObjectives: new[]
            {
                (QuestEventType.Plant, "farm", 5, "在农田播种 5 次"),
                (QuestEventType.Harvest, "sweet_flower", 5, "收获 5 朵甜甜花"),
            });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        QuestCatalogSyncMenu.Sync();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log("[QUEST] 主线已生成：找村长聊聊 → 拾荒 → 寻宝 → 清剿 → 种植（交给农民）。");
    }

    static QuestData CreateQuest(string id, string title, string description,
        QuestEventType type, string targetId, int required, int reward, string prerequisite,
        string giverNpcId, string turnInNpcId = null, bool autoAccept = false, string nextQuestId = null,
        (QuestEventType type, string targetId, int required, string note)[] extraObjectives = null)
    {
        var path = $"{Folder}/Quest_{id}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        var quest = existing != null ? existing : ScriptableObject.CreateInstance<QuestData>();

        if (existing == null) AssetDatabase.CreateAsset(quest, path);

        var so = new SerializedObject(quest);
        so.FindProperty("questId").stringValue = id;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("description").stringValue = description;
        so.FindProperty("rewardGold").intValue = reward;
        so.FindProperty("prerequisiteQuestId").stringValue = prerequisite ?? string.Empty;
        so.FindProperty("autoAccept").boolValue = autoAccept;
        so.FindProperty("giverNpcId").stringValue = giverNpcId;
        so.FindProperty("turnInNpcId").stringValue = turnInNpcId ?? string.Empty;
        so.FindProperty("nextQuestId").stringValue = nextQuestId ?? string.Empty;

        int extra = extraObjectives != null ? extraObjectives.Length : 0;
        var objectives = so.FindProperty("objectives");
        objectives.arraySize = 1 + extra;

        SetObjective(objectives.GetArrayElementAtIndex(0), type, targetId, required,
            type == QuestEventType.Talk ? "去和村长聊聊" : $"{QuestData.TypeName(type)} ×{required}",
            DefaultTrackName(type));

        for (int i = 0; i < extra; i++)
        {
            var item = extraObjectives[i];
            SetObjective(objectives.GetArrayElementAtIndex(i + 1), item.type, item.targetId, item.required, item.note,
                DefaultTrackName(item.type));
        }

        // 默认台词：没配的话玩家点 NPC 会"没有任何反应"
        SetLines(so.FindProperty("acceptLines"), new[]
        {
            "正好有事想请你帮忙。",
            description,
        });

        SetLines(so.FindProperty("turnInLines"), new[]
        {
            "办得不错。",
            $"这是你的报酬，{reward} 金币。",
        });

        so.ApplyModifiedPropertiesWithoutUndo();

        return quest;
    }

    /// <summary>示例任务里给方向指示用的默认目标名；留空表示不显示箭头。</summary>
    static string DefaultTrackName(QuestEventType type)
    {
        switch (type)
        {
            case QuestEventType.UnlockAnchor: return "Anchor";
            case QuestEventType.Gather: return "GatherNode";
            case QuestEventType.OpenChest: return "Chest";
            case QuestEventType.Plant: return "FarmPlot";
            case QuestEventType.Harvest: return "FarmPlot";
            case QuestEventType.Talk: return "NPC_";
            default: return string.Empty;
        }
    }

    static void SetLines(SerializedProperty list, string[] lines)
    {
        list.arraySize = lines.Length;

        for (int i = 0; i < lines.Length; i++)
        {
            list.GetArrayElementAtIndex(i).stringValue = lines[i];
        }
    }

    static void SetObjective(SerializedProperty element, QuestEventType type, string targetId, int required, string note, string trackName = null)
    {
        element.FindPropertyRelative("type").enumValueIndex = (int)type;
        element.FindPropertyRelative("targetId").stringValue = targetId ?? string.Empty;
        element.FindPropertyRelative("required").intValue = required;
        element.FindPropertyRelative("note").stringValue = note;
        element.FindPropertyRelative("trackTargetName").stringValue = trackName ?? string.Empty;
    }
}
