using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 角色主界面：右侧四个页签（角色 / 强化 / 装备 / 背包），白底风格与旧面板保持一致。
///
/// 界面在运行时按统一配色构建，不依赖美术资源：
///   底图 0.97 近白、正文 0.1 近黑、次级 0.78 灰、按钮 0.36 灰、强调 0.95/0.82/0.05 黄
///
/// 交互全部走事件：页签是 Button.onClick，格子是 EventSystem 回调 + Inventory.Changed，
/// 没有任何 Update 轮询。
/// </summary>
public sealed class CharacterHub : UIPanel, IItemGridHost
{
    [Header("资源")]
    [SerializeField] private Sprite whiteSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Font font;

    [Header("数据")]
    [SerializeField] private ItemDatabase database;
    [SerializeField] private PlayerWallet wallet;
    [SerializeField] private WeaponProgress progress;
    [SerializeField] private Inventory backpack;
    [SerializeField] private Inventory warehouse;
    [SerializeField] private Inventory weaponStorage;

    static readonly string[] TabTitles = { "角色", "强化", "装备", "背包" };
    static readonly string[] SlotNames = { "护甲", "配件·一", "配件·二", "护手", "战术物品" };

    static readonly Color ColBackground = new Color(0.97f, 0.97f, 0.97f, 0.97f);
    static readonly Color ColInk = new Color(0.10f, 0.10f, 0.11f, 1f);
    static readonly Color ColSub = new Color(0.45f, 0.46f, 0.48f, 1f);
    static readonly Color ColButton = new Color(0.36f, 0.36f, 0.38f, 1f);
    static readonly Color ColPanel = new Color(0.90f, 0.90f, 0.91f, 1f);
    static readonly Color ColAccent = new Color(0.95f, 0.82f, 0.05f, 1f);

    const float WindowWidth = 1500f;
    const float WindowHeight = 860f;

    private GameObject _body;
    private Text _title;
    private readonly GameObject[] _pages = new GameObject[4];
    private readonly Image[] _tabBgs = new Image[4];
    private int _page = -1;

    // 角色页
    private Text _characterText;

    // 强化页
    private ItemGridView _weaponGrid;
    private Text _weaponName;
    private Text _weaponStat;
    private Text _weaponDesc;
    private Text _weaponLevel;
    private Text _weaponCost;
    private Button _enhanceButton;
    private int _selectedWeapon = -1;

    // 装备页
    private Text _equipDetail;

    // 背包页
    private ItemGridView _warehouseGrid;
    private ItemGridView _backpackGrid;
    private Text _capacityText;
    private Image _dragGhost;
    private RectTransform _dragLayer;
    private ItemGridView _dragSource;
    private int _dragIndex = -1;

    protected override void Awake()
    {
        base.Awake();

        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);

        // 预制体里可能已经存了层级，先清掉再重建，避免叠两份
        Rebuild();
        SelectPage(0);

        // 面板开局就激活时必须登记为"打开中"，否则 CursorManager 认为没有面板打开、光标一直锁着，
        // 表现就是"按钮点不动"。
        if (gameObject.activeInHierarchy && UIManager.Instance != null)
        {
            UIManager.Instance.Open(PanelId);
        }
    }

    protected override void OnOpened()
    {
        RefreshAll();
    }

    // ---------------------------------------------------------------- 构建

    /// <summary>
    /// 清掉旧的内容节点后重建。生成器在编辑器里调用它把层级搭出来存进预制体；
    /// 运行时也会走一次，保证引用都是活的。
    /// </summary>
    public void Rebuild()
    {
        var existing = transform.Find("Body");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }

        Build();
    }

    private void Build()
    {
        _body = new GameObject("Body", typeof(RectTransform));
        _body.transform.SetParent(transform, false);

        var bodyRect = (RectTransform)_body.transform;
        bodyRect.anchorMin = new Vector2(0.5f, 0.5f);
        bodyRect.anchorMax = new Vector2(0.5f, 0.5f);
        bodyRect.sizeDelta = new Vector2(WindowWidth, WindowHeight);

        var bg = _body.AddComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = ColBackground;
        bg.raycastTarget = true;

        _title = MakeText("Title", _body.transform, "角色", 34, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)_title.transform, 28, -18, 400, 52);

        var close = MakeButton("Close", _body.transform, "×", 40, 44, out _);
        Place((RectTransform)close.transform, WindowWidth - 72, -18, 44, 44);

        // 右侧页签
        for (int i = 0; i < TabTitles.Length; i++)
        {
            int index = i;
            var tab = MakeButton($"Tab{i}", _body.transform, TabTitles[i], 22, 160, out var tabBg);
            Place((RectTransform)tab.transform, WindowWidth - 176, -110 - i * 76, 160, 64);

            tab.onClick.AddListener(() => SelectPage(index));
            _tabBgs[i] = tabBg;
        }

        // 内容区
        _pages[0] = CreatePage("Page_Character");
        _pages[1] = CreatePage("Page_Enhance");
        _pages[2] = CreatePage("Page_Equipment");
        _pages[3] = CreatePage("Page_Inventory");

        BuildCharacterPage(_pages[0]);
        BuildEnhancePage(_pages[1]);
        BuildEquipmentPage(_pages[2]);
        BuildInventoryPage(_pages[3]);
    }

    private GameObject CreatePage(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_body.transform, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(28f, -88f);
        rect.sizeDelta = new Vector2(WindowWidth - 240f, WindowHeight - 140f);

        return go;
    }

    private void BuildCharacterPage(GameObject page)
    {
        _characterText = MakeText("Info", page.transform, "", 22, TextAnchor.UpperLeft, ColInk);
        Place((RectTransform)_characterText.transform, 0, 0, 800, 600);
    }

    private void BuildEnhancePage(GameObject page)
    {
        // 左：武器仓库
        var left = MakePanel("WeaponList", page.transform, 0, 0, 760, 700);

        var hint = MakeText("Hint", left.transform, "武器仓库", 20, TextAnchor.MiddleLeft, ColSub);
        Place((RectTransform)hint.transform, 16, -12, 300, 32);

        var scrollArea = new GameObject("Scroll", typeof(RectTransform));
        scrollArea.transform.SetParent(left.transform, false);
        Place((RectTransform)scrollArea.transform, 16, -52, 728, 620);

        var scrollBg = scrollArea.AddComponent<Image>();
        scrollBg.sprite = whiteSprite;
        scrollBg.color = new Color(0.84f, 0.85f, 0.87f, 1f);

        _weaponGrid = BuildGridScroll(scrollArea, weaponStorage, 6, 92f, 0);

        // 右：详情
        var right = MakePanel("Detail", page.transform, 784, 0, 448, 700);

        _weaponName = MakeText("Name", right.transform, "未选择", 28, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)_weaponName.transform, 20, -20, 400, 44);

        _weaponLevel = MakeText("Level", right.transform, "等级 Lv.1", 20, TextAnchor.MiddleLeft, ColSub);
        Place((RectTransform)_weaponLevel.transform, 20, -68, 400, 32);

        _weaponStat = MakeText("Stat", right.transform, "攻击力 —", 22, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)_weaponStat.transform, 20, -108, 400, 40);

        _weaponDesc = MakeText("Desc", right.transform, "选择左侧武器查看详情", 18, TextAnchor.UpperLeft, ColSub);
        Place((RectTransform)_weaponDesc.transform, 20, -156, 400, 260);

        _weaponCost = MakeText("Cost", right.transform, "消耗 —", 20, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)_weaponCost.transform, 20, -440, 400, 32);

        _enhanceButton = MakeButton("Enhance", right.transform, "强化", 24, 200, out _);
        Place((RectTransform)_enhanceButton.transform, 20, -492, 200, 60);
        _enhanceButton.onClick.AddListener(EnhanceSelected);
        _enhanceButton.targetGraphic.color = ColAccent;
    }

    private void BuildEquipmentPage(GameObject page)
    {
        for (int i = 0; i < SlotNames.Length; i++)
        {
            int index = i;
            var slot = MakeButton($"Slot{i}", page.transform, SlotNames[i], 18, 180, out _);
            Place((RectTransform)slot.transform, i * 192, 0, 180, 120);
            slot.onClick.AddListener(() => ShowEquipSlot(index));
        }

        _equipDetail = MakeText("Detail", page.transform, "点击上方槽位查看详情", 20, TextAnchor.UpperLeft, ColInk);
        Place((RectTransform)_equipDetail.transform, 0, -150, 900, 400);
    }

    private void BuildInventoryPage(GameObject page)
    {
        // 左：仓库（可上下滚动）
        var leftPanel = MakePanel("Warehouse", page.transform, 0, 0, 840, 700);

        var wTitle = MakeText("Title", leftPanel.transform, "仓库", 22, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)wTitle.transform, 16, -10, 300, 36);

        var wScroll = new GameObject("Scroll", typeof(RectTransform));
        wScroll.transform.SetParent(leftPanel.transform, false);
        Place((RectTransform)wScroll.transform, 16, -52, 808, 620);

        var wBg = wScroll.AddComponent<Image>();
        wBg.sprite = whiteSprite;
        wBg.color = new Color(0.84f, 0.85f, 0.87f, 1f);

        _warehouseGrid = BuildGridScroll(wScroll, warehouse, 8, 92f, 0);

        // 右：背包
        var rightPanel = MakePanel("Backpack", page.transform, 864, 0, 368, 700);

        var bTitle = MakeText("Title", rightPanel.transform, "背包", 22, TextAnchor.MiddleLeft, ColInk);
        Place((RectTransform)bTitle.transform, 16, -10, 200, 36);

        _capacityText = MakeText("Capacity", rightPanel.transform, "0/40", 20, TextAnchor.MiddleRight, ColSub);
        Place((RectTransform)_capacityText.transform, 180, -10, 160, 36);

        var bArea = new GameObject("Grid", typeof(RectTransform));
        bArea.transform.SetParent(rightPanel.transform, false);
        Place((RectTransform)bArea.transform, 16, -52, 336, 520);

        var bMask = bArea.AddComponent<RectMask2D>();
        bMask.enabled = true;

        _backpackGrid = BuildGridFixed(bArea, backpack, 4, 76f);

        var trash = MakeButton("Trash", rightPanel.transform, "删除", 20, 150, out _);
        Place((RectTransform)trash.transform, 16, -588, 150, 52);
        trash.onClick.AddListener(DeleteSelected);

        var storeAll = MakeButton("StoreAll", rightPanel.transform, "一键存放", 20, 170, out _);
        Place((RectTransform)storeAll.transform, 180, -588, 170, 52);
        storeAll.onClick.AddListener(StoreAll);

        // 拖拽层
        _dragLayer = (RectTransform)_body.transform;

        var ghostGo = new GameObject("DragGhost", typeof(RectTransform), typeof(Image));
        ghostGo.transform.SetParent(_dragLayer, false);

        var ghostRect = (RectTransform)ghostGo.transform;
        ghostRect.sizeDelta = new Vector2(72f, 72f);

        _dragGhost = ghostGo.GetComponent<Image>();
        _dragGhost.sprite = whiteSprite;
        _dragGhost.raycastTarget = false;
        _dragGhost.enabled = false;
    }

    // ---------------------------------------------------------------- 页签

    private void SelectPage(int index)
    {
        _page = Mathf.Clamp(index, 0, _pages.Length - 1);

        for (int i = 0; i < _pages.Length; i++)
        {
            if (_pages[i] != null) _pages[i].SetActive(i == _page);
        }

        for (int i = 0; i < _tabBgs.Length; i++)
        {
            if (_tabBgs[i] == null) continue;

            _tabBgs[i].color = i == _page ? ColAccent : ColButton;
        }

        if (_title != null) _title.text = TabTitles[_page];

        RefreshAll();
    }

    private void RefreshAll()
    {
        RefreshCharacter();
        RefreshCapacity();

        if (_weaponGrid != null) _weaponGrid.Refresh();
        if (_warehouseGrid != null) _warehouseGrid.Refresh();
        if (_backpackGrid != null) _backpackGrid.Refresh();
    }

    private void RefreshCharacter()
    {
        if (_characterText == null) return;

        var stats = FindObjectOfType<PlayerStats>();
        var data = stats != null ? stats.Data : null;

        string name = data != null ? data.DisplayName : "主角";
        float hp = data != null ? data.MaxHealth : 0f;
        float attack = stats != null ? stats.Attack : 0f;
        float defense = stats != null ? stats.Defense : 0f;

        _characterText.text =
            $"{name}\n\n" +
            $"生命      {hp:0}\n" +
            $"攻击力    {attack:0}\n" +
            $"防御力    {defense:0}\n" +
            $"暴击率    {(stats != null ? stats.CritRate : 0f):P0}\n" +
            $"暴击伤害  {(stats != null ? stats.CritDamage : 0f):P0}\n" +
            $"金币      {(wallet != null ? wallet.Gold : 0)}";
    }

    private void RefreshCapacity()
    {
        if (_capacityText == null || backpack == null) return;

        _capacityText.text = $"{backpack.SlotCount}/{backpack.SlotCapacity}";
    }

    // ---------------------------------------------------------------- 强化

    private void ShowWeapon(int index)
    {
        _selectedWeapon = index;

        var item = weaponStorage != null ? weaponStorage.GetItemData(index) : null;

        if (item == null)
        {
            _weaponName.text = "未选择";
            _weaponLevel.text = "";
            _weaponStat.text = "";
            _weaponDesc.text = "选择左侧武器查看详情";
            _weaponCost.text = "";

            return;
        }

        int level = progress != null ? progress.GetLevel(item.ItemId) : 1;
        int attack = progress != null ? progress.GetAttack(item) : item.AttackBonus;
        int cost = progress != null ? progress.GetCost(item) : 0;
        bool max = progress != null && progress.IsMaxLevel(item);

        _weaponName.text = item.DisplayName;
        _weaponLevel.text = max ? $"等级 Lv.{level}（已满级）" : $"等级 Lv.{level}";
        _weaponStat.text = $"攻击力 {attack}";
        _weaponDesc.text = string.IsNullOrEmpty(item.Description) ? "（暂无描述）" : item.Description;
        _weaponCost.text = max ? "已达最高等级" : $"本次强化消耗 {cost} 金币";

        SetEnhanceInteractable(!max && wallet != null && wallet.CanAfford(cost));
    }

    private void EnhanceSelected()
    {
        var item = weaponStorage != null ? weaponStorage.GetItemData(_selectedWeapon) : null;
        if (item == null || progress == null || wallet == null) return;

        if (progress.IsMaxLevel(item)) return;

        int cost = progress.GetCost(item);
        if (!wallet.TrySpend(cost)) return;

        progress.LevelUp(item);
        ShowWeapon(_selectedWeapon);
        RefreshCharacter();
    }

    private void SetEnhanceInteractable(bool interactable)
    {
        if (_enhanceButton == null) return;

        _enhanceButton.interactable = interactable;

        var graphic = _enhanceButton.targetGraphic;
        if (graphic != null) graphic.color = interactable ? ColAccent : new Color(0.72f, 0.72f, 0.74f);
    }

    // ---------------------------------------------------------------- 装备

    private void ShowEquipSlot(int index)
    {
        if (_equipDetail == null) return;

        _equipDetail.text = $"{SlotNames[index]}\n\n（装备槽尚未接入数值，先占位）";
    }

    // ---------------------------------------------------------------- 背包操作

    private void DeleteSelected()
    {
        var view = _selectedView;
        int index = _selectedIndex;

        if (view == null || index < 0) return;

        ClearSelection();

        if (view.Inventory != null) view.Inventory.RemoveAt(index);

        RefreshCapacity();
    }

    private void StoreAll()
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

    private ItemGridView _selectedView;
    private int _selectedIndex = -1;

    private void Select(ItemGridView view, int index)
    {
        if (_selectedView != null) _selectedView.SetSelected(-1);

        _selectedView = view;
        _selectedIndex = index;

        view.SetSelected(index);
    }

    private void ClearSelection()
    {
        if (_selectedView != null) _selectedView.SetSelected(-1);

        _selectedView = null;
        _selectedIndex = -1;
    }

    // IItemGridHost

    public void ClickSlot(ItemGridView view, int index)
    {
        if (view == _weaponGrid)
        {
            ShowWeapon(index);
            return;
        }

        if (view.Inventory == null || view.Inventory.GetStack(index) == null)
        {
            ClearSelection();
            return;
        }

        Select(view, index);
    }

    public void BeginDrag(ItemGridView view, int index, PointerEventData eventData)
    {
        if (view == _weaponGrid || view.Inventory == null) return;

        var stack = view.Inventory.GetStack(index);
        if (stack == null) return;

        _dragSource = view;
        _dragIndex = index;

        Select(view, index);

        if (_dragGhost == null) return;

        var data = view.Inventory.GetItemData(index);

        _dragGhost.sprite = data != null && data.Icon != null ? data.Icon : view.FallbackSprite;
        _dragGhost.color = Color.white;
        _dragGhost.enabled = true;
        _dragGhost.transform.SetAsLastSibling();

        MoveGhost(eventData);
    }

    public void DragTo(PointerEventData eventData)
    {
        if (_dragGhost != null && _dragGhost.enabled) MoveGhost(eventData);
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

        CancelDrag();
        ClearSelection();

        if (view == source && index == from) return;

        source.Inventory.MoveTo(view.Inventory, from);
        RefreshCapacity();
    }

    private void CancelDrag()
    {
        _dragSource = null;
        _dragIndex = -1;

        if (_dragGhost != null) _dragGhost.enabled = false;
    }

    private void MoveGhost(PointerEventData eventData)
    {
        if (_dragGhost == null || _dragLayer == null) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dragLayer, eventData.position, eventData.pressEventCamera, out var local))
        {
            _dragGhost.rectTransform.anchoredPosition = local;
        }
    }

    // ---------------------------------------------------------------- 构建工具

    private ItemGridView BuildGridScroll(GameObject area, Inventory inventory, int columns, float cell, int maxSlots)
    {
        var viewport = new GameObject("Viewport", typeof(RectTransform));
        viewport.transform.SetParent(area.transform, false);
        Stretch((RectTransform)viewport.transform);
        viewport.AddComponent<RectMask2D>();

        var content = BuildGridContent(viewport.transform, columns, cell);

        var scroll = area.AddComponent<ScrollRect>();
        scroll.viewport = (RectTransform)viewport.transform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        return AddGrid(area, content, inventory, maxSlots, cell);
    }

    private ItemGridView BuildGridFixed(GameObject area, Inventory inventory, int columns, float cell)
    {
        var content = BuildGridContent(area.transform, columns, cell);

        return AddGrid(area, content, inventory, 0, cell);
    }

    private RectTransform BuildGridContent(Transform parent, int columns, float cell)
    {
        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(parent, false);

        var rect = (RectTransform)content.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;

        var layout = content.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(cell, cell);
        layout.spacing = new Vector2(6f, 6f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Mathf.Max(1, columns);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.padding = new RectOffset(4, 4, 4, 4);

        var fitter = content.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return rect;
    }

    private ItemGridView AddGrid(GameObject area, RectTransform content, Inventory inventory, int maxSlots, float cell)
    {
        var grid = area.AddComponent<ItemGridView>();
        grid.Configure(inventory, content, maxSlots, whiteSprite, ringSprite, font, new Vector2(cell, cell));
        grid.Setup(this);

        return grid;
    }

    private GameObject MakePanel(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        Place((RectTransform)go.transform, x, y, w, h);

        var image = go.GetComponent<Image>();
        image.sprite = whiteSprite;
        image.color = ColPanel;

        return go;
    }

    private Text MakeText(string name, Transform parent, string content, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    private Button MakeButton(string name, Transform parent, string label, int fontSize, float width, out Image bg)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        bg = go.GetComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = ColButton;

        var button = go.GetComponent<Button>();
        button.targetGraphic = bg;

        var text = MakeText("Label", go.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white);
        Stretch((RectTransform)text.transform);

        return button;
    }

    private static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
