using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成「仓库 + 背包」界面。
///
/// 布局参考游戏里的背包页：左侧仓库（分类页签 + 可上下滚动网格 + 删除），
/// 右侧背包（容量显示 + 网格 + 一键存放），中间用拖拽搬东西。
///
/// 菜单：Tools/UI/生成背包与仓库界面（当前场景，可撤销）
///       Tools/UI/移除背包与仓库界面
/// </summary>
public static class InventoryUISetupMenu
{
    const string CanvasName = "InventoryCanvas";
    const string RootName = "InventoryPanel";

    const string DataFolder = "Assets/Data/Items";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";
    const string SpriteFolder = "Assets/UI/Sprites";
    const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    const int BackpackCapacity = 40;
    const int WarehouseCapacity = 120;

    static readonly Vector2 WindowSize = new Vector2(1500f, 860f);

    [MenuItem("Tools/UI/生成背包与仓库界面", false, 22)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("背包", "Play 模式下改动不会保存，请先退出 Play。", "好");
            return;
        }

        var white = LoadSprite("ui_white");
        var ring = LoadSprite("ui_ring");
        var circle = LoadSprite("ui_circle");
        if (white == null)
        {
            Debug.LogError($"[BAG] 找不到 {SpriteFolder}/ui_white.png，先确认已导入");
            return;
        }

        var font = LoadFont();
        var database = EnsureDatabaseAndItems();

        var scene = SceneManager.GetActiveScene();
        var uiRoot = Object.FindObjectOfType<UIRoot>();

        RemoveExisting();

        // ---- 容器 ----
        var host = uiRoot != null ? uiRoot.transform : null;
        var backpack = CreateInventory("BackpackInventory", host, BackpackCapacity, database);
        var warehouse = CreateInventory("WarehouseInventory", host, WarehouseCapacity, database);

        // ---- Canvas ----
        var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "生成背包与仓库");
        if (host != null) canvasGo.transform.SetParent(host, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // ---- 遮罩底 ----
        var overlay = CreateRect("Overlay", canvasGo.transform);
        Stretch(overlay);
        var overlayImage = overlay.gameObject.AddComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.55f);
        overlayImage.raycastTarget = true;

        // ---- 窗口 ----
        var window = CreateRect(RootName, canvasGo.transform);
        window.anchorMin = new Vector2(0.5f, 0.5f);
        window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        window.sizeDelta = WindowSize;

        var windowBg = window.gameObject.AddComponent<Image>();
        windowBg.color = new Color(0.10f, 0.11f, 0.13f, 0.97f);
        windowBg.raycastTarget = true;

        // ---- 左：仓库 ----
        var leftBlock = CreateRect("WarehouseBlock", window);
        Place(leftBlock, new Vector2(24f, -24f), new Vector2(880f, 812f));

        var warehouseTitle = CreateText("Title", leftBlock, "武陵仓库", 30, TextAnchor.MiddleLeft, font, Color.white);
        Place((RectTransform)warehouseTitle.transform, new Vector2(12f, -10f), new Vector2(420f, 44f));

        // 分类页签（占位）
        var tabLabels = new[] { "全部", "材料", "武器" };
        var tabs = new Button[tabLabels.Length];
        var tabBgs = new Image[tabLabels.Length];

        for (int i = 0; i < tabLabels.Length; i++)
        {
            tabs[i] = CreateButton($"Tab_{i}", leftBlock, tabLabels[i], white, font,
                new Vector2(12f + i * 104f, -64f), new Vector2(96f, 42f), out var bg);
            tabBgs[i] = bg;
        }

        // 滚动区
        var scrollArea = CreateRect("WarehouseScroll", leftBlock);
        Place(scrollArea, new Vector2(12f, -120f), new Vector2(856f, 552f));

        var scrollBg = scrollArea.gameObject.AddComponent<Image>();
        scrollBg.color = new Color(0.06f, 0.07f, 0.09f, 0.9f);
        scrollBg.raycastTarget = true;

        var warehouseContent = BuildScroll(scrollArea, out _, 8, 92f);

        var warehouseGrid = scrollArea.gameObject.AddComponent<ItemGridView>();
        WireGridView(warehouseGrid, warehouse, warehouseContent, 0, white, ring, font, 92f);

        // 底部：删除
        var trashButton = CreateButton("TrashButton", leftBlock, "删除选中", white, font,
            new Vector2(12f, -692f), new Vector2(160f, 56f), out _);
        trashButton.GetComponent<Image>().color = new Color(0.62f, 0.22f, 0.24f, 0.95f);

        CreateText("Hint", leftBlock, "选中格子后点删除；删除后自动补位", 16, TextAnchor.MiddleLeft,
            font, new Color(0.7f, 0.72f, 0.76f));
        var hintRect = (RectTransform)leftBlock.Find("Hint");
        Place(hintRect, new Vector2(188f, -692f), new Vector2(600f, 56f));

        // ---- 右：背包 ----
        var rightBlock = CreateRect("BackpackBlock", window);
        Place(rightBlock, new Vector2(928f, -24f), new Vector2(548f, 812f));

        var backpackTitle = CreateText("Title", rightBlock, "背包", 30, TextAnchor.MiddleLeft, font, Color.white);
        Place((RectTransform)backpackTitle.transform, new Vector2(16f, -10f), new Vector2(260f, 44f));

        var closeButton = CreateButton("CloseButton", rightBlock, "×", white, font,
            new Vector2(486f, -8f), new Vector2(48f, 48f), out var closeBg);
        closeBg.color = new Color(0.30f, 0.31f, 0.35f, 0.9f);

        var capacityText = CreateText("Capacity", rightBlock, "0/40", 20, TextAnchor.MiddleLeft,
            font, new Color(0.78f, 0.80f, 0.85f));
        Place((RectTransform)capacityText.transform, new Vector2(16f, -62f), new Vector2(240f, 32f));

        var bagArea = CreateRect("BackpackGrid", rightBlock);
        Place(bagArea, new Vector2(16f, -100f), new Vector2(516f, 616f));

        var bagGridLayoutArea = bagArea.gameObject.AddComponent<RectMask2D>();
        bagGridLayoutArea.enabled = true;

        var backpackContent = BuildGrid(bagArea, 5, 80f, out _);
        var backpackGrid = bagArea.gameObject.AddComponent<ItemGridView>();
        WireGridView(backpackGrid, backpack, backpackContent, 5, white, ring, font, 80f);

        var storeAllButton = CreateButton("StoreAllButton", rightBlock, "一键存放", white, font,
            new Vector2(16f, -736f), new Vector2(220f, 56f), out var storeBg);
        storeBg.color = new Color(0.24f, 0.44f, 0.72f, 0.95f);

        // ---- 拖拽层 ----
        var dragLayer = CreateRect("DragLayer", canvasGo.transform);
        Stretch(dragLayer);

        var ghostGo = new GameObject("DragGhost", typeof(RectTransform), typeof(Image));
        ghostGo.transform.SetParent(dragLayer, false);

        var ghostRect = (RectTransform)ghostGo.transform;
        ghostRect.sizeDelta = new Vector2(72f, 72f);

        var ghost = ghostGo.GetComponent<Image>();
        ghost.sprite = white;
        ghost.raycastTarget = false;
        ghost.enabled = false;

        // ---- 窗口脚本 + 接线 ----
        var panel = window.gameObject.AddComponent<InventoryWindow>();

        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = "inventory";
        so.FindProperty("fullscreen").boolValue = true;
        so.FindProperty("startHidden").boolValue = true;

        so.FindProperty("warehouseView").objectReferenceValue = warehouseGrid;
        so.FindProperty("backpackView").objectReferenceValue = backpackGrid;
        so.FindProperty("capacityText").objectReferenceValue = capacityText;
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.FindProperty("trashButton").objectReferenceValue = trashButton;
        so.FindProperty("storeAllButton").objectReferenceValue = storeAllButton;
        so.FindProperty("dragLayer").objectReferenceValue = dragLayer;
        so.FindProperty("dragGhost").objectReferenceValue = ghost;

        var tabsProp = so.FindProperty("categoryTabs");
        tabsProp.arraySize = tabs.Length;
        for (int i = 0; i < tabs.Length; i++) tabsProp.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];

        var tabBgProp = so.FindProperty("categoryTabBackgrounds");
        tabBgProp.arraySize = tabBgs.Length;
        for (int i = 0; i < tabBgs.Length; i++) tabBgProp.GetArrayElementAtIndex(i).objectReferenceValue = tabBgs[i];

        so.ApplyModifiedPropertiesWithoutUndo();

        // 窗口默认关着（打开走 UIManager），但先放着方便调布局
        window.gameObject.SetActive(true);

        SeedBackpack(backpack, database);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = canvasGo;

        Debug.Log($"[BAG] 已生成 {CanvasName}/{RootName}：仓库 {WarehouseCapacity} 格、背包 {BackpackCapacity} 格。"
                  + "别忘保存场景；面板默认在打开状态，方便你调布局。");
    }

    [MenuItem("Tools/UI/移除背包与仓库界面", false, 23)]
    public static void Remove()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("背包", "Play 模式下不能改场景，请先退出 Play。", "好");
            return;
        }

        RemoveExisting();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[BAG] 已移除");
    }

    // ---------------------------------------------------------------- 构建

    static void RemoveExisting()
    {
        foreach (var name in new[] { CanvasName, "BackpackInventory", "WarehouseInventory" })
        {
            var go = GameObject.Find(name);
            while (go != null)
            {
                Object.DestroyImmediate(go);
                go = GameObject.Find(name);
            }
        }
    }

    /// <summary>建一个可上下滚动的区域，返回内容节点（带 GridLayoutGroup）。</summary>
    static RectTransform BuildScroll(RectTransform area, out ScrollRect scroll, int columns, float cellSize)
    {
        var viewport = CreateRect("Viewport", area);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = BuildGrid(viewport, columns, cellSize, out _);

        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        return content;
    }

    static RectTransform BuildGrid(RectTransform parent, int columns, float cellSize, out GridLayoutGroup layout)
    {
        var content = CreateRect("Content", parent);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 0f);

        layout = content.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(cellSize, cellSize);
        layout.spacing = new Vector2(6f, 6f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Mathf.Max(1, columns);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.padding = new RectOffset(4, 4, 4, 4);

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return content;
    }

    static void WireGridView(ItemGridView view, Inventory inventory, RectTransform content, int maxSlots,
        Sprite fallback, Sprite ring, Font font, float cellSize)
    {
        var so = new SerializedObject(view);
        so.FindProperty("inventory").objectReferenceValue = inventory;
        so.FindProperty("content").objectReferenceValue = content;
        so.FindProperty("maxSlots").intValue = maxSlots;
        so.FindProperty("fallbackSprite").objectReferenceValue = fallback;
        so.FindProperty("ringSprite").objectReferenceValue = ring;
        so.FindProperty("font").objectReferenceValue = font;
        so.FindProperty("slotSize").vector2Value = new Vector2(cellSize, cellSize);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- 资产

    static ItemDatabase EnsureDatabaseAndItems()
    {
        EnsureFolder("Assets/Data");
        EnsureFolder(DataFolder);

        var specs = new[]
        {
            ("item_ore", "铁矿石", ItemData.Category.Material, 1, 999),
            ("item_crystal", "水晶块", ItemData.Category.Material, 2, 999),
            ("item_crimson", "绯红玛瑙", ItemData.Category.Material, 3, 999),
            ("item_resin", "树脂", ItemData.Category.Material, 4, 999),
            ("item_sakura", "绯樱绣球", ItemData.Category.Material, 3, 999),
            ("item_sword", "试作斩岩", ItemData.Category.Weapon, 5, 1),
        };

        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
        bool createdDb = false;

        if (database == null)
        {
            database = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(database, DatabasePath);
            createdDb = true;
        }

        var list = new System.Collections.Generic.List<ItemData>();

        foreach (var (id, name, category, rarity, stack) in specs)
        {
            string path = $"{DataFolder}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);

            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, path);

                var iso = new SerializedObject(item);
                iso.FindProperty("itemId").stringValue = id;
                iso.FindProperty("displayName").stringValue = name;
                iso.FindProperty("category").enumValueIndex = (int)category;
                iso.FindProperty("rarity").intValue = rarity;
                iso.FindProperty("maxStack").intValue = stack;
                iso.ApplyModifiedPropertiesWithoutUndo();
            }

            list.Add(item);
        }

        if (createdDb)
        {
            var dso = new SerializedObject(database);
            var items = dso.FindProperty("items");
            items.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) items.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            dso.ApplyModifiedPropertiesWithoutUndo();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return database;
    }

    /// <summary>塞点样例进背包，打开面板就能看到东西（仓库空着，方便试拖拽）。</summary>
    static void SeedBackpack(Inventory backpack, ItemDatabase database)
    {
        if (backpack == null || database == null) return;
        if (backpack.SlotCount > 0) return;

        int[] counts = { 348, 578, 633, 1485, 27700, 1 };

        for (int i = 0; i < counts.Length; i++)
        {
            var item = database.All[i];
            if (item != null) backpack.Add(item, counts[i]);
        }
    }

    // ---------------------------------------------------------------- 基础件

    static Inventory CreateInventory(string name, Transform parent, int capacity, ItemDatabase database)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);

        var inventory = go.AddComponent<Inventory>();
        var so = new SerializedObject(inventory);
        so.FindProperty("slotCapacity").intValue = capacity;
        so.FindProperty("database").objectReferenceValue = database;
        so.ApplyModifiedPropertiesWithoutUndo();

        return inventory;
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Text CreateText(string name, Transform parent, string content, int size, TextAnchor anchor,
        Font font, Color color)
    {
        var rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    static Button CreateButton(string name, Transform parent, string label, Sprite background, Font font,
        Vector2 position, Vector2 size, out Image backgroundImage)
    {
        var rect = CreateRect(name, parent);
        Place(rect, position, size);

        backgroundImage = rect.gameObject.AddComponent<Image>();
        backgroundImage.sprite = background;
        backgroundImage.color = new Color(0.24f, 0.25f, 0.29f, 0.95f);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = backgroundImage;

        var text = CreateText("Label", rect, label, 20, TextAnchor.MiddleCenter, font, Color.white);
        Stretch((RectTransform)text.transform);

        return button;
    }

    static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/{name}.png");
    }

    static Font LoadFont()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font != null) return font;

        Debug.LogWarning($"[BAG] 没找到 {FontPath}，中文可能显示成方块");

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
