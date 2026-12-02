using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 同步任务目录：把 Assets/Data/Quests 下所有任务写进 Resources/QuestCatalog。
/// 运行时即使场景里没有 QuestManager，也会自动建一个并加载这些任务。
///
/// 菜单：Tools/任务/同步任务目录
/// </summary>
public static class QuestCatalogSyncMenu
{
    const string QuestFolder = "Assets/Data/Quests";
    const string ResourcesFolder = "Assets/Resources";
    const string CatalogPath = "Assets/Resources/QuestCatalog.asset";

    /// <summary>自动同步时防止递归触发。</summary>
    public static bool IsSyncing { get; private set; }

    [MenuItem("Tools/任务/同步任务目录", false, 124)]
    public static void Sync()
    {
        if (IsSyncing) return;

        IsSyncing = true;

        try
        {
            SyncInternal();
        }
        finally
        {
            IsSyncing = false;
        }
    }

    static void SyncInternal()
    {
        var quests = LoadAllQuests();
        var catalog = EnsureCatalog();

        var so = new SerializedObject(catalog);
        var list = so.FindProperty("quests");
        list.arraySize = quests.Count;

        for (int i = 0; i < quests.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = quests[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        Debug.Log($"[QUEST] 任务目录已同步：{quests.Count} 条 → {CatalogPath}");
    }

    static List<QuestData> LoadAllQuests()
    {
        var quests = new List<QuestData>();

        if (!AssetDatabase.IsValidFolder(QuestFolder)) return quests;

        foreach (var guid in AssetDatabase.FindAssets("t:QuestData", new[] { QuestFolder }))
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(guid));
            if (quest != null) quests.Add(quest);
        }

        quests.Sort((a, b) => string.Compare(a.QuestId, b.QuestId, System.StringComparison.Ordinal));

        return quests;
    }

    static QuestCatalog EnsureCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>(CatalogPath);
        if (catalog != null) return catalog;

        if (!AssetDatabase.IsValidFolder(ResourcesFolder))
        {
            System.IO.Directory.CreateDirectory(ResourcesFolder);
            AssetDatabase.Refresh();
        }

        catalog = ScriptableObject.CreateInstance<QuestCatalog>();
        AssetDatabase.CreateAsset(catalog, CatalogPath);

        return catalog;
    }
}
