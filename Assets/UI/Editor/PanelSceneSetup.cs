using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一次性：把四个面板放进两个场景，并给 HUD 顶部工具栏补齐入口按钮。
/// 删除 Assets/UI/.panels_scene 可重跑。
/// </summary>
[InitializeOnLoad]
public static class PanelSceneSetup
{
    const string HudPath = "Assets/UI/CombatHud.prefab";
    const string Marker = "Assets/UI/.panels_scene";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/GameScenes.unity",
        "Assets/Scenes/BossArena.unity",
    };

    static readonly string[] PanelPrefabs =
    {
        "Assets/UI/CharacterPanel.prefab",
        "Assets/UI/EquipmentPanel.prefab",
        "Assets/UI/GachaPanel.prefab",
        "Assets/UI/ShopPanel.prefab",
    };

    static PanelSceneSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        RunAll(force: false);

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    /// <summary>菜单入口：可重复执行，已存在的面板不会重复放置。</summary>
    [MenuItem("Tools/UI/一键接入面板与工具栏")]
    public static void RunAllFromMenu()
    {
        RunAll(force: true);
    }

    static void RunAll(bool force)
    {
        foreach (var scenePath in Scenes)
        {
            if (File.Exists(scenePath)) SetupScene(scenePath);
        }

        ExtendToolbar();

        Debug.Log("[UI] 面板放置 + 工具栏接线完成");
    }

    static void SetupScene(string scenePath)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool changed = false;

        foreach (var prefabPath in PanelPrefabs)
        {
            if (!File.Exists(prefabPath)) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) continue;

            string sceneName = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            if (ExistsInScene(sceneName)) continue;

            PrefabUtility.InstantiatePrefab(prefab);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[UI] {scene.name}: 面板已放入");
        }
    }

    static bool ExistsInScene(string prefabName)
    {
        foreach (var transform in Object.FindObjectsOfType<Transform>())
        {
            if (transform.name == prefabName) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- 工具栏

    static void ExtendToolbar()
    {
        if (!File.Exists(HudPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var hud = contents.GetComponent<CombatHud>();
            if (hud == null) return;

            var topBar = contents.transform.Find("TopBar");
            if (topBar == null)
            {
                Debug.LogWarning("[UI] 找不到 TopBar");
                return;
            }

            var inventory = topBar.Find("BtnInventory");
            if (inventory == null)
            {
                Debug.LogWarning("[UI] 找不到 BtnInventory，无法克隆按钮");
                return;
            }

            var templateRect = inventory.GetComponent<RectTransform>();
            float step = -(templateRect.sizeDelta.x + 12f);

            CreateToolButton(topBar, inventory, "BtnGacha", "寻访", templateRect, step * 1);
            CreateToolButton(topBar, inventory, "BtnShop", "商店", templateRect, step * 2);
            CreateToolButton(topBar, inventory, "BtnDungeon", "副本", templateRect, step * 3);

            var bridge = contents.GetComponent<UIToolbarBridge>();
            if (bridge == null) bridge = contents.AddComponent<UIToolbarBridge>();

            var so = new SerializedObject(bridge);
            so.FindProperty("characterButton").objectReferenceValue = FindButton(contents.transform, "BtnCharacter");
            so.FindProperty("equipmentButton").objectReferenceValue = FindButton(contents.transform, "BtnInventory");
            so.FindProperty("gachaButton").objectReferenceValue = FindButton(contents.transform, "BtnGacha");
            so.FindProperty("shopButton").objectReferenceValue = FindButton(contents.transform, "BtnShop");
            so.FindProperty("dungeonButton").objectReferenceValue = FindButton(contents.transform, "BtnDungeon");
            so.FindProperty("dungeonSceneName").stringValue = "BossArena";
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, HudPath);
            Debug.Log("[UI] 顶部工具栏已补齐 寻访 / 商店 / 副本");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void CreateToolButton(Transform parent, Transform template, string name, string label,
        RectTransform templateRect, float offsetX)
    {
        if (parent.Find(name) != null) return;

        var clone = Object.Instantiate(template.gameObject, parent, false);
        clone.name = name;

        var rect = clone.GetComponent<RectTransform>();
        rect.anchoredPosition = templateRect.anchoredPosition + new Vector2(offsetX, 0f);

        var text = clone.GetComponentInChildren<Text>();
        if (text != null) text.text = label;
    }

    static Button FindButton(Transform root, string name)
    {
        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == name) return button;
        }

        return null;
    }
}
