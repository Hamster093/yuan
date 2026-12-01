using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 寻访（抽卡）面板：顶部 4 个占位页签、右上金币、中间占位图、右下两个祈愿按钮。
///
/// 布局是运行时搭的（Build），你后面要换皮直接改这里的尺寸/贴图即可。
/// 消耗：单抽 160 金币，十连 1600 金币；扣费成功后才算抽到。
/// </summary>
public sealed class GachaPanel : UIPanel
{
    private const int SingleCost = 160;
    private const int TenCost = 1600;
    private const int TenCount = 10;

    [SerializeField] private ItemDatabase database;

    private Text _goldText;
    private Text _resultText;
    private readonly Button[] _tabs = new Button[4];
    private readonly Text[] _tabLabels = new Text[4];
    private int _activeTab;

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

        RefreshGold();
    }

    protected override void OnOpened()
    {
        RefreshGold();
        SetResult(string.Empty);
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy) return;

        var wallet = FindObjectOfType<PlayerWallet>(true);
        if (wallet == null) return;

        if (_goldText != null && _goldText.text != wallet.Gold.ToString())
        {
            _goldText.text = wallet.Gold.ToString();
        }
    }

    // ---------------------------------------------------------------- 抽卡

    private void Draw(int cost, int count)
    {
        var wallet = FindObjectOfType<PlayerWallet>(true);

        if (wallet == null)
        {
            SetResult("找不到钱包");
            return;
        }

        if (!wallet.TrySpend(cost))
        {
            SetResult($"金币不足（需要 {cost}）");
            FloatingToast.Show("金币不足");
            return;
        }

        var rewards = RollRewards(count);

        var backpack = WorldState.FindInventory("BackpackInventory");

        if (backpack != null)
        {
            foreach (var item in rewards) backpack.Add(item, 1);
        }

        QuestEvents.Gacha(count);
        SetResult(BuildResultText(rewards));
        FloatingToast.Show($"祈愿 {count} 次，消耗 {cost} 金币");
    }

    private List<ItemData> RollRewards(int count)
    {
        var list = new List<ItemData>();
        if (database == null) return list;

        var pool = new List<ItemData>();

        foreach (var item in database.All)
        {
            if (item != null && item.Icon != null) pool.Add(item);
        }

        if (pool.Count == 0) return list;

        for (int i = 0; i < count; i++) list.Add(pool[Random.Range(0, pool.Count)]);

        return list;
    }

    private static string BuildResultText(List<ItemData> rewards)
    {
        if (rewards.Count == 0) return "祈愿完成（没有可发放的物品）";

        var counts = new Dictionary<string, int>();

        foreach (var item in rewards)
        {
            var key = item.DisplayName;
            counts[key] = counts.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        var parts = new List<string>();

        foreach (var pair in counts) parts.Add($"{pair.Key} ×{pair.Value}");

        return "获得：" + string.Join("，", parts);
    }

    private void SetResult(string text)
    {
        if (_resultText != null) _resultText.text = text;
    }

    private void RefreshGold()
    {
        var wallet = FindObjectOfType<PlayerWallet>(true);
        if (_goldText != null) _goldText.text = wallet != null ? wallet.Gold.ToString() : "0";
    }

    private void SelectTab(int index)
    {
        _activeTab = index;

        for (int i = 0; i < _tabs.Length; i++)
        {
            if (_tabs[i] == null) continue;

            var image = _tabs[i].targetGraphic as Image;
            if (image != null)
            {
                image.color = i == index
                    ? new Color(0.95f, 0.82f, 0.05f, 0.95f)
                    : new Color(0.30f, 0.32f, 0.38f, 0.95f);
            }
        }
    }

    // ---------------------------------------------------------------- 搭界面

    private void Build()
    {
        var font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);

        // 背景
        var bg = MakeRect("Background", transform);
        Stretch(bg);
        var bgImage = bg.gameObject.AddComponent<Image>();
        bgImage.color = new Color(0.05f, 0.08f, 0.13f, 0.98f);

        // 顶部 4 个页签
        for (int i = 0; i < 4; i++)
        {
            var tab = MakeButton($"Tab_{i}", transform, $"卡池 {i + 1}", font,
                new Vector2(340f + i * 190f, -24f), new Vector2(180f, 64f), new Color(0.30f, 0.32f, 0.38f, 0.95f));

            int index = i;
            tab.onClick.AddListener(() => SelectTab(index));

            _tabs[i] = tab;
            _tabLabels[i] = tab.GetComponentInChildren<Text>(true);
        }

        // 右上金币
        var goldBox = MakeRect("GoldBox", transform);
        Place(goldBox, 1160f, -26f, 240f, 44f);

        var goldIcon = MakeRect("Icon", goldBox);
        Place(goldIcon, 0f, 0f, 44f, 44f);
        var iconImage = goldIcon.gameObject.AddComponent<Image>();
        iconImage.sprite = Resources.Load<Sprite>("UI/gold_icon");
        iconImage.color = iconImage.sprite != null ? Color.white : new Color(1f, 0.85f, 0.3f);
        iconImage.preserveAspect = true;

        _goldText = MakeText("Amount", goldBox, "0", font, 24, new Vector2(52f, 0f), new Vector2(180f, 44f));
        _goldText.alignment = TextAnchor.MiddleLeft;

        // 中间占位图
        var center = MakeRect("Illustration", transform);
        Place(center, 400f, -140f, 600f, 380f);

        var centerImage = center.gameObject.AddComponent<Image>();
        centerImage.color = new Color(0.16f, 0.20f, 0.28f, 1f);

        var hint = MakeText("Hint", center, "卡池插图占位\n（替换成你的立绘/背景）", font, 26,
            Vector2.zero, new Vector2(600f, 380f));
        hint.alignment = TextAnchor.MiddleCenter;
        hint.color = new Color(0.75f, 0.78f, 0.85f);

        // 结果文字
        var result = MakeRect("Result", transform);
        Place(result, 400f, -540f, 600f, 90f);
        _resultText = MakeText("Text", result, string.Empty, font, 20, Vector2.zero, new Vector2(600f, 90f));
        _resultText.alignment = TextAnchor.UpperLeft;
        _resultText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 右下两个按钮
        var single = MakeButton("Btn_Single", transform, $"祈愿1次\n{SingleCost}", font,
            new Vector2(1080f, -620f), new Vector2(300f, 110f), new Color(0.95f, 0.82f, 0.05f, 0.95f));

        single.onClick.AddListener(() => Draw(SingleCost, 1));
        single.GetComponentInChildren<Text>(true).color = new Color(0.15f, 0.12f, 0.05f);

        var ten = MakeButton("Btn_Ten", transform, $"祈愿10次\n{TenCost}", font,
            new Vector2(1400f, -620f), new Vector2(300f, 110f), new Color(0.95f, 0.82f, 0.05f, 0.95f));

        ten.onClick.AddListener(() => Draw(TenCost, TenCount));
        ten.GetComponentInChildren<Text>(true).color = new Color(0.15f, 0.12f, 0.05f);

        // 关闭
        var close = MakeButton("Close", transform, "×", font,
            new Vector2(1760f, -24f), new Vector2(64f, 64f), new Color(0.30f, 0.32f, 0.38f, 0.95f));

        close.onClick.AddListener(Close);

        SelectTab(0);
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

    private static Button MakeButton(string name, Transform parent, string label, Font font,
        Vector2 position, Vector2 size, Color color)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size.x, size.y);

        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var text = MakeText("Label", rect, label, font, 22, Vector2.zero, size);
        text.color = Color.white;

        return button;
    }
}
