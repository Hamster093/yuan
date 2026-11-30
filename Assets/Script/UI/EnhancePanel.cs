using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 强化面板（id = enhance）。
/// 左侧：分类页签 + 装备网格（只做「武器」「装备」两类，其余为占位）；
/// 中间：立绘占位；右侧：选中物品详情 + 强化按钮。
///
/// 数据源用 <see cref="source"/>（把 BackpackInventory 拖进来即可），按分类过滤显示。
/// 目前只升级不扣金币。
/// </summary>
public sealed class EnhancePanel : UIPanel, IItemGridHost
{
    [SerializeField] private Sprite whiteSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Font font;

    [SerializeField, Tooltip("数据源：把 BackpackInventory 拖进来")]
    private Inventory source;

    [SerializeField] private WeaponProgress progress;

    private static readonly string[] TabNames = { "武器", "装备", "分类三", "分类四", "分类五" };

    private readonly Button[] _tabs = new Button[5];
    private readonly Image[] _tabBgs = new Image[5];

    private ItemGridView _grid;
    private Text _name;
    private Text _level;
    private Text _stat;
    private Text _desc;
    private Text _cost;
    private Button _enhanceButton;

    private int _selectedInventoryIndex = -1;
    private int _tab;

    protected override void Awake()
    {
        base.Awake();

        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);

        // 预制体里已经有 Body 就直接绑引用（改预制体能生效）；否则现搭
        if (transform.Find("Body") != null) BindExisting();
        else Build();

        BindTabs();
    }

    /// <summary>供生成器在编辑器里搭层级并烘进预制体。</summary>
    public void BuildForEditor()
    {
        var old = transform.Find("Body");
        if (old != null) DestroyImmediate(old.gameObject);

        Build();
    }

    /// <summary>从已烘好的 Body 里按名字找回引用，不重建。</summary>
    private void BindExisting()
    {
        var body = transform.Find("Body");

        var gridNode = FindDeep(body, "Grid");
        _grid = gridNode != null ? gridNode.GetComponent<ItemGridView>() : null;
        if (_grid != null) _grid.SetInventory(source);

        _name = FindText(body, "Name");
        _level = FindText(body, "Level");
        _stat = FindText(body, "Stat");
        _desc = FindText(body, "Desc");
        _cost = FindText(body, "Cost");

        var buttonNode = FindDeep(body, "Enhance");
        _enhanceButton = buttonNode != null ? buttonNode.GetComponent<Button>() : null;
        if (_enhanceButton != null) _enhanceButton.onClick.AddListener(EnhanceSelected);

        // 预制体里的分类页签也要绑，否则点了只有变色、列表不刷新
        for (int i = 0; i < TabNames.Length; i++)
        {
            var node = FindDeep(body, $"Tab{i}");
            if (node == null) continue;

            _tabs[i] = node.GetComponent<Button>();
            _tabBgs[i] = node.GetComponent<Image>();

            int index = i;
            if (_tabs[i] != null) _tabs[i].onClick.AddListener(() => SelectTab(index));
        }
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    private static Text FindText(Transform root, string name)
    {
        var node = FindDeep(root, name);
        return node != null ? node.GetComponent<Text>() : null;
    }

    protected override void OnOpened()
    {
        _grid?.Setup(this);
        SelectTab(_tab);
    }

    private void BindTabs()
    {
        UiFactory.BindButton(transform, "Close", Close);
        UiFactory.BindButton(transform, "Side1", () => UIManager.Open<CharacterPanel>());
        UiFactory.BindButton(transform, "Side2", () => UIManager.Open<BackpackPanel>());
        UiFactory.BindButton(transform, "Side3", () => UIManager.Open<EquipmentPanel>());
        UiFactory.BindButton(transform, "Side4", () => UIManager.Open<EnhancePanel>());
    }

    // ---------------------------------------------------------------- 布局

    private void Build()
    {
        var body = UiFactory.Rect("Body", transform);
        body.anchorMin = new Vector2(0.5f, 0.5f);
        body.anchorMax = new Vector2(0.5f, 0.5f);
        body.sizeDelta = new Vector2(1500f, 820f);

        var bg = body.gameObject.AddComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = UiFactory.Background;

        var title = UiFactory.Text("Title", body, "强化", 32, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)title.transform, 28f, -14f, 240f, 46f);

        // 左：分类 + 网格
        var left = UiFactory.Panel("Left", body, 24f, -70f, 720f, 720f, whiteSprite, UiFactory.PanelColor);

        for (int i = 0; i < TabNames.Length; i++)
        {
            int index = i;
            var tab = UiFactory.Button($"Tab{i}", left.transform, TabNames[i], 18,
                new Vector2(12f + i * 112f, -12f), new Vector2(104f, 42f), whiteSprite, font, out var tabBg);

            _tabs[i] = tab;
            _tabBgs[i] = tabBg;

            tab.onClick.AddListener(() => SelectTab(index));
        }

        _grid = UiFactory.GridScroll("Grid", left.transform,
            UiFactory.Place(UiFactory.Rect("Slot", left.transform), 12f, -66f, 696f, 640f),
            source, 7, 92f, whiteSprite, ringSprite, font);

        // 中：立绘占位
        var center = UiFactory.Panel("Illustration", body, 760f, -70f, 420f, 720f, whiteSprite,
            new Color(0.86f, 0.86f, 0.88f, 1f));

        var hint = UiFactory.Text("Hint", center.transform, "立绘占位", 22, TextAnchor.MiddleCenter, font, UiFactory.Sub);
        UiFactory.Stretch((RectTransform)hint.transform);

        // 右：详情
        var right = UiFactory.Panel("Detail", body, 1196f, -70f, 280f, 720f, whiteSprite, UiFactory.PanelColor);

        _name = UiFactory.Text("Name", right.transform, "未选择", 24, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_name.transform, 16f, -16f, 250f, 40f);

        _level = UiFactory.Text("Level", right.transform, "", 18, TextAnchor.MiddleLeft, font, UiFactory.Sub);
        UiFactory.Place((RectTransform)_level.transform, 16f, -58f, 250f, 30f);

        _stat = UiFactory.Text("Stat", right.transform, "", 20, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_stat.transform, 16f, -94f, 250f, 34f);

        _desc = UiFactory.Text("Desc", right.transform, "选择左侧物品", 16, TextAnchor.UpperLeft, font, UiFactory.Sub);
        UiFactory.Place((RectTransform)_desc.transform, 16f, -136f, 250f, 380f);

        _cost = UiFactory.Text("Cost", right.transform, "", 18, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_cost.transform, 16f, -530f, 250f, 30f);

        _enhanceButton = UiFactory.Button("Enhance", right.transform, "强化", 22,
            new Vector2(16f, -572f), new Vector2(200f, 56f), whiteSprite, font, out var btnBg);
        btnBg.color = UiFactory.Accent;
        _enhanceButton.onClick.AddListener(EnhanceSelected);
    }

    // ---------------------------------------------------------------- 页签

    private void SelectTab(int index)
    {
        _tab = index;

        for (int i = 0; i < _tabBgs.Length; i++)
        {
            if (_tabBgs[i] == null) continue;

            bool active = i == index;
            bool implemented = i <= 1;   // 只有武器/装备两类可用

            _tabBgs[i].color = active ? UiFactory.Accent
                : implemented ? UiFactory.ButtonColor
                : new Color(0.72f, 0.72f, 0.74f, 0.6f);
        }

        if (_grid != null)
        {
            if (index == 0) _grid.SetFilter(ItemData.Category.Weapon);
            else if (index == 1) _grid.SetFilter(ItemData.Category.Equipment);
            else _grid.SetFilter(ItemData.Category.Weapon);   // 占位页签先沿用武器
        }

        _selectedInventoryIndex = -1;
        ShowSelected();
    }

    // ---------------------------------------------------------------- 详情

    private ItemData SelectedItem()
    {
        if (source == null || _selectedInventoryIndex < 0) return null;

        return source.GetItemData(_selectedInventoryIndex);
    }

    private void ShowSelected()
    {
        var item = SelectedItem();

        if (item == null)
        {
            _name.text = "未选择";
            _level.text = "";
            _stat.text = "";
            _desc.text = "选择左侧物品查看详情";
            _cost.text = "";
            _enhanceButton.interactable = false;
            _enhanceButton.targetGraphic.color = new Color(0.72f, 0.72f, 0.74f);
            return;
        }

        int level = progress != null ? progress.GetLevel(item.ItemId) : 1;
        int attack = progress != null ? progress.GetAttack(item) : item.AttackBonus;
        int cost = progress != null ? progress.GetCost(item) : 0;
        bool max = progress != null && progress.IsMaxLevel(item);

        _name.text = item.DisplayName;
        _level.text = max ? $"等级 Lv.{level}（满级）" : $"等级 Lv.{level}";
        _stat.text = item.AttackBonus > 0 ? $"攻击力 {attack}" : "";
        _desc.text = string.IsNullOrEmpty(item.Description) ? "（暂无描述）" : item.Description;
        _cost.text = max ? "已达最高等级" : $"消耗 {cost} 金币（暂不扣除）";

        _enhanceButton.interactable = !max;
        _enhanceButton.targetGraphic.color = max ? new Color(0.72f, 0.72f, 0.74f) : UiFactory.Accent;
    }

    private void EnhanceSelected()
    {
        var item = SelectedItem();
        if (item == null || progress == null || progress.IsMaxLevel(item)) return;

        progress.LevelUp(item);
        ShowSelected();
    }

    // ---------------------------------------------------------------- IItemGridHost

    public void ClickSlot(ItemGridView view, int index)
    {
        _selectedInventoryIndex = view.InventoryIndexAt(index);
        ShowSelected();
    }

    public void RightClickSlot(ItemGridView view, int index, PointerEventData eventData) { }

    public void BeginDrag(ItemGridView view, int index, PointerEventData eventData) { }

    public void DragTo(PointerEventData eventData) { }

    public void EndDrag() { }

    public void DropOn(ItemGridView view, int index) { }
}
