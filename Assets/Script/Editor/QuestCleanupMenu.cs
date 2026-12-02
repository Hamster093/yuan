using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 清理旧任务系统残留：
///   - 场景里旧的 NPC_Quest / NPC_农民（挂着已删除的 QuestGiver，会变成 Missing Script）
///   - Assets/Data/Dialogues 下的旧对话资产（对话已并入任务数据）
///
/// 菜单：Tools/任务/清理旧任务残留
/// </summary>
public static class QuestCleanupMenu
{
    [MenuItem("Tools/任务/清理旧任务残留", false, 125)]
    public static void Cleanup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("清理", "请先退出 Play 模式", "好");
            return;
        }

        if (!EditorUtility.DisplayDialog("清理旧任务残留",
                "将删除场景里的旧 NPC_Quest / NPC_农民，以及 Assets/Data/Dialogues 下的旧对话资产。\n继续？",
                "清理", "取消"))
        {
            return;
        }

        int removedObjects = 0;

        foreach (var name in new[] { "NPC_Quest", "NPC_农民" })
        {
            var go = GameObject.Find(name);

            while (go != null)
            {
                Object.DestroyImmediate(go);
                removedObjects++;
                go = GameObject.Find(name);
            }
        }

        int removedAssets = 0;

        if (AssetDatabase.IsValidFolder("Assets/Data/Dialogues"))
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Data/Dialogues" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);

                if (AssetDatabase.DeleteAsset(path)) removedAssets++;
            }
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log($"[QUEST] 清理完成：删除场景物体 {removedObjects} 个，旧对话资产 {removedAssets} 个。"
                  + "接着用 NPC 编辑器重新生成 npc_chief / npc_farmer。");
    }
}
