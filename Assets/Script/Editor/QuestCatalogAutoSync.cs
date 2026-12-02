using UnityEditor;

/// <summary>
/// 任务资产变更时自动同步任务目录，避免"改了任务但忘记跑菜单"。
/// </summary>
public sealed class QuestCatalogAutoSync : AssetPostprocessor
{
    private const string QuestFolder = "Assets/Data/Quests";
    private const string CatalogPath = "Assets/Resources/QuestCatalog.asset";

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted,
        string[] moved, string[] movedFrom)
    {
        if (QuestCatalogSyncMenu.IsSyncing) return;

        if (!TouchesQuests(imported) && !TouchesQuests(deleted) && !TouchesQuests(moved)) return;

        // 延后到资源导入结束再同步，避免在导入回调里改资源
        EditorApplication.delayCall += () =>
        {
            if (QuestCatalogSyncMenu.IsSyncing) return;

            QuestCatalogSyncMenu.Sync();
        };
    }

    private static bool TouchesQuests(string[] paths)
    {
        if (paths == null) return false;

        foreach (var path in paths)
        {
            if (string.IsNullOrEmpty(path)) continue;
            if (path == CatalogPath) continue;

            if (path.StartsWith(QuestFolder)) return true;
        }

        return false;
    }
}
