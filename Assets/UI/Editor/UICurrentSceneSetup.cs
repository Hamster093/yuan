using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 只处理当前打开的场景，不会切换场景。
/// 菜单：Tools/UI/修复当前场景 UI
/// 作用：整理 UI 根节点、补齐缺失面板、接工具栏、激活 Player、加单机引导。
/// </summary>
public static class UICurrentSceneSetup
{
    static readonly string[] PanelPrefabs =
    {
        "Assets/UI/CharacterPanel.prefab",
        "Assets/UI/EquipmentPanel.prefab",
        "Assets/UI/GachaPanel.prefab",
        "Assets/UI/ShopPanel.prefab",
    };

    static readonly string[] ToolbarButtons =
    {
        "BtnCharacter", "BtnInventory", "BtnGacha", "BtnShop", "BtnDungeon",
    };

    [MenuItem("Tools/UI/修复当前场景 UI")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            Debug.LogWarning("[UI] 当前没有一个已保存的场景");
            return;
        }

        bool changed = false;

        // 1) 激活场景里的 Player
        foreach (var player in Object.FindObjectsOfType<Player>(true))
        {
            if (!player.gameObject.activeSelf)
            {
                player.gameObject.SetActive(true);
                changed = true;
                Debug.Log("[UI] Player 已激活");
            }
        }

        // 2) UI 根
        var hud = Object.FindObjectOfType<CombatHud>(true);

        if (hud == null)
        {
            const string hudPath = "Assets/UI/CombatHud.prefab";
            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath);

            if (hudPrefab == null)
            {
                Debug.LogError("[UI] 找不到 CombatHud.prefab");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            hud = instance.GetComponent<CombatHud>();
            changed = true;
            Debug.Log("[UI] 当前场景没有 HUD，已从预制体创建");
        }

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
        }
        else if (uiRoot.GetComponent<UIRoot>() == null)
        {
            uiRoot.AddComponent<UIRoot>();
            changed = true;
        }

        if (hud.transform.parent != uiRoot.transform)
        {
            hud.transform.SetParent(uiRoot.transform, false);
            changed = true;
        }

        // 3) 面板补齐 + 挂到 UI 下
        foreach (var path in PanelPrefabs)
        {
            if (!File.Exists(path)) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            string panelName = Path.GetFileNameWithoutExtension(path);
            UIPanel existing = null;

            foreach (var panel in Object.FindObjectsOfType<UIPanel>(true))
            {
                if (panel.PanelId == PanelIdOf(panelName)) existing = panel;
            }

            if (existing == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = panelName;
                instance.transform.SetParent(uiRoot.transform, false);
                changed = true;
                Debug.Log($"[UI] 补齐面板 {panelName}");
            }
        }

        foreach (var panel in Object.FindObjectsOfType<UIPanel>(true))
        {
            if (panel.transform.parent == uiRoot.transform) continue;

            panel.transform.SetParent(uiRoot.transform, false);
            changed = true;
        }

        // 4) 工具栏接线
        if (WireToolbar(hud)) changed = true;

        // 5) 单机引导
        if (Object.FindObjectOfType<OfflineSceneBootstrap>() == null)
        {
            var go = new GameObject("DevBootstrap");
            go.AddComponent<OfflineSceneBootstrap>();
            changed = true;
        }

        if (!changed)
        {
            Debug.Log("[UI] 当前场景已是最新状态，无需修改");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[UI] {scene.name} 修复完成");
    }

    static string PanelIdOf(string prefabName)
    {
        return prefabName.Replace("Panel", "").ToLowerInvariant();
    }

    static bool WireToolbar(CombatHud hud)
    {
        var bridge = hud.GetComponent<UIToolbarBridge>();
        if (bridge == null) bridge = hud.gameObject.AddComponent<UIToolbarBridge>();

        var so = new SerializedObject(bridge);
        bool changed = false;

        changed |= Assign(so, "characterButton", FindButton(hud.transform, ToolbarButtons[0]));
        changed |= Assign(so, "equipmentButton", FindButton(hud.transform, ToolbarButtons[1]));
        changed |= Assign(so, "gachaButton", FindButton(hud.transform, ToolbarButtons[2]));
        changed |= Assign(so, "shopButton", FindButton(hud.transform, ToolbarButtons[3]));
        changed |= Assign(so, "dungeonButton", FindButton(hud.transform, ToolbarButtons[4]));

        so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    static bool Assign(SerializedObject so, string field, Button button)
    {
        var prop = so.FindProperty(field);
        if (prop == null) return false;
        if (prop.objectReferenceValue == button) return false;

        prop.objectReferenceValue = button;
        return true;
    }

    static Button FindButton(Transform root, string name)
    {
        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == name) return button;
        }

        Debug.LogWarning($"[UI] 没找到按钮 {name}");
        return null;
    }
}
