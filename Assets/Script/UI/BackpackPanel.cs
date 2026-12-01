using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 背包面板（id = backpack）：左边仓库、右边背包，支持拖拽搬运、删除选中、一键存放。
/// 由 CharacterPanel 的 Side2 打开，用法与 EquipmentPanel 一致。
/// </summary>
public sealed class BackpackPanel : UIPanel, IItemGridHost
{
    [SerializeField] private Sprite whiteSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Font font;

    [SerializeField] private Inventory backpack;
    [SerializeField] private Inventory warehouse;

    [SerializeField, Tooltip("金币显示；留空会自动在场景里找")]
    private PlayerWallet wallet;

    [SerializeField, Tooltip("装备栏；留空会自动在场景里找")]
    private PlayerEquipment equipment;

    private GameObject _popup;

    private ItemGridView _warehouseGrid;
    private ItemGridView _backpackGrid;
    private Text _capacityText;
    private Text _goldText;
    private Image _dragGhost;
    private RectTransform _dragLayer;

    private ItemGridView _selectedView;
    private int _selectedIndex = -1;

    private ItemGridView _dragSource;
    private int _dragIndex = -1;

    protected override void Awake()
    {
        base.Awake();

        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);

        // 预制体里已经烘好层级就直接绑引用，否则现搭（兼容旧场景）
        if (transform.Find("Body") != null) BindExisting();
        else Build();

        BindTabs();
        ResolveSceneData();

        // 预制体里 BackpackGrid 的 maxSlots 被存成了 5，这里按容量强制改回
        if (_backpackGrid != null && backpack != null) _backpackGrid.SetMaxSlots(backpack.SlotCapacity);

        BindWarehouseTabs();

        if (_backpackGrid != null) EnsureScroll(_backpackGrid);

        if (wallet == null) wallet = FindObjectOfType<PlayerWallet>(true);
        if (wallet != null) wallet.Changed += OnGoldChanged;

        if (equipment == null) equipment = FindObjectOfType<PlayerEquipment>(true);
        ApplyEquipmentToGrids();

        RefreshGold();
        LogBinding();
    }

    /// <summary>
    /// 面板可能是 UIManager 兜底实例化出来的，序列化引用指向预制体里的对象而非场景真实那份。
    /// 这里按名字重新认领场景里的库存，避免"仓库明明有 82 件、面板却显示 0"。
    /// </summary>
    private void ResolveSceneData()
    {
        if (warehouse == null || warehouse.SlotCount == 0)
        {
            var scene = FindSceneInventory("WarehouseInventory");
            if (scene != null && scene != warehouse)
            {
                warehouse = scene;
                if (_warehouseGrid != null) _warehouseGrid.SetInventory(warehouse);
            }
        }

        if (backpack == null || backpack.SlotCount == 0)
        {
            var scene = FindSceneInventory("BackpackInventory");
            if (scene != null && scene != backpack)
            {
                backpack = scene;
                if (_backpackGrid != null) _backpackGrid.SetInventory(backpack);
            }
        }

        RefreshCapacity();
    }

    /// <summary>
    /// 背包只露出一排（5 格）是因为 content 没有撑高、又被 RectMask2D 裁掉。
    /// 这里补齐：content 顶对齐 + ContentSizeFitter，区域加纵向 ScrollRect。
    /// </summary>
    private static void EnsureScroll(ItemGridView grid)
    {
        var area = grid.transform as RectTransform;
        if (area == null) return;

        var content = grid.ContentRoot;
        if (content == null) return;

        // 1) content 必须顶对齐，否则 ScrollRect 算不出滚动范围
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;

        // 2) 网格高度由布局算出来，必须有 Fitter，否则高度是 0
        if (content.GetComponent<GridLayoutGroup>() == null)
        {
            var layout = content.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(84f, 84f);
            layout.spacing = new Vector2(6f, 6f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6;
            layout.padding = new RectOffset(4, 4, 4, 4);
        }

        var fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 3) 区域没有滚动就补一个
        var scroll = area.GetComponent<ScrollRect>();
        if (scroll == null)
        {
            scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
        }

        scroll.viewport = area;
        scroll.content = content;

        // 4) 确保有裁剪（没有也会露到面板外）
        if (area.GetComponent<RectMask2D>() == null) area.gameObject.AddComponent<RectMask2D>();

        Debug.Log($"[BAG] 已修正 {area.name} 的滚动与撑高");
    }

    private static Inventory FindSceneInventory(string name)
    {
        foreach (var inventory in FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == name) return inventory;
        }

        return null;
    }

    private void OnGoldChanged(int _)
    {
        RefreshGold();
    }

    private void RefreshGold()
    {
        if (_goldText == null) return;

        _goldText.text = wallet != null ? $"金币 {wallet.Gold}" : "金币 -";
    }

    /// <summary>界面上没有金币文本就现建一个，挂在容量下面。</summary>
    private void EnsureGoldText()
    {
        if (_goldText != null) return;

        Transform parent = _capacityText != null ? _capacityText.transform.parent : transform;
        if (parent == null) return;

        var go = new GameObject("Gold", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(240f, 30f);

        if (_capacityText != null)
        {
            var capRect = (RectTransform)_capacityText.transform;
            rect.anchoredPosition = capRect.anchoredPosition + new Vector2(0f, -34f);
        }
        else
        {
            rect.anchoredPosition = new Vector2(16f, -120f);
        }

        var text = go.GetComponent<Text>();
        text.font = _capacityText != null ? _capacityText.font : font;
        text.fontSize = 20;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = new Color(0.35f, 0.36f, 0.38f);

        _goldText = text;
    }

    /// <summary>绑定结果自检：仓库看不到东西时，先看这几行。</summary>
    private void LogBinding()
    {
        var all = FindObjectsOfType<Inventory>(true);
        string list = string.Empty;
        foreach (var inventory in all)
        {
            list += $"{inventory.name}({inventory.SlotCount}) ";
        }

        Debug.Log($"[BAG] 仓库网格={(_warehouseGrid != null ? _warehouseGrid.name : "未找到")}"
                  + $"，仓库库存={(warehouse != null ? $"{warehouse.name}({warehouse.SlotCount})" : "未赋值")}"
                  + $"，背包库存={(backpack != null ? $"{backpack.name}({backpack.SlotCount})" : "未赋值")}"
                  + $"，金币={(wallet != null ? wallet.Gold.ToString() : "无钱包")}"
                  + $"，场景内所有库存=[{list}]", this);
    }

    /// <summary>侧边四个页签 + 关闭：按名字找按钮，找不到会报错。</summary>
    private void BindTabs()
    {
        UiFactory.BindButton(transform, "Close", Close);
        UiFactory.BindButton(transform, "Side1", () => UIManager.Open<CharacterPanel>());
        UiFactory.BindButton(transform, "Side2", () => UIManager.Open<BackpackPanel>());
        UiFactory.BindButton(transform, "Side3", () => UIManager.Open<EquipmentPanel>());
        UiFactory.BindButton(transform, "Side4", () => UIManager.Open<EnhancePanel>());
    }

    /// <summary>供生成器在编辑器里搭层级用。</summary>
    public void BuildForEditor()
    {
        var old = transform.Find("Body");
        if (old != null) DestroyImmediate(old.gameObject);

        Build();
    }

    /// <summary>
    /// 从已烘好的层级里找回引用（不重建）。
    /// 兼容两套命名：我这版叫 Warehouse/Backpack，场景里的旧界面叫 WarehouseBlock/BackpackBlock。
    /// 找到网格后把库存重新指向本面板的 backpack / warehouse。
    /// </summary>
    private void BindExisting()
    {
        var body = transform.Find("Body");
        if (body == null) body = transform;   // 直接复用整个 InventoryCanvas 时

        _dragLayer = body as RectTransform;

        _warehouseGrid = FindGrid(body, "Warehouse", "WarehouseBlock", "WarehouseScroll");
        _backpackGrid = FindGrid(body, "Backpack", "BackpackBlock", "BackpackGrid");

        if (_warehouseGrid != null) _warehouseGrid.SetInventory(warehouse);
        if (_backpackGrid != null) _backpackGrid.SetInventory(backpack);

        _capacityText = FindText(body, "Capacity");
        _goldText = FindText(body, "Icon");
        _dragGhost = FindImage(body, "DragGhost");

        var trash = FindButton(body, "Trash", "TrashButton");
        if (trash != null) trash.onClick.AddListener(DeleteSelected);

        var store = FindButton(body, "StoreAll", "StoreAllButton");
        if (store != null) store.onClick.AddListener(StoreAll);

        // Overlay 是全屏底图，会把 Side1~4 的点击全吃掉；只保留视觉、关掉射线
        var overlay = FindDeep(body, "Overlay");
        if (overlay != null)
        {
            var overlayImage = overlay.GetComponent<UnityEngine.UI.Image>();
            if (overlayImage != null) overlayImage.raycastTarget = false;
        }
        var close = FindButton(body, "Close", "CloseButton");
        if (close != null) close.onClick.AddListener(Close);
    }

    private static ItemGridView FindGrid(Transform root, params string[] names)
    {
        foreach (var name in names)
        {
            var node = FindDeep(root, name);
            if (node == null) continue;

            var grid = node.GetComponent<ItemGridView>();
            if (grid == null) grid = node.GetComponentInChildren<ItemGridView>(true);
            if (grid != null) return grid;
        }

        return null;
    }

    private static Text FindText(Transform root, string name)
    {
        var node = FindDeep(root, name);
        return node != null ? node.GetComponent<Text>() : null;
    }

    private static Image FindImage(Transform root, string name)
    {
        var node = FindDeep(root, name);
        return node != null ? node.GetComponent<Image>() : null;
    }

    private static Button FindButton(Transform root, params string[] names)
    {
        foreach (var name in names)
        {
            var node = FindDeep(root, name);
            if (node == null) continue;

            var button = node.GetComponent<Button>();
            if (button != null) return button;
        }

        return null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    protected override void OnOpened()
    {
        _warehouseGrid?.Setup(this);
        _backpackGrid?.Setup(this);
        RefreshCapacity();
    }

    private void Build()
    {
        var body = UiFactory.Rect("Body", transform);
        body.anchorMin = new Vector2(0.5f, 0.5f);
        body.anchorMax = new Vector2(0.5f, 0.5f);
        body.sizeDelta = new Vector2(1500f, 860f);

        var bg = body.gameObject.AddComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = UiFactory.Background;

        var title = UiFactory.Text("Title", body, "背包", 34, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)title.transform, 28f, -18f, 300f, 52f);

        var close = UiFactory.Button("Close", body, "×", 40, new Vector2(1428f, -18f), new Vector2(44f, 44f), whiteSprite, font, out _);
        close.onClick.AddListener(Close);

        // 仓库
        UiFactory.Panel("WarehousePanel", body, 0f, 0f, 0f, 0f, whiteSprite, Color.clear);

        var left = UiFactory.Panel("Warehouse", body, 24f, -88f, 860f, 740f, whiteSprite, UiFactory.PanelColor);

        var wTitle = UiFactory.Text("Title", left.transform, "仓库", 22, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)wTitle.transform, 16f, -10f, 200f, 36f);

        _warehouseGrid = UiFactory.GridScroll("Grid", left.transform, UiFactory.Place(UiFactory.Rect("Slot", left.transform), 16f, -52f, 828f, 664f),
            warehouse, 8, 92f, whiteSprite, ringSprite, font);

        // 背包
        var right = UiFactory.Panel("Backpack", body, 904f, -88f, 572f, 740f, whiteSprite, UiFactory.PanelColor);

        var bTitle = UiFactory.Text("Title", right.transform, "背包", 22, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)bTitle.transform, 16f, -10f, 200f, 36f);

        _capacityText = UiFactory.Text("Capacity", right.transform, "0/40", 20, TextAnchor.MiddleRight, font, UiFactory.Sub);
        UiFactory.Place((RectTransform)_capacityText.transform, 300f, -10f, 240f, 36f);

        _backpackGrid = UiFactory.GridFixed("Grid", right.transform, UiFactory.Place(UiFactory.Rect("Slot", right.transform), 16f, -52f, 540f, 600f),
            backpack, 6, 84f, whiteSprite, ringSprite, font);

        var trash = UiFactory.Button("Trash", right.transform, "删除选中", 20, new Vector2(16f, -664f), new Vector2(180f, 56f),
            whiteSprite, font, out var trashBg);
        trashBg.color = new Color(0.62f, 0.22f, 0.24f, 0.95f);
        trash.onClick.AddListener(DeleteSelected);

        var storeAll = UiFactory.Button("StoreAll", right.transform, "一键存放", 20, new Vector2(212f, -664f), new Vector2(200f, 56f),
            whiteSprite, font, out var storeBg);
        storeBg.color = new Color(0.24f, 0.44f, 0.72f, 0.95f);
        storeAll.onClick.AddListener(StoreAll);

        // 拖拽层
        _dragLayer = body;

        var ghost = UiFactory.Rect("DragGhost", body);
        ghost.sizeDelta = new Vector2(72f, 72f);

        _dragGhost = ghost.gameObject.AddComponent<Image>();
        _dragGhost.sprite = whiteSprite;
        _dragGhost.raycastTarget = false;
        _dragGhost.enabled = false;
    }

    // ---------------------------------------------------------------- IItemGridHost

    public void ClickSlot(ItemGridView view, int index)
    {
        ClosePopup();

        if (view == null || view.Inventory == null)
        {
            ClearSelection();
            return;
        }

        // 过滤后格子索引 ≠ 库存索引，统一换算
        int inv = view.InventoryIndexAt(index);
        if (inv < 0 || view.Inventory.GetStack(inv) == null)
        {
            ClearSelection();
            return;
        }

        if (_selectedView != null) _selectedView.SetSelected(-1);

        _selectedView = view;
        _selectedIndex = inv;
        view.SetSelected(index);
    }

    public void BeginDrag(ItemGridView view, int index, PointerEventData eventData)
    {
        if (view == null || view.Inventory == null) return;

        int inv = view.InventoryIndexAt(index);
        if (inv < 0 || view.Inventory.GetStack(inv) == null) return;

        _dragSource = view;
        _dragIndex = inv;

        ClickSlot(view, index);

        if (_dragGhost == null) return;

        var data = view.Inventory.GetItemData(inv);
        _dragGhost.sprite = data != null && data.Icon != null ? data.Icon : view.FallbackSprite;
        _dragGhost.color = Color.white;
        _dragGhost.enabled = true;
        _dragGhost.transform.SetAsLastSibling();

        DragTo(eventData);
    }

    public void DragTo(PointerEventData eventData)
    {
        if (_dragGhost == null || _dragLayer == null || !_dragGhost.enabled) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dragLayer, eventData.position, eventData.pressEventCamera, out var local))
        {
            _dragGhost.rectTransform.anchoredPosition = local;
        }
    }

    public void EndDrag()
    {
        CancelDrag();
    }

    public void DropOn(ItemGridView view, int index)
    {
        if (_dragSource == null || view == null || view.Inventory == null)
        {
            CancelDrag();
            return;
        }

        var source = _dragSource;
        int from = _dragIndex;
        int target = view.InventoryIndexAt(index);

        CancelDrag();
        ClearSelection();

        if (!(view == source && target == from)) source.Inventory.MoveTo(view.Inventory, from);

        RefreshCapacity();
    }

    // ---------------------------------------------------------------- 按钮

    public void DeleteSelected()
    {
        if (_selectedView == null || _selectedIndex < 0) return;

        var inventory = _selectedView.Inventory;
        int index = _selectedIndex;

        ClearSelection();

        if (inventory != null) inventory.RemoveAt(index);

        RefreshCapacity();
    }

    public void StoreAll()
    {
        if (backpack == null || warehouse == null) return;

        ClearSelection();

        for (int i = backpack.Stacks.Count - 1; i >= 0; i--)
        {
            if (backpack.MoveTo(warehouse, i)) continue;
            if (warehouse.FreeSlots <= 0) break;
        }

        RefreshCapacity();
    }

    private void ApplyEquipmentToGrids()
    {
        if (equipment == null) return;

        if (_backpackGrid != null) _backpackGrid.SetEquipment(equipment);
        if (_warehouseGrid != null) _warehouseGrid.SetEquipment(equipment);
    }

    // ---------------------------------------------------------------- 仓库分类页签

    private readonly Button[] _warehouseTabs = new Button[4];
    private readonly Text[] _warehouseTabLabels = new Text[4];

    /// <summary>Tab_0 全部 / Tab_1 材料 / Tab_2 武器 / Tab_3 装备。</summary>
    private void BindWarehouseTabs()
    {
        for (int i = 0; i < 4; i++)
        {
            var node = FindDeep(transform, $"Tab_{i}");
            if (node == null) continue;

            _warehouseTabs[i] = node.GetComponent<Button>();
            _warehouseTabLabels[i] = node.GetComponentInChildren<Text>(true);

            int index = i;
            if (_warehouseTabs[i] != null) _warehouseTabs[i].onClick.AddListener(() => SelectWarehouseTab(index));
        }

        SelectWarehouseTab(0);
    }

    private void SelectWarehouseTab(int index)
    {
        // 只过滤仓库，背包永远显示全部
        if (_warehouseGrid != null)
        {
            switch (index)
            {
                case 1: _warehouseGrid.SetFilter(ItemData.Category.Material); break;
                case 2: _warehouseGrid.SetFilter(ItemData.Category.Weapon); break;
                case 3: _warehouseGrid.SetFilter(ItemData.Category.Equipment); break;
                default: _warehouseGrid.SetFilter(null); break;
            }
        }

        for (int i = 0; i < _warehouseTabs.Length; i++)
        {
            if (_warehouseTabs[i] == null) continue;

            var bg = _warehouseTabs[i].targetGraphic as Image;
            if (bg != null)
            {
                bg.color = i == index
                    ? new Color(0.95f, 0.82f, 0.05f, 0.95f)
                    : new Color(0.36f, 0.36f, 0.38f, 0.95f);
            }
        }

        ClearSelection();
    }

    // ---------------------------------------------------------------- 右键菜单

    /// <summary>右键弹出「装备 / 卸下」小菜单，位置跟鼠标。</summary>
    public void RightClickSlot(ItemGridView view, int slotIndex, PointerEventData eventData)
    {
        ClosePopup();

        if (view == null || view.Inventory == null)
        {
            Debug.LogWarning("[BAG] 右键：格子或库存为空", this);
            return;
        }

        int index = view.InventoryIndexAt(slotIndex);
        var item = view.Inventory.GetItemData(index);
        if (item == null)
        {
            Debug.LogWarning($"[BAG] 右键：格子 {slotIndex} → 库存 {index} 没有物品数据（ItemDatabase 里查不到）", this);
            return;
        }

        if (equipment == null) equipment = FindObjectOfType<PlayerEquipment>(true);

        bool equipped = equipment != null && equipment.IsEquipped(item.ItemId);
        bool canEquip = equipment != null && equipment.CanEquip(item, out _);

        Debug.Log($"[BAG] 右键：物品={item.DisplayName}({item.ItemCategory}/{item.EquipSlotKind}) "
                  + $"装备栏={(equipment != null ? equipment.name : "未找到")} canEquip={canEquip} equipped={equipped}", this);

        _popup = new GameObject("ItemPopup", typeof(RectTransform), typeof(Image));
        _popup.transform.SetParent(transform, false);

        var rect = (RectTransform)_popup.transform;
        // 用中心锚点：ScreenPointToLocalPointInRectangle 得到的是相对中心的坐标
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 0f);
        rect.sizeDelta = new Vector2(200f, equipped ? 112f : 64f);

        rect.SetAsLastSibling();

        var bg = _popup.GetComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = new Color(0.97f, 0.97f, 0.97f, 0.98f);

        // 屏幕坐标 → 面板本地坐标
        var canvas = GetComponentInParent<Canvas>();
        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, eventData.position, camera, out var local))
        {
            rect.anchoredPosition = local;
        }

        float y = -6f;

        if (equipped)
        {
            AddPopupButton("卸下", new Vector2(6f, y), () =>
            {
                equipment.Unequip(item.ItemId);
                AfterEquipChanged();
            });
            y -= 50f;
        }
        else
        {
            if (canEquip)
            {
                AddPopupButton("装备", new Vector2(6f, y), () =>
                {
                    equipment.Equip(item);
                    AfterEquipChanged();
                });
            }
            else
            {
                var disabled = AddPopupButton("不可装备", new Vector2(6f, y), null);
                disabled.interactable = false;
                disabled.targetGraphic.color = new Color(0.72f, 0.72f, 0.74f, 0.9f);
            }

            y -= 50f;
        }

        AddPopupButton("取消", new Vector2(6f, y), ClosePopup);
    }

    private Button AddPopupButton(string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var button = UiFactory.Button("Btn_" + label, _popup.transform, label, 20,
            position, new Vector2(188f, 44f), whiteSprite, font, out var bg);

        bg.color = UiFactory.ButtonColor;
        if (action != null) button.onClick.AddListener(action);

        return button;
    }

    private void AfterEquipChanged()
    {
        ClosePopup();
        ApplyEquipmentToGrids();

        if (_backpackGrid != null) _backpackGrid.Refresh();
        if (_warehouseGrid != null) _warehouseGrid.Refresh();
    }

    public void ClosePopup()
    {
        if (_popup != null) Destroy(_popup);
        _popup = null;
    }

    private void ClearSelection()
    {
        if (_selectedView != null) _selectedView.SetSelected(-1);

        _selectedView = null;
        _selectedIndex = -1;
    }

    private void CancelDrag()
    {
        _dragSource = null;
        _dragIndex = -1;

        if (_dragGhost != null) _dragGhost.enabled = false;
    }

    private void RefreshCapacity()
    {
        if (_capacityText == null || backpack == null) return;

        _capacityText.text = $"{backpack.SlotCount}/{backpack.SlotCapacity}";
    }
}
