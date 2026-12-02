using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 放置测试用的宝箱 / 采集物 / 机关。
///
/// 宝箱、采集物会用 Assets/Perfab 下的正式模型；机关暂时仍用占位方块。
/// 模型缩放不对时，直接改生成出来的 LockedVisual/UnlockedVisual 子物体。
///
/// 菜单：Tools/世界/放置测试交互物 → 宝箱 / 采集物 / 机关
/// </summary>
public static class WorldInteractableSetupMenu
{
    const string ChestModelPath = "Assets/Perfab/宝箱/原神宝箱(华丽).fbx";
    const string GatherModelPath = "Assets/Perfab/采集/甜甜花.fbx";

    /// <summary>模型原始尺寸可能差很多，先给个起点，按需再调。</summary>
    const float ChestScale = 1f;
    const float GatherScale = 3f;
    const float GatherOffsetY = 0f;

    [MenuItem("Tools/世界/放置测试交互物/宝箱", false, 110)]
    public static void CreateChest() => Create("Chest", typeof(LootChest), "Visual", null,
        new Color(0.85f, 0.65f, 0.2f), ChestModelPath, ChestScale, 0f);

    [MenuItem("Tools/世界/放置测试交互物/采集物", false, 111)]
    public static void CreateGather() => Create("GatherNode", typeof(GatherNode), "Visual", null,
        new Color(0.35f, 0.75f, 0.4f), GatherModelPath, GatherScale, GatherOffsetY);

    [MenuItem("Tools/世界/放置测试交互物/机关", false, 112)]
    public static void CreateMechanism() => Create("Mechanism", typeof(Mechanism), "IdleVisual", "ActivatedVisual",
        new Color(0.4f, 0.6f, 0.9f), null, 1f, 0f);

    [MenuItem("Tools/世界/放置测试交互物/农场地块", false, 113)]
    public static void CreateFarmPlot()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("农场", "请先退出 Play 模式", "好");
            return;
        }

        int index = 1;
        while (GameObject.Find($"FarmPlot_{index:00}") != null) index++;

        var root = new GameObject($"FarmPlot_{index:00}");
        Undo.RegisterCreatedObjectUndo(root, "放置农场地块");

        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(1.4f, 3f, 1.4f);
        trigger.center = new Vector3(0f, 1.5f, 0f);

        // 土色正方形地块：Cube 缩放 Y = 0.1
        var soil = GameObject.CreatePrimitive(PrimitiveType.Cube);
        soil.name = "Soil";
        soil.transform.SetParent(root.transform, false);
        soil.transform.localScale = new Vector3(1f, 0.1f, 1f);
        soil.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        var soilCollider = soil.GetComponent<Collider>();
        if (soilCollider != null) Object.DestroyImmediate(soilCollider);

        var renderer = soil.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial.color = new Color(0.42f, 0.29f, 0.18f);

        var plot = root.AddComponent<FarmPlot>();

        var flower = AssetDatabase.LoadAssetAtPath<GameObject>(GatherModelPath);
        if (flower != null)
        {
            var so = new SerializedObject(plot);
            so.FindProperty("flowerPrefab").objectReferenceValue = flower;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning($"[WORLD] 没找到甜甜花模型 {GatherModelPath}，记得手动拖到 FarmPlot 上");
        }

        // 种子与收获物品也一起接好
        var plotSo = new SerializedObject(plot);

        var flowerItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/mat_011.asset");
        var seedItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/mat_012.asset");

        plotSo.FindProperty("seedItem").objectReferenceValue = seedItem;
        plotSo.FindProperty("harvestItem").objectReferenceValue = flowerItem;
        plotSo.ApplyModifiedPropertiesWithoutUndo();

        if (seedItem == null) Debug.LogWarning("[WORLD] 没找到 mat_012，先跑 Tools/素材/导入甜甜花与种子");

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log($"[WORLD] 已放置 {root.name}（FarmPlot，1×0.1×1 土色地块）。改生长时间/收获金币在组件面板上。");
    }

    static void Create(string baseName, System.Type componentType, string idleChild, string activeChild,
        Color color, string modelPath, float modelScale, float offsetY)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("交互物", "请先退出 Play 模式", "好");
            return;
        }

        int index = 1;
        while (GameObject.Find($"{baseName}_{index:00}") != null) index++;

        var root = new GameObject($"{baseName}_{index:00}");
        Undo.RegisterCreatedObjectUndo(root, "放置交互物");

        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(2.5f, 2.5f, 2.5f);
        box.center = new Vector3(0f, 1f, 0f);

        var component = root.AddComponent(componentType);

        // 物品引用直接接好（不再依赖写死的 id）
        var flowerItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/mat_011.asset");
        var seedItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/mat_012.asset");

        if (component is GatherNode gather)
        {
            var so = new SerializedObject(gather);
            so.FindProperty("item").objectReferenceValue = flowerItem;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var idle = new GameObject(idleChild);
        idle.transform.SetParent(root.transform, false);

        GameObject active = null;

        if (!string.IsNullOrEmpty(activeChild))
        {
            active = new GameObject(activeChild);
            active.transform.SetParent(root.transform, false);
            active.SetActive(false);
        }

        var model = string.IsNullOrEmpty(modelPath)
            ? null
            : AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

        if (model == null)
        {
            AddPlaceholder(idle.transform, color);
            if (active != null) AddPlaceholder(active.transform, new Color(0.5f, 0.5f, 0.52f));

            if (!string.IsNullOrEmpty(modelPath)) Debug.LogWarning($"[WORLD] 找不到模型 {modelPath}，改用占位方块");
        }
        else
        {
            PlaceModel(model, idle.transform, modelScale, offsetY);
            if (active != null) PlaceModel(model, active.transform, modelScale, offsetY);

            var bounds = Measure(model, modelScale);
            Debug.Log($"[WORLD] 使用模型 {model.name}，当前缩放 {modelScale}（包围盒约 {bounds.x:0.0}×{bounds.y:0.0}×{bounds.z:0.0} 米）。"
                      + "大小不合适直接改 {idleChild} 下的子物体缩放。");
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log($"[WORLD] 已放置 {root.name}（{componentType.Name}）。");
    }

    /// <summary>把模型实例放进去，并关掉它自带的碰撞体（避免挡路/抢触发）。</summary>
    static void PlaceModel(GameObject model, Transform parent, float scale, float offsetY)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);

        instance.transform.localPosition = new Vector3(0f, offsetY, 0f);
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one * scale;

        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
    }

    static Vector3 Measure(GameObject model, float scale)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0) return Vector3.zero;

        var bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        return bounds.size * scale;
    }

    static void AddPlaceholder(Transform parent, Color color)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Placeholder";
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        cube.transform.localScale = new Vector3(1f, 1.2f, 1f);

        var collider = cube.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        var renderer = cube.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial.color = color;
    }
}
