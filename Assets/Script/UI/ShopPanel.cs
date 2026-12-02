using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店面板：左侧商品列表（图标 + 下方标价），选中后右侧固定窗口显示说明，
/// 说明下方有购买按钮；购买成功放入背包并扣金币。
///
/// 布局两种来源同 GachaPanel：
///   预制体里已有 Background → 按名字绑引用；否则 BuildForEditor() 现搭。
/// </summary>
public sealed class ShopPanel : UIPanel
{
    private static readonly Color Paper = new Color(0.97f, 0.97f, 0.97f, 0.98f);
    private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f, 1f);
    private static readonly Color Accent = new Color(0.95f, 0.80f, 0.20f, 1f);
    private static readonly Color Card = new Color(0.90f, 0.91f, 0.93f, 1f);

    [SerializeField] private ItemDatabase database;

    [SerializeField, Tooltip("界面字体；烘焙预制体时必须指向字体资产，否则文字不可见")]
    private Font font;

    private Font ResolveFont()
    {
        if (font != null) return font;

        font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);
        return font;
    }

    private readonly List<ItemData> _goods = new List<ItemData>();
    private readonly List<Button> _rows = new List<Button>();

    private RectTransform _listContent;
    private Text _detailName;
    private Text _detailBody;
    private Text _detailPrice;
    private Button _buyButton;
    private Text _goldText;

    private ItemData _selected;

    /// <summary>当前分类；null = 全部。</summary>
    private ItemData.Category? _category;

    private readonly List<Button> _tabs = new List<Button>();

    private static readonly (string label, ItemData.Category? category)[] Categories =
    {
        ("全部", null),
        ("材料", ItemData.Category.Material),
        ("武器", ItemData.Category.Weapon),
        ("装备", ItemData.Category.Equipment),
    };

    protected override void Awake()
    {
        base.Awake();

        if (FindDeep(transform, "Background") == null) BuildForEditor();
        else BindExisting();

        if (database == null)
        {
            foreach (var db in Resources.FindObjectsOfTypeAll<ItemDatabase>())
            {
                database = db;
                break;
            }
        }

        EnsureTabs();

        CollectGoods();
        BuildRows();
        Select(_goods.Count > 0 ? _goods[0] : null);
        RefreshTabColors();
    }

    protected override void OnOpened()
    {
        RefreshGold();
    }

    // ---------------------------------------------------------------- 绑定已有层级

    private void BindExisting()
    {
        _goldText = FindText("Amount");
        _detailName = FindText("DetailName");
        _detailBody = FindText("DetailBody");
        _detailPrice = FindText("DetailPrice");

        var content = FindDeep(transform, "Content");
        if (content != null) _listContent = (RectTransform)content;

        var buy = FindDeep(transform, "Buy");
        if (buy != null)
        {
            _buyButton = buy.GetComponent<Button>();
            if (_buyButton != null) _buyButton.onClick.AddListener(Buy);
        }

        var close = FindDeep(transform, "Close");
        if (close != null)
        {
            var button = close.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(Close);
        }
    }

    private Text FindText(string nodeName)
    {
        var node = FindDeep(transform, nodeName);
        if (node == null) return null;

        return node.GetComponent<Text>() ?? node.GetComponentInChildren<Text>(true);
    }

    private static Transform FindDeep(Transform root, string nodeName)
    {
        if (root.name == nodeName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), nodeName);
            if (found != null) return found;
        }

        return null;
    }

    // ---------------------------------------------------------------- 数据

    private void CollectGoods()
    {
        _goods.Clear();

        if (database == null) return;

        foreach (var item in database.All)
        {
            if (item == null || item.Icon == null) continue;
            if (_category.HasValue && item.ItemCategory != _category.Value) continue;

            _goods.Add(item);
            if (_goods.Count >= 24) break;
        }
    }

    // ---------------------------------------------------------------- 分类页签

    private void EnsureTabs()
    {
        // 已经烘焙进预制体的话直接绑
        bool baked = FindDeep(transform, "Tab_0") != null;

        if (!baked) CreateTabBar();

        _tabs.Clear();

        for (int i = 0; i < Categories.Length; i++)
        {
            var node = FindDeep(transform, $"Tab_{i}");
            if (node == null) continue;

            var button = node.GetComponent<Button>();
            if (button == null) continue;

            int index = i;
            button.onClick.AddListener(() => SelectCategory(index));
            _tabs.Add(button);
        }
    }

    private void CreateTabBar()
    {
        var font = ResolveFont();

        for (int i = 0; i < Categories.Length; i++)
        {
            var rect = MakeRect($"Tab_{i}", transform);
            Place(rect, 60f + i * 130f, -76f, 120f, 44f);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = Card;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var label = MakeText("Label", rect, Categories[i].label, font, 19,
                Vector2.zero, new Vector2(120f, 44f), Ink);
            label.alignment = TextAnchor.MiddleCenter;
        }
    }

    private void SelectCategory(int index)
    {
        _category = Categories[index].category;

        CollectGoods();
        BuildRows();
        Select(_goods.Count > 0 ? _goods[0] : null);
        RefreshTabColors();
    }

    private void RefreshTabColors()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            var image = _tabs[i].targetGraphic as Image;
            if (image == null) continue;

            bool active = Categories[i].category == _category;
            image.color = active ? Accent : Card;
        }
    }

    private static int PriceOf(ItemData item)
    {
        return Mathf.Max(100, item.Rarity * 100);
    }

    private void BuildRows()
    {
        if (_listContent == null) return;

        foreach (var row in _rows)
        {
            if (row != null) Destroy(row.gameObject);
        }

        _rows.Clear();

        // 预制体里如果有 RowTemplate，就按它的布局克隆，方便在编辑器里调样式
        var template = _listContent.Find("RowTemplate");

        if (template != null)
        {
            BuildRowsFromTemplate(template);
            return;
        }

        var font = ResolveFont();

        foreach (var item in _goods)
        {
            var go = new GameObject("Row_" + item.ItemId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_listContent, false);

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredHeight = 96f;

            var bg = go.GetComponent<Image>();
            bg.color = Card;

            var button = go.GetComponent<Button>();
            button.targetGraphic = bg;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);

            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 1f);
            iconRect.anchoredPosition = new Vector2(8f, -8f);
            iconRect.sizeDelta = new Vector2(64f, 64f);

            var icon = iconGo.GetComponent<Image>();
            icon.sprite = item.Icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var nameText = MakeText("Name", go.transform, item.DisplayName, font, 19,
                new Vector2(80f, -8f), new Vector2(180f, 30f), Ink);
            nameText.alignment = TextAnchor.MiddleLeft;

            var priceText = MakeText("Price", go.transform, $"{PriceOf(item)} 金币", font, 16,
                new Vector2(80f, -40f), new Vector2(180f, 24f), new Color(0.72f, 0.55f, 0.10f));
            priceText.alignment = TextAnchor.MiddleLeft;

            var captured = item;
            button.onClick.AddListener(() => Select(captured));

            _rows.Add(button);
        }
    }

    /// <summary>用预制体里的 RowTemplate 克隆商品行。</summary>
    private void BuildRowsFromTemplate(Transform template)
    {
        foreach (var item in _goods)
        {
            var clone = Instantiate(template.gameObject, _listContent);
            clone.name = "Row_" + item.ItemId;
            clone.SetActive(true);

            var button = clone.GetComponent<Button>();
            if (button == null) button = clone.AddComponent<Button>();

            var image = clone.GetComponent<Image>();
            if (image != null) button.targetGraphic = image;

            var icon = FindDeep(clone.transform, "Icon");
            if (icon != null)
            {
                var iconImage = icon.GetComponent<Image>();
                if (iconImage != null)
                {
                    iconImage.sprite = item.Icon;
                    iconImage.preserveAspect = true;
                }
            }

            var nameText = FindDeep(clone.transform, "Name");
            if (nameText != null)
            {
                var text = nameText.GetComponent<Text>();
                if (text != null) text.text = item.DisplayName;
            }

            var priceText = FindDeep(clone.transform, "Price");
            if (priceText != null)
            {
                var text = priceText.GetComponent<Text>();
                if (text != null) text.text = $"{PriceOf(item)} 金币";
            }

            var captured = item;
            button.onClick.AddListener(() => Select(captured));

            _rows.Add(button);
        }
    }

    private void Select(ItemData item)
    {
        _selected = item;

        if (item == null)
        {
            if (_detailName != null) _detailName.text = "未选择商品";
            if (_detailBody != null) _detailBody.text = string.Empty;
            if (_detailPrice != null) _detailPrice.text = string.Empty;
            if (_buyButton != null) _buyButton.interactable = false;

            return;
        }

        if (_detailName != null) _detailName.text = item.DisplayName;
        if (_detailBody != null) _detailBody.text = string.IsNullOrEmpty(item.Description) ? "暂无说明" : item.Description;
        if (_detailPrice != null) _detailPrice.text = $"价格：{PriceOf(item)} 金币";
        if (_buyButton != null) _buyButton.interactable = true;
    }

    private void Buy()
    {
        if (_selected == null) return;

        var wallet = FindObjectOfType<PlayerWallet>(true);
        var backpack = WorldState.FindInventory("BackpackInventory");

        if (wallet == null || backpack == null)
        {
            FloatingToast.Show("商店：缺少钱包或背包");
            return;
        }

        int price = PriceOf(_selected);

        if (!wallet.TrySpend(price))
        {
            FloatingToast.Show("金币不足");
            return;
        }

        backpack.Add(_selected, 1);
        QuestEvents.Buy(_selected.ItemId);

        FloatingToast.Show($"购买 {_selected.DisplayName}（-{price}）");
        RefreshGold();
    }

    private WalletLabel _goldLabel;

    /// <summary>金币文本走事件驱动（WalletLabel 订阅 PlayerWallet.Changed），不轮询。</summary>
    private void RefreshGold()
    {
        if (_goldLabel == null && _goldText != null)
        {
            _goldLabel = WalletLabel.Bind(FindObjectOfType<PlayerWallet>(true), _goldText);
        }

        if (_goldLabel != null) _goldLabel.Refresh();
        else if (_goldText != null) _goldText.text = "0";
    }

    // ---------------------------------------------------------------- 搭界面（烘预制体用）

    /// <summary>白底布局。菜单会调用它把层级烘进预制体。</summary>
    public void BuildForEditor()
    {
        var font = ResolveFont();

        var bg = MakeRect("Background", transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = Paper;

        var title = MakeText("Title", transform, "商店", font, 30,
            new Vector2(60f, -24f), new Vector2(200f, 48f), Ink);
        title.alignment = TextAnchor.MiddleLeft;

        var goldBox = MakeRect("GoldBox", transform);
        Place(goldBox, 1600f, -26f, 220f, 44f);

        var goldIcon = MakeRect("Icon", goldBox);
        Place(goldIcon, 0f, 0f, 44f, 44f);
        var iconImage = goldIcon.gameObject.AddComponent<Image>();
        iconImage.sprite = Resources.Load<Sprite>("UI/gold_icon");
        iconImage.preserveAspect = true;
        iconImage.color = iconImage.sprite != null ? Color.white : Accent;

        _goldText = MakeText("Amount", goldBox, "0", font, 24, new Vector2(52f, 0f), new Vector2(160f, 44f), Ink);
        _goldText.alignment = TextAnchor.MiddleLeft;

        // 左侧滚动列表
        var listRoot = MakeRect("List", transform);
        Place(listRoot, 60f, -90f, 760f, 900f);

        var viewport = MakeRect("Viewport", listRoot);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = MakeRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var layoutGroup = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layoutGroup.spacing = 8f;
        layoutGroup.childControlHeight = false;
        layoutGroup.childControlWidth = true;
        layoutGroup.childForceExpandHeight = false;

        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = listRoot.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        _listContent = content;

        // 行模板：烘焙后留一个隐藏的 RowTemplate，你可以在编辑器里调它的布局
        CreateRowTemplate(content, font);

        // 右侧详情
        var detail = MakeRect("Detail", transform);
        Place(detail, 860f, -90f, 1000f, 900f);
        detail.gameObject.AddComponent<Image>().color = Card;

        var detailName = MakeText("DetailName", detail, "未选择商品", font, 28,
            new Vector2(24f, -24f), new Vector2(950f, 44f), Ink);
        detailName.alignment = TextAnchor.MiddleLeft;
        _detailName = detailName;

        var bodyRect = MakeRect("DetailBody", detail);
        Place(bodyRect, 24f, -84f, 950f, 560f);
        _detailBody = bodyRect.gameObject.AddComponent<Text>();
        _detailBody.font = font;
        _detailBody.fontSize = 20;
        _detailBody.color = new Color(0.25f, 0.26f, 0.30f);
        _detailBody.alignment = TextAnchor.UpperLeft;
        _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
        _detailBody.raycastTarget = false;

        var detailPrice = MakeText("DetailPrice", detail, "价格：—", font, 22,
            new Vector2(24f, -660f), new Vector2(600f, 40f), new Color(0.72f, 0.55f, 0.10f));
        detailPrice.alignment = TextAnchor.MiddleLeft;
        _detailPrice = detailPrice;

        var buy = MakeRect("Buy", detail);
        Place(buy, 690f, -740f, 260f, 90f);
        var buyImage = buy.gameObject.AddComponent<Image>();
        buyImage.color = Accent;

        _buyButton = buy.gameObject.AddComponent<Button>();
        _buyButton.targetGraphic = buyImage;
        _buyButton.onClick.AddListener(Buy);

        var buyLabel = MakeText("Label", buy, "购买", font, 26, Vector2.zero, new Vector2(260f, 90f), Ink);
        buyLabel.color = Ink;

        // 关闭
        var close = MakeRect("Close", transform);
        Place(close, 1840f, -24f, 64f, 64f);
        var closeImage = close.gameObject.AddComponent<Image>();
        closeImage.color = Card;

        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.onClick.AddListener(Close);

        var closeLabel = MakeText("Label", close, "×", font, 26, Vector2.zero, new Vector2(64f, 64f), Ink);
        closeLabel.color = Ink;
    }

    /// <summary>行模板：隐藏起来供运行时克隆，你在预制体里调它就能改所有商品行样式。</summary>
    private static void CreateRowTemplate(Transform content, Font font)
    {
        var go = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(content, false);
        go.SetActive(false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 96f);

        go.GetComponent<LayoutElement>().preferredHeight = 96f;
        go.GetComponent<Image>().color = Card;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(go.transform, false);

        var iconRect = (RectTransform)iconGo.transform;
        iconRect.anchorMin = new Vector2(0f, 1f);
        iconRect.anchorMax = new Vector2(0f, 1f);
        iconRect.pivot = new Vector2(0f, 1f);
        iconRect.anchoredPosition = new Vector2(8f, -8f);
        iconRect.sizeDelta = new Vector2(64f, 64f);

        var icon = iconGo.GetComponent<Image>();
        icon.color = new Color(0.78f, 0.80f, 0.83f);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var nameText = MakeText("Name", go.transform, "商品名称", font, 19,
            new Vector2(80f, -8f), new Vector2(180f, 30f), Ink);
        nameText.alignment = TextAnchor.MiddleLeft;

        var priceText = MakeText("Price", go.transform, "100 金币", font, 16,
            new Vector2(80f, -40f), new Vector2(180f, 24f), new Color(0.72f, 0.55f, 0.10f));
        priceText.alignment = TextAnchor.MiddleLeft;
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Text MakeText(string name, Transform parent, string content, Font font, int size,
        Vector2 position, Vector2 size2, Color color)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size2.x, size2.y);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        return text;
    }
}
