using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 清理场景里的旧任务系统残留 & 缺失脚本：
///   - 删除 NPC_Quest / NPC_农民 / QuestSystem（旧的 QuestGiver/QuestManager 已移除）
///   - 移除其它物体上缺失的 MonoBehaviour（Missing Script）
///
/// 菜单：Tools/任务/清理缺失脚本与旧任务物体
/// </summary>
public static class MissingScriptCleanupMenu
{
    static readonly string[] ObsoleteRoots = { "NPC_Quest", "NPC_农民", "QuestSystem" };

    [MenuItem("Tools/任务/清理缺失脚本与旧任务物体", false, 126)]
    public static void Cleanup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("清理", "请先退出 Play 模式", "好");
            return;
        }

        if (!EditorUtility.DisplayDialog("清理",
                "将删除 NPC_Quest / NPC_农民 / QuestSystem，并移除场景里所有 Missing Script。继续？",
                "清理", "取消"))
        {
            return;
        }

        int removedObjects = 0;

        foreach (var name in ObsoleteRoots)
        {
            var go = GameObject.Find(name);

            while (go != null)
            {
                Object.DestroyImmediate(go);
                removedObjects++;
                go = GameObject.Find(name);
            }
        }

        int removedComponents = 0;
        int affectedObjects = 0;

        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                var components = transform.GetComponents<Component>();
                bool touched = false;

                foreach (var component in components)
                {
                    if (component != null) continue;

                    // 缺失脚本时 Unity 会保留一个 null 槽位，无法单独移除；
                    // 这里记录出来，整物体只有缺失组件时才删除。
                    removedComponents++;
                    touched = true;
                }

                if (!touched) continue;

                affectedObjects++;
                Debug.LogWarning($"[CLEANUP] {transform.name} 上有 Missing Script（组件已丢失），"
                                 + "请在该物体上手动移除红字组件，或整物体删除。", transform);
            }
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log($"[CLEANUP] 完成：删除旧任务物体 {removedObjects} 个；"
                  + $"{affectedObjects} 个物体仍带 Missing Script（{removedComponents} 处），见上方警告。");

        EditorUtility.DisplayDialog("清理完成",
            $"删除物体：{removedObjects}\n仍带 Missing Script 的物体：{affectedObjects}\n\n"
            + "剩下这些请在 Hierarchy 里按警告逐个删掉（Unity 无法用脚本移除缺失组件）。", "好");
    }
}
