using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 创建「角色主界面」：一个挂 CharacterHub 的节点 + 配套数据组件。
/// 界面本体由 CharacterHub 在运行时按统一配色构建，所以这里不摆 UI。
///
/// 菜单：Tools/UI/生成角色主界面 / 移除角色主界面
/// </summary>
public static class CharacterHubSetupMenu
{
    const string HostName = "CharacterHub";
    const string CanvasName = "CharacterHubCanvas";
    const string DataName = "GameData";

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
        if (font == null) font = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/SimHei.ttf");

        var database = EnsureWeapons();

        RemoveExisting();

        var scene = SceneManager.GetActiveScene();
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var parent = uiRoot != null ? uiRoot.transform : null;

        // 数据组件
        var dataGo = new GameObject(DataName);
        if (parent != null) dataGo.transform.SetParent(parent, false);

        var backpack = AddInventory(dataGo.transform, "BackpackInventory", 40, database);
        var warehouse = AddInventory(dataGo.transform, "WarehouseInventory", 120, database);
        var weaponStorage = AddInventory(dataGo.transform, "WeaponStorage", 24, database);

        var wallet = dataGo.AddComponent<PlayerWallet>();
        var progress = dataGo.AddComponent<WeaponProgress>();

        SeedWeapons(weaponStorage, database);

        // Canvas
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

        // Hub
        var hubGo = new GameObject(HostName, typeof(RectTransform));
        hubGo.transform.SetParent(canvasGo.transform, false);

        var hubRect = (RectTransform)hubGo.transform;
        hubRect.anchorMin = Vector2.zero;
        hubRect.anchorMax = Vector2.one;
        hubRect.offsetMin = Vector2.zero;
        hubRect.offsetMax = Vector2.zero;

        var hub = hubGo.AddComponent<CharacterHub>();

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
        // 先让它开局就显示，方便调布局；接好入口后勾回去
        so.FindProperty("startHidden").boolValue = false;

        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = hubGo;

        Debug.Log("[HUB] 已生成角色主界面：角色 / 强化 / 装备 / 背包 四个页签。别忘保存场景。");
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
        Debug.Log("[HUB] 已移除");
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

    /// <summary>保证有物品总表和几把武器（没有就建资产）。</summary>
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
                iso.FindProperty("description").stringValue = $"{name}：一把测试用的武器，用于验证强化流程。";
                iso.ApplyModifiedPropertiesWithoutUndo();
            }

            weapons.Add(item);
        }

        // 把武器补进总表（已有的不重复加）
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
