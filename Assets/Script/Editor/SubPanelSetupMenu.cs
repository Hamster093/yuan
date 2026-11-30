using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 在既有架构上补两个面板：背包(id=backpack)、强化(id=enhance)。
/// 同时把 CharacterPanel 的 Side2 / Side4 接到这两个面板上（Side1 角色、Side3 装备保持原样）。
///
/// 菜单：Tools/UI/生成背包与强化面板 / 移除
/// </summary>
public static class SubPanelSetupMenu
{
    const string DataName = "SubPanelData";
    const string CanvasSuffix = "Canvas";

    const string BackpackPrefab = "Assets/UI/BackpackPanel.prefab";
    const string EnhancePrefab = "Assets/UI/EnhancePanel.prefab";

    const string SpriteFolder = "Assets/UI/Sprites";
    const string FontPath = "Assets/UI/Fonts/SimHei.ttf";
    const string WeaponFolder = "Assets/Data/Weapons";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    [MenuItem("Tools/UI/生成背包与强化面板", false, 26)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("面板", "Play 模式下改动不会保存，请先退出 Play。", "好");
            return;
        }

        var white = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_white.png");
        var ring = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_ring.png");
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var database = EnsureWeapons();

        RemoveExisting();

        var scene = SceneManager.GetActiveScene();
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var root = uiRoot != null ? uiRoot.transform : null;

        // 数据
        var dataGo = new GameObject(DataName);
        if (root != null) dataGo.transform.SetParent(root, false);

        var backpack = AddInventory(dataGo.transform, "BackpackInventory", 40, database);
        var warehouse = AddInventory(dataGo.transform, "WarehouseInventory", 120, database);
        var weaponStorage = AddInventory(dataGo.transform, "WeaponStorage", 24, database);
        var progress = dataGo.AddComponent<WeaponProgress>();

        SeedWeapons(weaponStorage, database);

        // 两个面板预制体
        var backpackPrefab = BuildPrefab<BackpackPanel>(BackpackPrefab, "BackpackCanvas", 26, root, white, font,
            (so) =>
            {
                so.FindProperty("panelId").stringValue = "backpack";
                so.FindProperty("backpack").objectReferenceValue = backpack;
                so.FindProperty("warehouse").objectReferenceValue = warehouse;
            });

        var enhancePrefab = BuildPrefab<EnhancePanel>(EnhancePrefab, "EnhanceCanvas", 27, root, white, font,
            (so) =>
            {
                so.FindProperty("panelId").stringValue = "enhance";
                so.FindProperty("weaponStorage").objectReferenceValue = weaponStorage;
                so.FindProperty("progress").objectReferenceValue = progress;
            });

        PrefabUtility.InstantiatePrefab(backpackPrefab, root);
        PrefabUtility.InstantiatePrefab(enhancePrefab, root);

        WireCharacterPanel();

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[SUBPANEL] 已生成背包(id=backpack)与强化(id=enhance)，并把 CharacterPanel 的 Side2/Side4 接上。"
                  + "旧的 CharacterPanel / EquipmentPanel 未改动。");
    }

    [MenuItem("Tools/UI/修复：放回角色与装备面板", false, 29)]
    public static void RestoreMainPanels()
    {
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var parent = uiRoot != null ? uiRoot.transform : null;

        RestoreOne<CharacterPanel>("Assets/UI/CharacterPanel.prefab", parent);
        RestoreOne<EquipmentPanel>("Assets/UI/EquipmentPanel.prefab", parent);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[FIX] 角色/装备面板已检查并放回场景（已存在则跳过）。");
    }

    static void RestoreOne<T>(string path, Transform parent) where T : Component
    {
        if (Object.FindObjectOfType<T>(true) != null) return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError($"[FIX] 找不到 {path}");
            return;
        }

        var instance = PrefabUtility.InstantiatePrefab(prefab, parent);
        Debug.Log($"[FIX] 已放回 {instance.name}");

        if (instance is GameObject go) go.SetActive(true);
    }

    [MenuItem("Tools/UI/清理场景遗留 UI", false, 28)]
    public static void CleanupScene()
    {
        // 只清理这几轮生成器留下的东西，不碰你自己搭的 UI
        string[] leftovers =
        {
            "InventoryCanvas", "CharacterHubCanvas", "CharacterHub",
            "GameData", "SubPanelData", "BackpackCanvas", "EnhanceCanvas",
        };

        int removed = 0;

        foreach (var name in leftovers)
        {
            var go = GameObject.Find(name);
            while (go != null)
            {
                Debug.Log($"[CLEAN] 删除遗留对象：{go.name}");
                Object.DestroyImmediate(go);
                removed++;
                go = GameObject.Find(name);
            }
        }

        removed += RemoveDuplicatePanels();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[CLEAN] 完成，共删除 {removed} 个对象。");
    }

    /// <summary>
    /// 同名面板实例只保留第一个，其余删掉（重复实例会互相挡射线，表现为按钮点不到）。
    /// </summary>
    static int RemoveDuplicatePanels()
    {
        string[] names =
        {
            "GachaPanel", "ShopPanel", "CharacterPanel", "EquipmentPanel",
            "BackpackPanel", "EnhancePanel", "BackpackCanvas", "EnhanceCanvas",
        };

        int removed = 0;

        foreach (var target in names)
        {
            var found = new System.Collections.Generic.List<GameObject>();
            CollectByName(SceneManager.GetActiveScene().GetRootGameObjects(), target, found);

            for (int i = 1; i < found.Count; i++)
            {
                Debug.Log($"[CLEAN] 删除重复面板：{found[i].name}");
                Object.DestroyImmediate(found[i]);
                removed++;
            }
        }

        return removed;
    }

    static void CollectByName(GameObject[] roots, string target, System.Collections.Generic.List<GameObject> found)
    {
        foreach (var root in roots)
        {
            if (root == null) continue;
            Walk(root.transform, target, found);
        }
    }

    static void Walk(Transform node, string target, System.Collections.Generic.List<GameObject> found)
    {
        if (node.name == target) found.Add(node.gameObject);

        for (int i = 0; i < node.childCount; i++) Walk(node.GetChild(i), target, found);
    }

    [MenuItem("Tools/UI/移除背包与强化面板", false, 27)]
    public static void Remove()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("面板", "Play 模式下不能改场景。", "好");
            return;
        }

        RemoveExisting();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[SUBPANEL] 已移除场景内的实例（预制体保留）");
    }

    // ---------------------------------------------------------------- 构建

    /// <summary>建一个「Canvas + 面板组件」的预制体并返回资源。</summary>
    static GameObject BuildPrefab<T>(string path, string canvasName, int sortingOrder, Transform parent,
        Sprite white, Font font, System.Action<SerializedObject> extra) where T : UIPanel
    {
        var go = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = go.AddComponent<T>();

        var so = new SerializedObject(panel);
        so.FindProperty("whiteSprite").objectReferenceValue = white;
        so.FindProperty("ringSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_ring.png");
        so.FindProperty("font").objectReferenceValue = font;
        so.FindProperty("fullscreen").boolValue = true;
        so.FindProperty("startHidden").boolValue = true;
        extra(so);
        so.ApplyModifiedPropertiesWithoutUndo();

        // 把层级烘进预制体：先让面板在编辑器里搭一遍，再存资产
        var build = panel.GetType().GetMethod("BuildForEditor");
        build?.Invoke(panel, null);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);

        return prefab;
    }

    /// <summary>把 CharacterPanel 的 Side2 / Side4 接到新面板上。</summary>
    static void WireCharacterPanel()
    {
        var panel = Object.FindObjectOfType<CharacterPanel>(true);
        if (panel == null)
        {
            Debug.LogWarning("[SUBPANEL] 场景里没找到 CharacterPanel，Side2/Side4 没接上");
            return;
        }

        var side2 = panel.transform.Find("Side2");
        var side4 = panel.transform.Find("Side4");

        var so = new SerializedObject(panel);

        if (side2 != null)
        {
            so.FindProperty("backpackTabButton").objectReferenceValue = side2.GetComponent<Button>();
        }
        else
        {
            Debug.LogWarning("[SUBPANEL] CharacterPanel 下没找到 Side2");
        }

        if (side4 != null)
        {
            so.FindProperty("enhanceTabButton").objectReferenceValue = side4.GetComponent<Button>();
        }
        else
        {
            Debug.LogWarning("[SUBPANEL] CharacterPanel 下没找到 Side4");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(panel);
    }

    static void RemoveExisting()
    {
        foreach (var name in new[] { "BackpackCanvas", "EnhanceCanvas", DataName })
        {
            var go = GameObject.Find(name);
            while (go != null)
            {
                Object.DestroyImmediate(go);
                go = GameObject.Find(name);
            }
        }
    }

    static Inventory AddInventory(Transform parent, string name, int capacity, ItemDatabase database)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var inventory = go.AddComponent<Inventory>();
        var so = new SerializedObject(inventory);
        so.FindProperty("slotCapacity").intValue = capacity;
        so.FindProperty("database").objectReferenceValue = database;
        so.ApplyModifiedPropertiesWithoutUndo();

        return inventory;
    }

    static ItemDatabase EnsureWeapons()
    {
        EnsureFolder("Assets/Data");
        EnsureFolder(WeaponFolder);

        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
        bool created = false;

        if (database == null)
        {
            database = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(database, DatabasePath);
            created = true;
        }

        var specs = new[]
        {
            ("weapon_katana", "试作斩岩", 42, 500),
            ("weapon_greatsword", "狼的末路", 68, 800),
            ("weapon_bow", "绝弦", 35, 400),
        };

        var weapons = new System.Collections.Generic.List<ItemData>();

        foreach (var (id, name, attack, cost) in specs)
        {
            string path = $"{WeaponFolder}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);

            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, path);

                var iso = new SerializedObject(item);
                iso.FindProperty("itemId").stringValue = id;
                iso.FindProperty("displayName").stringValue = name;
                iso.FindProperty("category").enumValueIndex = (int)ItemData.Category.Weapon;
                iso.FindProperty("rarity").intValue = 4;
                iso.FindProperty("maxStack").intValue = 1;
                iso.FindProperty("attackBonus").intValue = attack;
                iso.FindProperty("enhanceCostBase").intValue = cost;
                iso.FindProperty("description").stringValue = $"{name}：测试用武器，用于验证强化流程。";
                iso.ApplyModifiedPropertiesWithoutUndo();
            }

            weapons.Add(item);
        }

        var dso = new SerializedObject(database);
        var itemsProp = dso.FindProperty("items");
        var existing = new System.Collections.Generic.HashSet<string>();

        for (int i = 0; i < itemsProp.arraySize; i++)
        {
            var refItem = itemsProp.GetArrayElementAtIndex(i).objectReferenceValue as ItemData;
            if (refItem != null) existing.Add(refItem.name);
        }

        foreach (var weapon in weapons)
        {
            if (existing.Contains(weapon.name)) continue;

            itemsProp.arraySize++;
            itemsProp.GetArrayElementAtIndex(itemsProp.arraySize - 1).objectReferenceValue = weapon;
        }

        dso.ApplyModifiedPropertiesWithoutUndo();

        if (created) AssetDatabase.SaveAssets();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return database;
    }

    static void SeedWeapons(Inventory storage, ItemDatabase database)
    {
        if (storage == null || database == null || storage.SlotCount > 0) return;

        foreach (var item in database.All)
        {
            if (item == null || !item.IsWeapon) continue;

            storage.Add(item, 1);
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string leaf = slash > 0 ? path.Substring(slash + 1) : path;

        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, leaf);
    }
}
