using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 场景整理：把根物体按用途收进几个容器，UI 排序也一并处理。
///
/// 菜单：
///   Tools/场景/整理场景根物体（分组）   —— 把散落的根物体归到 Environment / Gameplay / Systems
///   Tools/场景/还原根物体（取消分组）   —— 把容器里的物体放回根
///
/// 判断规则写在 Classify()，想调整优先级改那一处即可。
/// 已经有容器时不会重复创建，可反复执行。
/// </summary>
public static class SceneGroupMenu
{
    const string EnvironmentRoot = "[场景] Environment";
    const string GameplayRoot = "[场景] Gameplay";
    const string SystemsRoot = "[场景] Systems";

    static readonly string[] EnvironmentKeys =
    {
        "terrain", "ground", "polygon", "rock", "tree", "grass", "house", "building",
        "fence", "prop", "environment", "water", "cliff", "road", "bridge",
    };

    static readonly string[] GameplayKeys =
    {
        "anchor", "npc", "chest", "gather", "mechanism", "enemy", "spawn", "boss",
        "portal", "dungeon", "quest",
    };

    [MenuItem("Tools/场景/整理场景根物体（分组）", false, 150)]
    public static void Group()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("场景整理", "请先退出 Play 模式", "好");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        var roots = new List<GameObject>(scene.GetRootGameObjects());

        var environment = GetOrCreate(EnvironmentRoot);
        var gameplay = GetOrCreate(GameplayRoot);
        var systems = GetOrCreate(SystemsRoot);

        int moved = 0;

        foreach (var go in roots)
        {
            if (go == null) continue;
            if (IsContainer(go)) continue;
            if (!go.scene.IsValid()) continue;   // 跳过预制体阶段对象

            // 玩家、UI 根、网络管理器不移动
            if (go.GetComponent<Player>() != null) continue;
            if (go.GetComponent<UIRoot>() != null) continue;
            if (go.GetComponent<UIManager>() != null) continue;
            if (go.name.StartsWith("Mirror")) continue;

            var target = Classify(go);
            if (target == null) continue;

            Undo.SetTransformParent(go.transform, target.transform, "整理场景根物体");
            moved++;
        }

        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[SCENE] 已整理 {moved} 个根物体：Environment / Gameplay / Systems。"
                  + "玩家、UIRoot、UIManager、Mirror 保持原位。");
    }

    [MenuItem("Tools/场景/还原根物体（取消分组）", false, 151)]
    public static void Ungroup()
    {
        var scene = SceneManager.GetActiveScene();
        var roots = new List<GameObject>(scene.GetRootGameObjects());

        int moved = 0;

        foreach (var go in roots)
        {
            if (!IsContainer(go)) continue;

            var children = new List<Transform>();

            for (int i = 0; i < go.transform.childCount; i++) children.Add(go.transform.GetChild(i));

            foreach (var child in children)
            {
                Undo.SetTransformParent(child, null, "还原场景根物体");
                moved++;
            }

            Undo.DestroyObjectImmediate(go);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SCENE] 已还原 {moved} 个根物体。");
    }

    static bool IsContainer(GameObject go)
    {
        return go.name == EnvironmentRoot || go.name == GameplayRoot || go.name == SystemsRoot;
    }

    static GameObject GetOrCreate(string name)
    {
        var existing = GameObject.Find(name);
        if (existing != null) return existing;

        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "创建场景分组");

        return go;
    }

    /// <summary>按名字归类；返回 null 表示不移动。</summary>
    static GameObject Classify(GameObject go)
    {
        string lower = go.name.ToLowerInvariant();

        foreach (var key in GameplayKeys)
        {
            if (lower.Contains(key)) return GameObject.Find(GameplayRoot);
        }

        foreach (var key in EnvironmentKeys)
        {
            if (lower.Contains(key)) return GameObject.Find(EnvironmentRoot);
        }

        // 其余带管理器/相机/灯光的收进 Systems
        if (lower.Contains("manager") || lower.Contains("system") || lower.Contains("camera")
            || lower.Contains("light") || lower.Contains("volume") || lower.Contains("audio")
            || lower.Contains("event") || lower.Contains("preview"))
        {
            return GameObject.Find(SystemsRoot);
        }

        return null;
    }
}
