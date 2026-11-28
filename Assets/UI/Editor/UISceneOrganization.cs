using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 整理 UI 层级：
/// 1) 激活 Player（之前被存成了 inactive）
/// 2) 新建一个空物体 "UI" 作为根（不带 Canvas），挂 UIRoot 负责跨场景常驻
/// 3) 把 HUD 和所有面板挂到它下面，场景里只剩一个 UI 根
/// 菜单：Tools/UI/整理 UI 根节点
/// </summary>
public static class UISceneOrganization
{
    const string Marker = "Assets/UI/.ui_root_org";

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
            if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
        }
    }

    [MenuItem("Tools/UI/整理 UI 根节点")]
    public static void Run()
    {
        foreach (var scenePath in Scenes)
        {
            if (File.Exists(scenePath)) Organize(scenePath);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
        Debug.Log("[UI] UI 根节点整理完成");
    }

    static void Organize(string scenePath)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool changed = false;

        // 1) Player 激活
        foreach (var player in Object.FindObjectsOfType<Player>(true))
        {
            if (player.gameObject.activeSelf) continue;

            player.gameObject.SetActive(true);
            changed = true;
            Debug.Log($"[UI] {scene.name}: Player 已激活");
        }

        var hud = Object.FindObjectOfType<CombatHud>(true);
        if (hud == null)
        {
            Debug.LogWarning($"[UI] {scene.name}: 没有 HUD，跳过");
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            return;
        }

        // 2) 找/建空的 UI 根（不能是 Canvas，否则面板会变成嵌套 Canvas）
        GameObject uiRoot = null;

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "UI" && root.GetComponent<Canvas>() == null)
            {
                uiRoot = root;
                break;
            }
        }

        if (uiRoot == null)
        {
            uiRoot = new GameObject("UI");
            uiRoot.AddComponent<UIRoot>();
            changed = true;
            Debug.Log($"[UI] {scene.name}: 新建 UI 根节点");
        }
        else if (uiRoot.GetComponent<UIRoot>() == null)
        {
            uiRoot.AddComponent<UIRoot>();
            changed = true;
        }

        // 3) HUD 挂到 UI 下
        if (hud.transform.parent != uiRoot.transform)
        {
            hud.transform.SetParent(uiRoot.transform, false);
            changed = true;
        }

        // 4) 面板挂到 UI 下
        foreach (var panel in Object.FindObjectsOfType<UIPanel>(true))
        {
            if (panel.transform.parent == uiRoot.transform) continue;

            panel.transform.SetParent(uiRoot.transform, false);
            changed = true;
        }

        if (!changed) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[UI] {scene.name}: 层级整理完成");
    }
}
