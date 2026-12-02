using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键生成第 5 条种植任务链，并把任务挂到农民 NPC 上。
///
/// 产物：
///   quest_05「种植」：目标1 购买甜甜花种子 ×10 → 目标2 播种 ×5 → 目标3 收获 ×5
///   Dialogue_quest_05_accept / turnin（说话人：农民）
///   NPC_农民（QuestGiver，questIds=[quest_05]）
///   把 quest_05 追加进场景 QuestManager 的任务列表
///
/// 菜单：Tools/任务/生成种植任务链
/// 可重复执行，已存在则更新。
/// </summary>
public static class FarmingQuestSetupMenu
{
    const string QuestFolder = "Assets/Data/Quests";
    const string DialogueFolder = "Assets/Data/Dialogues";
    const string QuestId = "quest_05";
    const string SeedItemId = "mat_012";
    const string FarmerName = "农民";
    const string FarmerObjectName = "NPC_农民";
    const string PlayerModelPath = "Assets/Models/QianXiao/QianXiao.prefab";
    const string IdleControllerPath = "Assets/Animations/NpcIdle.controller";

    [MenuItem("Tools/任务/生成种植任务链", false, 123)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("种植任务链", "请先退出 Play 模式", "好");
            return;
        }

        EnsureFolder(QuestFolder);
        EnsureFolder(DialogueFolder);

        var quest = CreateQuest();
        CreateDialogues();
        var npc = CreateFarmer();
        RegisterQuest(quest);
        QuestCatalogSyncMenu.Sync();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log($"[FARM-QUEST] 已生成 {QuestId}（购买10 → 播种5 → 收获5），农民 NPC：{(npc != null ? npc.name : "创建失败")}");
    }

    // ---------------------------------------------------------------- 任务

    static QuestData CreateQuest()
    {
        string path = $"{QuestFolder}/Quest_{QuestId}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        var quest = existing != null ? existing : ScriptableObject.CreateInstance<QuestData>();

        if (existing == null) AssetDatabase.CreateAsset(quest, path);

        var so = new SerializedObject(quest);
        so.FindProperty("questId").stringValue = QuestId;
        so.FindProperty("title").stringValue = "种植";
        so.FindProperty("description").stringValue = "去农场找农民，按他的要求种一批甜甜花。";
        so.FindProperty("rewardGold").intValue = 600;
        so.FindProperty("prerequisiteQuestId").stringValue = "quest_04";
        so.FindProperty("autoAccept").boolValue = false;

        var objectives = so.FindProperty("objectives");
        objectives.arraySize = 3;

        SetObjective(objectives.GetArrayElementAtIndex(0), QuestEventType.Buy, SeedItemId, 10,
            "去商店买 10 个甜甜花种子");
        SetObjective(objectives.GetArrayElementAtIndex(1), QuestEventType.Plant, "farm", 5,
            "在农田播种 5 次");
        SetObjective(objectives.GetArrayElementAtIndex(2), QuestEventType.Harvest, "sweet_flower", 5,
            "收获 5 朵甜甜花");

        so.ApplyModifiedPropertiesWithoutUndo();

        return quest;
    }

    static void SetObjective(SerializedProperty element, QuestEventType type, string targetId, int required, string note)
    {
        element.FindPropertyRelative("type").enumValueIndex = (int)type;
        element.FindPropertyRelative("targetId").stringValue = targetId;
        element.FindPropertyRelative("required").intValue = required;
        element.FindPropertyRelative("note").stringValue = note;
    }

    // ---------------------------------------------------------------- 对话

    static void CreateDialogues()
    {
        WriteDialogue($"{DialogueFolder}/Dialogue_{QuestId}_accept.asset", $"{QuestId}_accept", new[]
        {
            "这块地空着可惜了。",
            "你先去商店买十个甜甜花种子，我教你怎么种。",
        }, null, new[] { QuestId });

        WriteDialogue($"{DialogueFolder}/Dialogue_{QuestId}_turnin.asset", $"{QuestId}_turnin", new[]
        {
            "种得不错，花开得挺好。",
            "这些金币你拿着，下次再来。",
        }, new[] { QuestId }, null);
    }

    static void WriteDialogue(string path, string dialogueId, string[] lines, string[] turnIn, string[] accept)
    {
        var existing = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
        var asset = existing != null ? existing : ScriptableObject.CreateInstance<DialogueData>();

        if (existing == null) AssetDatabase.CreateAsset(asset, path);

        var so = new SerializedObject(asset);
        so.FindProperty("dialogueId").stringValue = dialogueId;
        so.FindProperty("speakerName").stringValue = FarmerName;

        var lineList = so.FindProperty("lines");
        lineList.arraySize = lines.Length;

        for (int i = 0; i < lines.Length; i++)
        {
            lineList.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = lines[i];
        }

        Fill(so.FindProperty("turnInQuests"), turnIn);
        Fill(so.FindProperty("acceptQuests"), accept);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(asset);
    }

    static void Fill(SerializedProperty list, string[] values)
    {
        list.arraySize = values != null ? values.Length : 0;

        for (int i = 0; i < list.arraySize; i++) list.GetArrayElementAtIndex(i).stringValue = values[i];
    }

    // ---------------------------------------------------------------- NPC

    static GameObject CreateFarmer()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);

        if (model == null)
        {
            Debug.LogError($"[FARM-QUEST] 找不到模型 {PlayerModelPath}");
            return null;
        }

        var existing = GameObject.Find(FarmerObjectName);
        if (existing != null) Object.DestroyImmediate(existing);

        var npc = new GameObject(FarmerObjectName);
        Undo.RegisterCreatedObjectUndo(npc, "生成农民");
        npc.transform.position = new Vector3(10f, 0f, 10f);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, npc.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        var animator = instance.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = instance.AddComponent<Animator>();

        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(IdleControllerPath);
        if (controller != null) animator.runtimeAnimatorController = controller;

        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        var trigger = npc.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.radius = 2.2f;
        trigger.height = 3.5f;
        trigger.center = new Vector3(0f, 1.2f, 0f);

        var giver = npc.AddComponent<QuestGiver>();
        var manager = Object.FindObjectOfType<QuestManager>(true);

        var so = new SerializedObject(giver);
        so.FindProperty("displayName").stringValue = FarmerName;
        so.FindProperty("manager").objectReferenceValue = manager;

        var questIds = so.FindProperty("questIds");
        questIds.arraySize = 1;
        questIds.GetArrayElementAtIndex(0).stringValue = QuestId;

        var dialogues = so.FindProperty("dialogues");
        dialogues.arraySize = 1;

        var entry = dialogues.GetArrayElementAtIndex(0);
        entry.FindPropertyRelative("questId").stringValue = QuestId;
        entry.FindPropertyRelative("acceptDialogue").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<DialogueData>($"{DialogueFolder}/Dialogue_{QuestId}_accept.asset");
        entry.FindPropertyRelative("turnInDialogue").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<DialogueData>($"{DialogueFolder}/Dialogue_{QuestId}_turnin.asset");

        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = npc;

        return npc;
    }

    // ---------------------------------------------------------------- 注册任务

    static void RegisterQuest(QuestData quest)
    {
        var manager = Object.FindObjectOfType<QuestManager>(true);

        if (manager == null)
        {
            Debug.LogWarning("[FARM-QUEST] 场景里没有 QuestManager，任务没有登记（运行时调试窗口仍可注册）");
            return;
        }

        var so = new SerializedObject(manager);
        var list = so.FindProperty("quests");

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == quest) return;
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = quest;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(manager);
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }
}
