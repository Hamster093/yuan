using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 清理重复的 EventSystem：HUD 预制体只保留一个，场景里的全部删掉
/// （HUD 跨场景常驻，EventSystem 跟着它走就够了）。
/// </summary>
public static class EventSystemCleanup
{
    const string HudPath = "Assets/UI/CombatHud.prefab";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/GameScenes.unity",
        "Assets/Scenes/BossArena.unity",
    };

    public static void Run()
    {
        CleanHud();
        CleanScenes();
    }

    static void CleanHud()
    {
        if (!File.Exists(HudPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var systems = contents.GetComponentsInChildren<EventSystem>(true);
            for (int i = 1; i < systems.Length; i++)
            {
                Object.DestroyImmediate(systems[i].gameObject);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, HudPath);
            Debug.Log($"[UI] HUD 里的 EventSystem 保留 1 个，删除 {Mathf.Max(0, systems.Length - 1)} 个");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void CleanScenes()
    {
        foreach (var scenePath in Scenes)
        {
            if (!File.Exists(scenePath)) continue;

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var systems = Object.FindObjectsOfType<EventSystem>();
            if (systems.Length == 0) continue;

            foreach (var system in systems)
            {
                Object.DestroyImmediate(system.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[UI] {scene.name}: 删除 {systems.Length} 个场景内 EventSystem");
        }
    }
}
