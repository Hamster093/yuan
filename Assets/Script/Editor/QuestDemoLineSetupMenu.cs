using UnityEditor;
using UnityEngine;

/// <summary>
/// 生成演示任务线（11 条）：
/// 初访 → 拾荒 → 寻宝 → 整备 → 强化 → 成长 → 寻访 → 结交 → 私语 → 副本 → 种植
/// 每条任务开头都有“去找村长/农民谈谈”的 Talk 目标；交付后自动接下一环。
/// 菜单：Tools/任务/生成演示任务线
/// </summary>
public static class QuestDemoLineSetupMenu
{
    private const string Folder = "Assets/Data/Quests";
    private const string Chief = "npc_chief";
    private const string Farmer = "npc_farmer";

    private struct Obj
    {
        public QuestEventType type;
        public string target;
        public int required;
        public string note;
        public string track;

        public Obj(QuestEventType type, string target, int required, string note, string track = "")
        {
            this.type = type;
            this.target = target;
            this.required = required;
            this.note = note;
            this.track = track;
        }
    }

    [MenuItem("Tools/任务/生成演示任务线", false, 121)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("任务", "请先退出 Play 模式", "好");
            return;
        }

        Create("quest_01", "初访", "去和村长谈谈，解锁传送锚点并完成一次传送。",
            Chief, Chief, null, true, 0, 500,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.UnlockAnchor, null, 1, "解锁 1 处传送锚点", "Anchor"),
                new Obj(QuestEventType.Teleport, null, 1, "完成 1 次传送"),
            },
            "你来了。先解锁一处传送锚点，再传送一次试试。",
            "辛苦了，这是你的报酬。");

        Create("quest_02", "拾荒", "去和村长谈谈，采集 5 次。",
            Chief, Chief, "quest_01", false, 1, 200,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.Gather, null, 5, "采集 ×5", "GatherNode"),
            },
            "村里缺些材料，去采集 5 次吧。",
            "干得不错。");

        Create("quest_03", "寻宝", "去和村长谈谈，打开 2 个宝箱。",
            Chief, Chief, "quest_02", false, 2, 400,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.OpenChest, null, 2, "打开宝箱 ×2", "Chest"),
            },
            "附近有宝箱，去开两个看看。",
            "收获不错。");

        Create("quest_04", "整备", "去和村长谈谈，装备 5 件装备和 1 把武器。",
            Chief, Chief, "quest_03", false, 3, 300,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.Equip, null, 6, "装备 5 件装备和武器 ×6"),
            },
            "出门前把装备穿好：5 件装备和 1 把武器。",
            "装备齐了，像样多了。");

        Create("quest_05", "强化", "去和村长谈谈，强化一次装备或武器。",
            Chief, Chief, "quest_04", false, 4, 300,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.Upgrade, null, 1, "强化装备/武器 ×1"),
            },
            "去强化一次装备或武器，提升战斗力。",
            "强化得不错。");

        Create("quest_06", "成长", "去和村长谈谈，完成一次角色升级。",
            Chief, Chief, "quest_05", false, 5, 300,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.LevelUp, null, 1, "角色升级 ×1"),
            },
            "打开角色面板，升一级试试。",
            "成长了不少。");

        Create("quest_07", "寻访", "去和村长谈谈，进行一次寻访。",
            Chief, Chief, "quest_06", false, 6, 500,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.Gacha, null, 1, "寻访 ×1"),
            },
            "去寻访一次，看看能遇到谁。",
            "看来你遇到了新的伙伴。");

        Create("quest_08", "结交", "去和村长谈谈，添加一个好友。",
            Chief, Chief, "quest_07", false, 7, 300,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.AddFriend, null, 1, "添加好友 ×1"),
            },
            "一个人闯荡太孤单，去加个好友吧。",
            "有朋友一起，路会好走很多。");

        Create("quest_09", "私语", "去和村长谈谈，发送一次私聊消息。",
            Chief, Chief, "quest_08", false, 8, 300,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.PrivateChat, null, 1, "发送私聊 ×1"),
            },
            "给好友发条私聊，试试你们的默契。",
            "消息送到了。");

        Create("quest_10", "副本", "去和村长谈谈，组队完成一次副本。",
            Chief, Chief, "quest_09", false, 9, 600,
            new[]
            {
                Talk(Chief, "去找村长谈谈"),
                new Obj(QuestEventType.DungeonClear, null, 1, "组队完成副本 ×1"),
            },
            "带上队友，去副本里走一趟。",
            "你们配合得不错。");

        Create("quest_11", "种植", "去农场找农民，完成甜甜花种植链。",
            Farmer, Farmer, "quest_10", false, 10, 600,
            new[]
            {
                Talk(Farmer, "去找农民谈谈"),
                new Obj(QuestEventType.Buy, "mat_012", 10, "购买甜甜花种子 ×10"),
                new Obj(QuestEventType.Plant, "farm", 5, "在农田播种 ×5", "FarmPlot"),
                new Obj(QuestEventType.Harvest, "sweet_flower", 5, "收获甜甜花 ×5", "FarmPlot"),
            },
            "来帮忙种一批甜甜花吧。",
            "这批花长得不错，这是你的报酬。");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        QuestCatalogSyncMenu.Sync();

        Debug.Log("[QUEST] 演示任务线已生成：初访 → 拾荒 → 寻宝 → 整备 → 强化 → 成长 → 寻访 → 结交 → 私语 → 副本 → 种植");
    }

    private static Obj Talk(string npcId, string note)
    {
        return new Obj(QuestEventType.Talk, npcId, 1, note);
    }

    private static void Create(string id, string title, string description,
        string giver, string turnIn, string prerequisite, bool autoAccept, int sortOrder, int reward,
        Obj[] objectives, string inProgressLine, string turnInLine)
    {
        string path = $"{Folder}/Quest_{id}.asset";
        var quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);

        if (quest == null)
        {
            quest = ScriptableObject.CreateInstance<QuestData>();
            AssetDatabase.CreateAsset(quest, path);
        }

        var so = new SerializedObject(quest);
        so.FindProperty("questId").stringValue = id;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("description").stringValue = description;
        so.FindProperty("rewardGold").intValue = reward;
        so.FindProperty("prerequisiteQuestId").stringValue = prerequisite ?? string.Empty;
        so.FindProperty("nextQuestId").stringValue = NextId(sortOrder);
        so.FindProperty("sortOrder").intValue = sortOrder;
        so.FindProperty("autoAccept").boolValue = autoAccept;
        so.FindProperty("giverNpcId").stringValue = giver;
        so.FindProperty("turnInNpcId").stringValue = turnIn;

        var list = so.FindProperty("objectives");
        list.arraySize = objectives.Length;

        for (int i = 0; i < objectives.Length; i++)
        {
            var obj = objectives[i];
            var element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("type").enumValueIndex = (int)obj.type;
            element.FindPropertyRelative("targetId").stringValue = obj.target ?? string.Empty;
            element.FindPropertyRelative("required").intValue = obj.required;
            element.FindPropertyRelative("note").stringValue = obj.note;
            element.FindPropertyRelative("trackTargetName").stringValue = obj.track ?? string.Empty;
        }

        SetLines(so.FindProperty("acceptLines"), new[] { "我这儿有件事想请你帮忙。" });
        SetLines(so.FindProperty("inProgressLines"), new[] { inProgressLine });
        SetLines(so.FindProperty("turnInLines"), new[] { turnInLine });

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string NextId(int sortOrder)
    {
        int next = sortOrder + 2;
        return next <= 11 ? $"quest_{next:00}" : string.Empty;
    }

    private static void SetLines(SerializedProperty list, string[] lines)
    {
        list.arraySize = lines.Length;

        for (int i = 0; i < lines.Length; i++)
        {
            list.GetArrayElementAtIndex(i).stringValue = lines[i];
        }
    }
}
