using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成角色主界面：先按统一配色搭出层级，存成预制体，再把预制体实例放进场景。
/// 和旧的 CharacterPanel / EquipmentPanel 保持同一套用法：预制体 + UIRoot 下实例 + UIManager 开关。
///
/// 菜单：Tools/UI/生成角色主界面 / 移除角色主界面
/// </summary>
public static class CharacterHubSetupMenu
{
    const string HostName = "CharacterHub";
    const string CanvasName = "CharacterHubCanvas";
    const string DataName = "GameData";
    const string PrefabPath = "Assets/UI/CharacterHub.prefab";

    const string SpriteFolder = "Assets/UI/Sprites";
    const string FontPath = "Assets/UI/Fonts/SimHei.ttf";
    const string WeaponFolder = "Assets/Data/Weapons";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    [MenuItem("Tools/UI/生成角色主界面", false, 24)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("角色界面", "Play 模式下改动不会保存，请先退出 Play。", "好");
            return;
        }

        var white = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_white.png");
        var ring = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_ring.png");
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        var database = EnsureWeapons();

        RemoveExisting();
        RemoveOldPanels();

        var scene = SceneManager.GetActiveScene();
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var parent = uiRoot != null ? uiRoot.transform : null;

        // ---- 数据组件 ----
        var dataGo = new GameObject(DataName);
        if (parent != null) dataGo.transform.SetParent(parent, false);

        var backpack = AddInventory(dataGo.transform, "BackpackInventory", 40, database);
        var warehouse = AddInventory(dataGo.transform, "WarehouseInventory", 120, database);
        var weaponStorage = AddInventory(dataGo.transform, "WeaponStorage", 24, database);

        var wallet = dataGo.AddComponent<PlayerWallet>();
        var progress = dataGo.AddComponent<WeaponProgress>();

        SeedWeapons(weaponStorage, database);

        // ---- Canvas ----
        var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "生成角色主界面");
        if (parent != null) canvasGo.transform.SetParent(parent, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // ---- 先在场景里搭好，再存成预制体 ----
        var temp = new GameObject(HostName, typeof(RectTransform));
        var hub = temp.AddComponent<CharacterHub>();

        var so = new SerializedObject(hub);
        so.FindProperty("whiteSprite").objectReferenceValue = white;
        so.FindProperty("ringSprite").objectReferenceValue = ring;
        so.FindProperty("font").objectReferenceValue = font;
        so.FindProperty("database").objectReferenceValue = database;
        so.FindProperty("wallet").objectReferenceValue = wallet;
        so.FindProperty("progress").objectReferenceValue = progress;
        so.FindProperty("backpack").objectReferenceValue = backpack;
        so.FindProperty("warehouse").objectReferenceValue = warehouse;
        so.FindProperty("weaponStorage").objectReferenceValue = weaponStorage;

        so.FindProperty("panelId").stringValue = "character";
        so.FindProperty("fullscreen").boolValue = true;
        // 开局显示，Awake 里会自动登记为"打开中"（这样光标才会释放、按钮才点得动）
        so.FindProperty("startHidden").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();

        hub.Rebuild();

        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
        Object.DestroyImmediate(temp);

        // ---- 预制体实例放进场景 ----
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);

        var hubRect = (RectTransform)instance.transform;
        hubRect.anchorMin = Vector2.zero;
        hubRect.anchorMax = Vector2.one;
        hubRect.offsetMin = Vector2.zero;
        hubRect.offsetMax = Vector2.zero;

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = instance;

        Debug.Log($"[HUB] 已生成预制体 {PrefabPath} 并放入场景。"
                  + "开局即显示；工具栏「角色」按钮会通过 UIManager.Open(\"character\") 打开它。");
    }

    [MenuItem("Tools/UI/移除角色主界面", false, 25)]
    public static void Remove()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("角色界面", "Play 模式下不能改场景。", "好");
            return;
        }

        RemoveExisting();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[HUB] 已移除场景内的实例（预制体本身保留）");
    }

    // ---------------------------------------------------------------- 工具

    static void RemoveExisting()
    {
        foreach (var name in new[] { CanvasName, DataName })
        {
            var go = GameObject.Find(name);
            while (go != null)
            {
                Object.DestroyImmediate(go);
                go = GameObject.Find(name);
            }
        }
    }

    /// <summary>旧的单面板会和 Hub 抢 panelId("character")，必须清掉。</summary>
    static void RemoveOldPanels()
    {
        foreach (var panel in Object.FindObjectsOfType<CharacterPanel>(true))
        {
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
        }

        foreach (var panel in Object.FindObjectsOfType<EquipmentPanel>(true))
        {
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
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
        bool createdDb = false;

        if (database == null)
        {
            database = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(database, DatabasePath);
            createdDb = true;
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

        if (createdDb) AssetDatabase.SaveAssets();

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
