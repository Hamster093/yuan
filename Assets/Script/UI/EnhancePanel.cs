using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 强化面板（id = enhance）：左边武器库列表，右边详情（名称/属性/描述/等级/消耗/强化按钮）。
/// 由 CharacterPanel 的 Side4 打开。
///
/// 目前只做「显示 + 升级」，**不扣金币**（等你确认数值后再接 PlayerWallet）。
/// </summary>
public sealed class EnhancePanel : UIPanel, IItemGridHost
{
    [SerializeField] private Sprite whiteSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Font font;

    [SerializeField] private Inventory weaponStorage;
    [SerializeField] private WeaponProgress progress;

    private ItemGridView _weaponGrid;
    private Text _name;
    private Text _level;
    private Text _stat;
    private Text _desc;
    private Text _cost;
    private Button _enhanceButton;

    private int _selected = -1;

    protected override void Awake()
    {
        base.Awake();

        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);

        if (transform.Find("Body") != null) BindExisting();
        else Build();

        BindTabs();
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

    private void BindExisting()
    {
        var body = transform.Find("Body");

        var weaponRoot = body.Find("WeaponPanel");
        if (weaponRoot != null)
            _weaponGrid = weaponRoot.Find("Grid")?.GetComponent<ItemGridView>();

        var detail = body.Find("Detail");
        if (detail != null)
        {
            _name = detail.Find("Name")?.GetComponent<Text>();
            _level = detail.Find("Level")?.GetComponent<Text>();
            _stat = detail.Find("Stat")?.GetComponent<Text>();
            _desc = detail.Find("Desc")?.GetComponent<Text>();
            _cost = detail.Find("Cost")?.GetComponent<Text>();

            _enhanceButton = detail.Find("Enhance")?.GetComponent<Button>();
            if (_enhanceButton != null) _enhanceButton.onClick.AddListener(EnhanceSelected);
        }

        var close = body.Find("Close")?.GetComponent<Button>();
        if (close != null) close.onClick.AddListener(Close);
    }

    protected override void OnOpened()
    {
        _weaponGrid?.Setup(this);
        ShowWeapon(_selected);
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

        var title = UiFactory.Text("Title", body, "强化", 34, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)title.transform, 28f, -18f, 300f, 52f);

        var close = UiFactory.Button("Close", body, "×", 40, new Vector2(1428f, -18f), new Vector2(44f, 44f), whiteSprite, font, out _);
        close.onClick.AddListener(Close);

        // 左：武器库
        var left = UiFactory.Panel("WeaponPanel", body, 24f, -88f, 900f, 740f, whiteSprite, UiFactory.PanelColor);

        var lTitle = UiFactory.Text("Title", left.transform, "武器库", 22, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)lTitle.transform, 16f, -10f, 200f, 36f);

        _weaponGrid = UiFactory.GridScroll("Grid", left.transform, UiFactory.Place(UiFactory.Rect("Slot", left.transform), 16f, -52f, 868f, 664f),
            weaponStorage, 8, 96f, whiteSprite, ringSprite, font);

        // 右：详情
        var right = UiFactory.Panel("Detail", body, 944f, -88f, 532f, 740f, whiteSprite, UiFactory.PanelColor);

        _name = UiFactory.Text("Name", right.transform, "未选择", 28, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_name.transform, 24f, -24f, 480f, 48f);

        _level = UiFactory.Text("Level", right.transform, "等级 Lv.1", 20, TextAnchor.MiddleLeft, font, UiFactory.Sub);
        UiFactory.Place((RectTransform)_level.transform, 24f, -76f, 480f, 32f);

        _stat = UiFactory.Text("Stat", right.transform, "攻击力 —", 22, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_stat.transform, 24f, -116f, 480f, 36f);

        _desc = UiFactory.Text("Desc", right.transform, "选择左侧武器查看详情", 18, TextAnchor.UpperLeft, font, UiFactory.Sub);
        UiFactory.Place((RectTransform)_desc.transform, 24f, -164f, 480f, 300f);

        _cost = UiFactory.Text("Cost", right.transform, "", 20, TextAnchor.MiddleLeft, font, UiFactory.Ink);
        UiFactory.Place((RectTransform)_cost.transform, 24f, -480f, 480f, 36f);

        _enhanceButton = UiFactory.Button("Enhance", right.transform, "强化", 24, new Vector2(24f, -532f), new Vector2(220f, 64f),
            whiteSprite, font, out var btnBg);
        btnBg.color = UiFactory.Accent;
        _enhanceButton.onClick.AddListener(EnhanceSelected);
    }

    private ItemData SelectedItem()
    {
        return weaponStorage != null ? weaponStorage.GetItemData(_selected) : null;
    }

    private void ShowWeapon(int index)
    {
        _selected = index;

        var item = SelectedItem();

        if (item == null)
        {
            _name.text = "未选择";
            _level.text = "";
            _stat.text = "";
            _desc.text = "选择左侧武器查看详情";
            _cost.text = "";
            _enhanceButton.interactable = false;
            return;
        }

        int level = progress != null ? progress.GetLevel(item.ItemId) : 1;
        int attack = progress != null ? progress.GetAttack(item) : item.AttackBonus;
        int cost = progress != null ? progress.GetCost(item) : 0;
        bool isMax = progress != null && progress.IsMaxLevel(item);

        _name.text = item.DisplayName;
        _level.text = isMax ? $"等级 Lv.{level}（已满级）" : $"等级 Lv.{level}/{progress?.MaxLevel ?? 1}";
        _stat.text = $"攻击力 {attack}";
        _desc.text = string.IsNullOrEmpty(item.Description) ? "（暂无描述）" : item.Description;
        _cost.text = isMax ? "已达最高等级" : $"本次强化消耗 {cost} 金币（暂不扣除）";

        _enhanceButton.interactable = !isMax;
        _enhanceButton.targetGraphic.color = isMax ? new Color(0.72f, 0.72f, 0.74f) : UiFactory.Accent;
    }

    private void EnhanceSelected()
    {
        var item = SelectedItem();
        if (item == null || progress == null || progress.IsMaxLevel(item)) return;

        progress.LevelUp(item);
        ShowWeapon(_selected);
    }

    public void ClickSlot(ItemGridView view, int index)
    {
        ShowWeapon(index);
    }

    public void BeginDrag(ItemGridView view, int index, PointerEventData eventData) { }

    public void DragTo(PointerEventData eventData) { }

    public void EndDrag() { }

    public void DropOn(ItemGridView view, int index) { }
}
