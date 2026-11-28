using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 删除场景里残留的旧 HUD 对象（没有 CombatHud 组件、只叫 "HUD" 的那些），
/// 它们通常是一张全屏 Image，会把 UI 点击全吃掉。
/// 菜单：Tools/UI/清理残留 HUD
/// </summary>
public static class StrayHudCleanup
{
    static readonly string[] Scenes =
    {
        "Assets/Scenes/GameScenes.unity",
        "Assets/Scenes/BossArena.unity",
    };

    [MenuItem("Tools/UI/清理残留 HUD")]
    public static void Run()
    {
        int total = 0;

        foreach (var scenePath in Scenes)
        {
            if (!File.Exists(scenePath)) continue;

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int removed = 0;

            foreach (var transform in Object.FindObjectsOfType<Transform>(true))
            {
                if (transform.name != "HUD") continue;
                if (transform.GetComponent<CombatHud>() != null) continue;

                Debug.Log($"[UI] {scene.name}: 删除残留对象 {transform.name}");
                Object.DestroyImmediate(transform.gameObject);
                removed++;
            }

            if (removed == 0) continue;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            total += removed;
        }

        Debug.Log($"[UI] 残留 HUD 清理完成，共删除 {total} 个");
    }
}
