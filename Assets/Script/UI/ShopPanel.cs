using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店面板：左侧商品列表（图标 + 下方标价），选中后右侧固定窗口显示说明，
/// 说明下方有购买按钮；购买成功放入背包并扣金币。
///
/// 商品来自 ItemDatabase（有图标的物品），价格按品质换算：100 × 品质。
/// </summary>
public sealed class ShopPanel : UIPanel
{
    [SerializeField] private ItemDatabase database;

    private readonly List<ItemData> _goods = new List<ItemData>();
    private readonly List<Button> _rows = new List<Button>();

    private RectTransform _listContent;
    private Text _detailName;
    private Text _detailBody;
    private Text _detailPrice;
    private Button _buyButton;
    private Text _buyLabel;
    private Text _goldText;

    private ItemData _selected;

    protected override void Awake()
    {
        base.Awake();

        if (GetComponentInChildren<Image>(true) == null) Build();

        if (database == null)
        {
            foreach (var db in Resources.FindObjectsOfTypeAll<ItemDatabase>())
            {
                database = db;
                break;
            }
        }

        CollectGoods();
        BuildRows();
        Select(_goods.Count > 0 ? _goods[0] : null);
    }

    protected override void OnOpened()
    {
        RefreshGold();
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy) return;
        if (_goldText == null) return;

        var wallet = FindObjectOfType<PlayerWallet>(true);
        var text = wallet != null ? wallet.Gold.ToString() : "0";

        if (_goldText.text != text) _goldText.text = text;
    }

    // ---------------------------------------------------------------- 数据

    private void CollectGoods()
    {
        _goods.Clear();

        if (database == null) return;

        foreach (var item in database.All)
        {
            if (item == null || item.Icon == null) continue;

            _goods.Add(item);
            if (_goods.Count >= 24) break;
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

        var font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 20);

        foreach (var item in _goods)
        {
            var go = new GameObject("Row_" + item.ItemId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_listContent, false);

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredHeight = 96f;

            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.20f, 0.22f, 0.27f, 0.95f);

            var button = go.GetComponent<Button>();
            button.targetGraphic = bg;

            // 图标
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

            // 名称
            var nameText = MakeText("Name", go.transform, item.DisplayName, font, 19,
                new Vector2(80f, -8f), new Vector2(150f, 30f));
            nameText.alignment = TextAnchor.MiddleLeft;

            // 标价（图标下方）
            var priceText = MakeText("Price", go.transform, $"{PriceOf(item)} 金币", font, 16,
                new Vector2(80f, -40f), new Vector2(150f, 24f));
            priceText.color = new Color(0.98f, 0.84f, 0.35f);
            priceText.alignment = TextAnchor.MiddleLeft;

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
        if (_buyLabel != null) _buyLabel.text = "购买";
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

    private void RefreshGold()
    {
        var wallet = FindObjectOfType<PlayerWallet>(true);
        if (_goldText != null) _goldText.text = wallet != null ? wallet.Gold.ToString() : "0";
    }

    // ---------------------------------------------------------------- 搭界面

    private void Build()
    {
        var font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);

        var bg = MakeRect("Background", transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.98f);

        var title = MakeText("Title", transform, "商店", font, 30, new Vector2(60f, -24f), new Vector2(200f, 48f));
        title.alignment = TextAnchor.MiddleLeft;

        // 金币
        var goldBox = MakeRect("GoldBox", transform);
        Place(goldBox, 1560f, -26f, 220f, 44f);

        var goldIcon = MakeRect("Icon", goldBox);
        Place(goldIcon, 0f, 0f, 44f, 44f);
        var iconImage = goldIcon.gameObject.AddComponent<Image>();
        iconImage.sprite = Resources.Load<Sprite>("UI/gold_icon");
        iconImage.preserveAspect = true;
        iconImage.color = iconImage.sprite != null ? Color.white : new Color(1f, 0.85f, 0.3f);

        _goldText = MakeText("Amount", goldBox, "0", font, 24, new Vector2(52f, 0f), new Vector2(160f, 44f));
        _goldText.alignment = TextAnchor.MiddleLeft;

        // 左侧列表（滚动）
        var listRoot = MakeRect("List", transform);
        Place(listRoot, 60f, -90f, 760f, 780f);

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

        // 右侧详情
        var detail = MakeRect("Detail", transform);
        Place(detail, 860f, -90f, 1000f, 780f);
        detail.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.15f, 0.20f, 0.98f);

        _detailName = MakeText("Name", detail, "未选择商品", font, 28, new Vector2(24f, -24f), new Vector2(950f, 44f));
        _detailName.alignment = TextAnchor.MiddleLeft;

        var bodyRect = MakeRect("Body", detail);
        Place(bodyRect, 24f, -84f, 950f, 460f);
        _detailBody = bodyRect.gameObject.AddComponent<Text>();
        _detailBody.font = font;
        _detailBody.fontSize = 20;
        _detailBody.color = new Color(0.88f, 0.90f, 0.94f);
        _detailBody.alignment = TextAnchor.UpperLeft;
        _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
        _detailBody.raycastTarget = false;

        _detailPrice = MakeText("Price", detail, "价格：—", font, 22,
            new Vector2(24f, -570f), new Vector2(600f, 40f));
        _detailPrice.alignment = TextAnchor.MiddleLeft;
        _detailPrice.color = new Color(0.98f, 0.84f, 0.35f);

        // 购买按钮
        var buy = MakeRect("Buy", detail);
        Place(buy, 700f, -640f, 260f, 90f);
        var buyImage = buy.gameObject.AddComponent<Image>();
        buyImage.color = new Color(0.95f, 0.82f, 0.05f, 0.95f);

        _buyButton = buy.gameObject.AddComponent<Button>();
        _buyButton.targetGraphic = buyImage;
        _buyButton.onClick.AddListener(Buy);

        _buyLabel = MakeText("Label", buy, "购买", font, 26, Vector2.zero, new Vector2(260f, 90f));
        _buyLabel.color = new Color(0.15f, 0.12f, 0.05f);

        // 关闭
        var close = MakeRect("Close", transform);
        Place(close, 1800f, -24f, 64f, 64f);
        var closeImage = close.gameObject.AddComponent<Image>();
        closeImage.color = new Color(0.30f, 0.32f, 0.38f, 0.95f);

        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.onClick.AddListener(Close);

        var closeLabel = MakeText("Label", close, "×", font, 26, Vector2.zero, new Vector2(64f, 64f));
        closeLabel.color = Color.white;
    }

    // ---------------------------------------------------------------- 小工具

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
        Vector2 position, Vector2 size2)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size2.x, size2.y);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.color = new Color(0.96f, 0.96f, 0.96f);
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        return text;
    }
}
