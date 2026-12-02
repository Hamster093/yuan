using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成 4 条示例任务（含前置链），并在场景里创建 QuestManager + 给 HUD 挂追踪条。
///
/// 菜单：Tools/任务/生成示例任务
/// 可重复执行：已存在的任务资产会跳过。
/// </summary>
public static class QuestSetupMenu
{
    const string Folder = "Assets/Data/Quests";
    const string ManagerObjectName = "QuestSystem";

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

        var quest1 = CreateQuest("quest_01", "初访", "解锁一处传送锚点，熟悉地形。",
            QuestEventType.UnlockAnchor, 1, 500, null);

        var quest2 = CreateQuest("quest_02", "拾荒", "采集 5 次，攒点金币。",
            QuestEventType.Gather, 5, 200, "quest_01");

        var quest3 = CreateQuest("quest_03", "寻宝", "打开 2 个宝箱。",
            QuestEventType.OpenChest, 2, 400, "quest_02");

        var quest4 = CreateQuest("quest_04", "清剿", "击败 5 个敌人。",
            QuestEventType.Kill, 5, 300, "quest_03");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        QuestCatalogSyncMenu.Sync();

        var manager = SetupManager(new[] { quest1, quest2, quest3, quest4 });
        SetupTracker(manager);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log("[QUEST] 主线已生成：初访 → 拾荒 → 寻宝 → 清剿（单线，逐条解锁）。");
    }

    static QuestData CreateQuest(string id, string title, string description,
        QuestEventType type, int required, int reward, string prerequisite)
    {
        var path = $"{Folder}/Quest_{id}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);

        // 已存在也覆盖，保证改链后重跑菜单能生效
        var quest = existing != null ? existing : ScriptableObject.CreateInstance<QuestData>();

        if (existing == null) AssetDatabase.CreateAsset(quest, path);

        var so = new SerializedObject(quest);
        so.FindProperty("questId").stringValue = id;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("description").stringValue = description;
        so.FindProperty("rewardGold").intValue = reward;
        so.FindProperty("prerequisiteQuestId").stringValue = prerequisite ?? string.Empty;
        so.FindProperty("autoAccept").boolValue = false;

        var objectives = so.FindProperty("objectives");
        objectives.arraySize = 1;

        var objective = objectives.GetArrayElementAtIndex(0);
        objective.FindPropertyRelative("type").enumValueIndex = (int)type;
        objective.FindPropertyRelative("targetId").stringValue = string.Empty;
        objective.FindPropertyRelative("required").intValue = required;
        objective.FindPropertyRelative("note").stringValue = $"{QuestData.TypeName(type)} ×{required}";

        so.ApplyModifiedPropertiesWithoutUndo();

        return quest;
    }

    static QuestManager SetupManager(QuestData[] quests)
    {
        var go = GameObject.Find(ManagerObjectName);
        if (go == null)
        {
            go = new GameObject(ManagerObjectName);
            Undo.RegisterCreatedObjectUndo(go, "创建任务系统");
        }

        var manager = go.GetComponent<QuestManager>();
        if (manager == null) manager = go.AddComponent<QuestManager>();

        var so = new SerializedObject(manager);
        var list = so.FindProperty("quests");
        list.arraySize = quests.Length;

        for (int i = 0; i < quests.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = quests[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);

        return manager;
    }

    static void SetupTracker(QuestManager manager)
    {
        // HUD 里找 QuestPanel，往上找到它的根物体
        Transform panel = null;

        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            panel = FindDeep(root.transform, "QuestPanel");
            if (panel != null) break;
        }

        if (panel == null)
        {
            Debug.LogWarning("[QUEST] 场景里没找到 QuestPanel，任务追踪条没挂上");
            return;
        }

        var hudRoot = panel;
        while (hudRoot.parent != null) hudRoot = hudRoot.parent;

        var tracker = hudRoot.GetComponent<QuestTracker>();
        if (tracker == null) tracker = hudRoot.gameObject.AddComponent<QuestTracker>();

        var so = new SerializedObject(tracker);
        so.FindProperty("manager").objectReferenceValue = manager;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(tracker);
    }

    static Transform FindDeep(Transform root, string nodeName)
    {
        if (root.name == nodeName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), nodeName);
            if (found != null) return found;
        }

        return null;
    }
}
