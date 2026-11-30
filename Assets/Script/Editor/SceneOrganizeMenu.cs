using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 场景整理：
/// 1) 把顶层零散物体按分类收进空父节点（Environment / Building / Props / Gameplay / UI）
/// 2) 修正 UI 的 sortingOrder：小地图压到最底，功能面板抬到上面
///
/// 菜单：Tools/场景/整理层级与 UI 顺序
/// 只动当前场景；可撤销（Ctrl+Z）。
/// </summary>
public static class SceneOrganizeMenu
{
    // 要收进分组的顶层物体（按名字前缀匹配，找不到就跳过）
    static readonly (string group, string[] names)[] Groups =
    {
        ("Environment", new[] { "Environment", "Scene", "Directional Light", "Map", "SM_Env", "SM_Generic" }),
        ("Building", new[] { "Building", "Castle_", "Preset_Buildings_Optimized", "SM_Bld", "Props", "Other" }),
        ("Gameplay", new[] { "Gameplay", "PlayerSpawnPoint", "EnemySpawn", "Ground", "DevBootstrap", "Weapons", "Vehicles", "Battle_Dressing" }),
    };

    [MenuItem("Tools/场景/整理层级与 UI 顺序", false, 50)]
    public static void Organize()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("场景整理", "请先退出 Play 模式", "好");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        int moved = 0;

        foreach (var (groupName, prefixes) in Groups)
        {
            var group = FindRoot(groupName);
            if (group == null)
            {
                group = new GameObject(groupName).transform;
                Undo.RegisterCreatedObjectUndo(group.gameObject, "创建分组");
            }

            // 快照一份，避免边遍历边改层级
            var roots = new List<GameObject>(scene.GetRootGameObjects());

            foreach (var root in roots)
            {
                if (root == null || root.transform == group) continue;
                if (root.name == groupName) continue;

                bool match = false;
                foreach (var prefix in prefixes)
                {
                    if (root.name.StartsWith(prefix)) { match = true; break; }
                }

                if (!match) continue;

                Undo.SetTransformParent(root.transform, group, "收进分组");
                moved++;
            }
        }

        int uiTouched = FixSortingOrder();

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SCENE] 已收纳 {moved} 个顶层物体；调整 {uiTouched} 个 Canvas 的 sortingOrder。");
    }

    [MenuItem("Tools/场景/只修 UI 层级顺序", false, 51)]
    public static void FixUiOrderOnly()
    {
        int count = FixSortingOrder();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[SCENE] 调整了 {count} 个 Canvas 的 sortingOrder。");
    }

    /// <summary>
    /// 小地图压到 5（最底），功能面板抬到 20/21/22，避免互相遮挡。
    /// </summary>
    static int FixSortingOrder()
    {
        int count = 0;

        count += SetOrder<Minimap>("MinimapCanvas", 5);
        count += SetOrderByName("CharacterHubCanvas", 20);
        count += SetOrder<CharacterPanel>("CharacterPanelCanvas", 20);
        count += SetOrder<EquipmentPanel>("EquipmentPanelCanvas", 21);
        count += SetOrder<BackpackPanel>("BackpackCanvas", 22);
        count += SetOrder<EnhancePanel>("EnhanceCanvas", 23);

        // 组件所在的根 Canvas 也一并调整（有些面板的 Canvas 就在根上）
        count += SetRootCanvasOrder<CharacterPanel>(20);
        count += SetRootCanvasOrder<EquipmentPanel>(21);
        count += SetRootCanvasOrder<BackpackPanel>(22);
        count += SetRootCanvasOrder<EnhancePanel>(23);

        return count;
    }

    static int SetOrder<T>(string canvasName, int order) where T : Component
    {
        var found = Object.FindObjectOfType<T>(true);
        if (found == null) return 0;

        var canvas = found.GetComponentInChildren<Canvas>(true);
        if (canvas == null) return 0;

        if (canvas.sortingOrder == order) return 0;

        canvas.sortingOrder = order;
        EditorUtility.SetDirty(canvas);

        return 1;
    }

    static int SetOrderByName(string canvasName, int order)
    {
        var go = GameObject.Find(canvasName);
        if (go == null) return 0;

        var canvas = go.GetComponent<Canvas>();
        if (canvas == null) return 0;
        if (canvas.sortingOrder == order) return 0;

        canvas.sortingOrder = order;
        EditorUtility.SetDirty(canvas);

        return 1;
    }

    static int SetRootCanvasOrder<T>(int order) where T : Component
    {
        var found = Object.FindObjectOfType<T>(true);
        if (found == null) return 0;

        var canvas = found.GetComponent<Canvas>();
        if (canvas == null) return 0;
        if (canvas.sortingOrder == order) return 0;

        canvas.sortingOrder = order;
        EditorUtility.SetDirty(canvas);

        return 1;
    }

    static Transform FindRoot(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name == name) return go.transform;
        }

        return null;
    }
}
