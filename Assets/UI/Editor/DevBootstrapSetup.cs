using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：给两个场景放一个单机开发引导（无 NetworkManager 时自动启用 Player）。
/// 删除 Assets/Scenes/.dev_bootstrap 可重跑。
/// </summary>
[InitializeOnLoad]
public static class DevBootstrapSetup
{
    const string Marker = "Assets/Scenes/.dev_bootstrap";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/GameScenes.unity",
        "Assets/Scenes/BossArena.unity",
    };

    [InitializeOnLoad]
    private static class Bootstrap
    {
        static Bootstrap()
        {
            if (File.Exists(Marker)) return;

            EditorApplication.delayCall += () =>
            {
                Run();
                File.WriteAllText(Marker, "done");
                AssetDatabase.ImportAsset(Marker);
            };
        }
    }

    [MenuItem("Tools/UI/添加单机开发引导")]
    public static void Run()
    {
        foreach (var scenePath in Scenes)
        {
            if (!File.Exists(scenePath)) continue;

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool changed = false;

            if (Object.FindObjectOfType<OfflineSceneBootstrap>() == null)
            {
                var go = new GameObject("DevBootstrap");
                go.AddComponent<OfflineSceneBootstrap>();
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[DEV] {scene.name}: 已添加单机引导");
            }
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
