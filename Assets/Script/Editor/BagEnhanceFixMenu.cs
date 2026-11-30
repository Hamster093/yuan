using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 一键修好背包/强化面板：
/// 1. 确保数据容器存在（背包 40 / 仓库 120 / 强化进度）
/// 2. 确保两个面板实例在场景里（没有就从预制体实例化）
/// 3. 把面板上的库存引用接好（不用手拖）
/// 4. 把当 Body 用的 InventoryCanvas 规范化：去掉嵌套 Canvas、拉伸铺满
/// 5. 把四个面板预制体登记进 UIManager 的 Panel Prefabs，Open&lt;T&gt;() 才能兜底创建
///
/// 菜单：Tools/UI/一键修好背包与强化面板
/// </summary>
public static class BagEnhanceFixMenu
{
    const string BackpackPrefabPath = "Assets/UI/BackpackPanel.prefab";
    const string EnhancePrefabPath = "Assets/UI/EnhancePanel.prefab";
    const string CharacterPrefabPath = "Assets/UI/CharacterPanel.prefab";
    const string EquipmentPrefabPath = "Assets/UI/EquipmentPanel.prefab";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    [MenuItem("Tools/UI/一键修好背包与强化面板", false, 40)]
    public static void Fix()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("修复", "请先退出 Play 模式", "好");
            return;
        }

        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var parent = uiRoot != null ? uiRoot.transform : null;
        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);

        // ---- 数据 ----
        var backpack = FindOrCreateInventory("BackpackInventory", 40, database, parent);
        var warehouse = FindOrCreateInventory("WarehouseInventory", 120, database, parent);
        var progress = FindOrCreateComponent<WeaponProgress>("WeaponProgress", parent);

        // ---- 面板实例 ----
        var bp = FindOrCreatePanel<BackpackPanel>(BackpackPrefabPath, parent);
        var ep = FindOrCreatePanel<EnhancePanel>(EnhancePrefabPath, parent);

        // ---- 引用 ----
        Assign(bp, "backpack", backpack);
        Assign(bp, "warehouse", warehouse);
        Assign(ep, "source", backpack);
        Assign(ep, "progress", progress);

        // ---- Body 规范化 ----
        NormalizeBody(bp.transform);
        NormalizeBody(ep.transform);

        // ---- UIManager 注册表 ----
        RegisterPrefabs();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[FIX] 完成：背包/强化面板已实例化并接线；Body 已拉伸铺满；预制体已登记到 UIManager。");
    }

    // ---------------------------------------------------------------- Body

    /// <summary>
    /// 把 Body（可能是拖进来的 InventoryCanvas）规范化：
    /// 去掉嵌套 Canvas 相关组件（否则尺寸为 0、看不见），并拉伸铺满父节点。
    /// </summary>
    static void NormalizeBody(Transform panel)
    {
        var body = panel.Find("Body");
        if (body == null) body = FindNamed(panel, "InventoryCanvas");
        if (body == null) return;

        // 嵌套 Canvas 会导致 RectTransform 尺寸由根 Canvas 接管，这里必须去掉
        foreach (var canvas in body.GetComponentsInChildren<Canvas>(true))
        {
            if (canvas.gameObject != body.gameObject) continue;
            Object.DestroyImmediate(canvas);
        }

        foreach (var scaler in body.GetComponents<CanvasScaler>()) Object.DestroyImmediate(scaler);
        foreach (var raycaster in body.GetComponents<GraphicRaycaster>()) Object.DestroyImmediate(raycaster);

        var rect = (RectTransform)body;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.localPosition = Vector3.zero;

        if (body.name != "Body") body.name = "Body";

        Debug.Log($"[FIX] Body 已规范化：{panel.name}/Body");
    }

    // ---------------------------------------------------------------- 注册表

    static void RegisterPrefabs()
    {
        var manager = Object.FindObjectOfType<UIManager>(true);
        if (manager == null)
        {
            Debug.LogWarning("[FIX] 场景里没有 UIManager，跳过预制体登记");
            return;
        }

        var so = new SerializedObject(manager);
        var list = so.FindProperty("panelPrefabs");

        string[] paths = { CharacterPrefabPath, EquipmentPrefabPath, BackpackPrefabPath, EnhancePrefabPath };

        foreach (var path in paths)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) continue;

            var component = asset.GetComponent<UIPanel>();
            if (component == null) continue;

            bool exists = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == component) exists = true;
            }

            if (exists) continue;

            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = component;
            Debug.Log($"[FIX] UIManager 登记预制体：{asset.name}");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);
    }

    // ---------------------------------------------------------------- 工具

    static Inventory FindOrCreateInventory(string name, int capacity, ItemDatabase database, Transform parent)
    {
        var found = Object.FindObjectsOfType<Inventory>(true);
        foreach (var inventory in found)
        {
            if (inventory.name == name) return inventory;
        }

        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);

        var created = go.AddComponent<Inventory>();
        var so = new SerializedObject(created);
        so.FindProperty("slotCapacity").intValue = capacity;
        so.FindProperty("database").objectReferenceValue = database;
        so.ApplyModifiedPropertiesWithoutUndo();

        return created;
    }

    static T FindOrCreateComponent<T>(string name, Transform parent) where T : Component
    {
        var found = Object.FindObjectOfType<T>(true);
        if (found != null) return found;

        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);

        return go.AddComponent<T>();
    }

    static T FindOrCreatePanel<T>(string prefabPath, Transform parent) where T : UIPanel
    {
        var found = Object.FindObjectOfType<T>(true);
        if (found != null) return found;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[FIX] 找不到 {prefabPath}");
            return null;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Debug.Log($"[FIX] 已实例化 {instance.name}");

        return instance.GetComponent<T>();
    }

    static void Assign(Object target, string field, Object value)
    {
        if (target == null || value == null) return;

        var so = new SerializedObject(target);
        var prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning($"[FIX] {target.GetType().Name} 上没有字段 {field}");
            return;
        }

        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    static Transform FindNamed(Transform root, string name)
    {
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindNamed(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    /// <summary>
    /// 把强化面板的 Body 按当前代码布局烘进预制体。
    /// 之后运行时会走 BindExisting，改预制体能直接生效。
    /// </summary>
    [MenuItem("Tools/UI/烘焙强化面板 Body", false, 41)]
    public static void BakeEnhanceBody()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("烘焙", "请先退出 Play 模式", "好");
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnhancePrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[BAKE] 找不到 {EnhancePrefabPath}");
            return;
        }

        var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var panel = temp.GetComponent<EnhancePanel>();
        if (panel == null)
        {
            Debug.LogError("[BAKE] 预制体上没有 EnhancePanel 组件");
            Object.DestroyImmediate(temp);
            return;
        }

        panel.BuildForEditor();

        PrefabUtility.SaveAsPrefabAsset(temp, EnhancePrefabPath);
        Object.DestroyImmediate(temp);

        Debug.Log("[BAKE] 强化面板 Body 已烘进预制体；运行时将直接使用它，不再重建。");
    }
}
