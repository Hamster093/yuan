using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 寻访（抽卡）面板。
///
/// 布局两种来源：
///   1. 预制体里已有 Background 等节点 → 只按名字绑引用（你自己在预制体里调布局）
///   2. 什么都没有 → BuildForEditor() 现搭一套（菜单 Tools/UI/烘焙寻访与商店面板 用它烘预制体）
///
/// 消耗：单抽 160 金币，十连 1600 金币。
/// </summary>
public sealed class GachaPanel : UIPanel
{
    private const int SingleCost = 160;
    private const int TenCost = 1600;
    private const int TenCount = 10;

    private static readonly Color Paper = new Color(0.97f, 0.97f, 0.97f, 0.98f);
    private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f, 1f);
    private static readonly Color Accent = new Color(0.95f, 0.80f, 0.20f, 1f);
    private static readonly Color TabIdle = new Color(0.86f, 0.87f, 0.89f, 1f);

    [SerializeField] private ItemDatabase database;

    [SerializeField, Tooltip("抽到后授予的角色 id（留空则不授角色）")]
    private string grantCharacterId = "character_shorekeeper";

    [SerializeField, Tooltip("界面字体；烘焙预制体时必须指向字体资产，否则文字不可见")]
    private Font font;

    /// <summary>优先用序列化的字体资产（能存进预制体），没有才退回系统字体。</summary>
    private Font ResolveFont()
    {
        if (font != null) return font;

        font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);
        return font;
    }

    private Text _goldText;
    private Text _resultText;
    private readonly Button[] _tabs = new Button[4];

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

        if (string.IsNullOrEmpty(grantCharacterId) || grantCharacterId == "character_lancer")
        {
            grantCharacterId = "character_shorekeeper";
        }

        RefreshGold();
        SelectTab(0);
    }

    protected override void OnOpened()
    {
        RefreshGold();
        SetResult(string.Empty);
    }

    // ---------------------------------------------------------------- 绑定已有层级

    private void BindExisting()
    {
        _goldText = FindText("Amount");
        _resultText = FindText("Result");

        for (int i = 0; i < 4; i++)
        {
            var node = FindDeep(transform, $"Tab_{i}");
            if (node == null) continue;

            var button = node.GetComponent<Button>();
            if (button == null) continue;

            int index = i;
            button.onClick.AddListener(() => SelectTab(index));
            _tabs[i] = button;
        }

        bool single = BindButton("Btn_Single", () => Draw(SingleCost, 1));
        bool ten = BindButton("Btn_Ten", () => Draw(TenCost, TenCount));
        bool close = BindButton("Close", Close);

        Debug.Log($"[GACHA] 绑定完成：金币文本={(_goldText != null)} 单抽={single} 十连={ten} 关闭={close}", this);

        if (!single) Debug.LogError("[GACHA] 没找到 Btn_Single，按钮点了不会有反应（节点名被改过？）", this);
    }

    private bool BindButton(string nodeName, UnityEngine.Events.UnityAction action)
    {
        var node = FindDeep(transform, nodeName);
        if (node == null) return false;

        var button = node.GetComponent<Button>();
        if (button == null) return false;

        button.onClick.AddListener(action);

        return true;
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

    // ---------------------------------------------------------------- 抽卡

    private void Draw(int cost, int count)
    {
        var wallet = FindObjectOfType<PlayerWallet>(true);

        if (wallet == null)
        {
            SetResult("找不到钱包");
            Debug.LogWarning("[GACHA] 场景里没有 PlayerWallet，无法扣费", this);
            return;
        }

        int before = wallet.Gold;

        if (!wallet.TrySpend(cost))
        {
            SetResult($"金币不足（需要 {cost}）");
            FloatingToast.Show("金币不足");
            Debug.LogWarning($"[GACHA] 扣费失败：需要 {cost}，当前 {before}", wallet);
            return;
        }

        Debug.Log($"[GACHA] 扣费 {cost}：{before} → {wallet.Gold}（钱包={wallet.name}）", wallet);

        var rewards = RollRewards(count);
        var backpack = WorldState.FindInventory("BackpackInventory");

        if (backpack != null)
        {
            foreach (var item in rewards) backpack.Add(item, 1);
        }

        QuestEvents.Gacha(count);

        // 抽到角色 + 播放演出
        if (!string.IsNullOrEmpty(grantCharacterId)) CharacterRoster.Grant(grantCharacterId);

        var resultText = BuildResultText(rewards);

        GachaCinematic.Play(() =>
        {
            SetResult(resultText);
            FloatingToast.Show($"祈愿 {count} 次，消耗 {cost} 金币");
            RefreshGold();
        });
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

    private void SelectTab(int index)
    {
        for (int i = 0; i < _tabs.Length; i++)
        {
            if (_tabs[i] == null) continue;

            var image = _tabs[i].targetGraphic as Image;
            if (image == null) continue;

            image.color = i == index ? Accent : TabIdle;
        }
    }

    // ---------------------------------------------------------------- 搭界面（烘预制体用）

    /// <summary>白底布局。菜单会调用它把层级烘进预制体。</summary>
    public void BuildForEditor()
    {
        var font = ResolveFont();

        var bg = MakeRect("Background", transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = Paper;

        for (int i = 0; i < 4; i++)
        {
            var tab = MakeButton($"Tab_{i}", transform, $"卡池 {i + 1}", font,
                new Vector2(340f + i * 190f, -24f), new Vector2(180f, 64f), TabIdle, Ink);

            int index = i;
            tab.onClick.AddListener(() => SelectTab(index));
            _tabs[i] = tab;
        }

        var goldBox = MakeRect("GoldBox", transform);
        Place(goldBox, 1500f, -26f, 240f, 44f);

        var goldIcon = MakeRect("Icon", goldBox);
        Place(goldIcon, 0f, 0f, 44f, 44f);
        var iconImage = goldIcon.gameObject.AddComponent<Image>();
        iconImage.sprite = Resources.Load<Sprite>("UI/gold_icon");
        iconImage.preserveAspect = true;
        iconImage.color = iconImage.sprite != null ? Color.white : Accent;

        _goldText = MakeText("Amount", goldBox, "0", font, 24, new Vector2(52f, 0f), new Vector2(180f, 44f));
        _goldText.alignment = TextAnchor.MiddleLeft;
        _goldText.color = Ink;

        var center = MakeRect("Illustration", transform);
        Place(center, 460f, -150f, 1000f, 620f);
        center.gameObject.AddComponent<Image>().color = new Color(0.90f, 0.91f, 0.93f, 1f);

        var hint = MakeText("Hint", center, "卡池插图占位（替换成你的立绘/背景）", font, 26,
            Vector2.zero, new Vector2(1000f, 620f));
        hint.alignment = TextAnchor.MiddleCenter;
        hint.color = new Color(0.55f, 0.57f, 0.60f);

        var resultBox = MakeRect("Result", transform);
        Place(resultBox, 460f, -790f, 1000f, 70f);
        _resultText = resultBox.gameObject.AddComponent<Text>();
        _resultText.font = font;
        _resultText.fontSize = 20;
        _resultText.color = Ink;
        _resultText.alignment = TextAnchor.UpperLeft;
        _resultText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _resultText.raycastTarget = false;

        MakeButton("Btn_Single", transform, $"祈愿1次\n{SingleCost}", font,
            new Vector2(1180f, -880f), new Vector2(300f, 110f), Accent, Ink)
            .onClick.AddListener(() => Draw(SingleCost, 1));

        MakeButton("Btn_Ten", transform, $"祈愿10次\n{TenCost}", font,
            new Vector2(1510f, -880f), new Vector2(300f, 110f), Accent, Ink)
            .onClick.AddListener(() => Draw(TenCost, TenCount));

        MakeButton("Close", transform, "×", font,
            new Vector2(1830f, -26f), new Vector2(64f, 64f), TabIdle, Ink)
            .onClick.AddListener(Close);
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
        Vector2 position, Vector2 size2)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size2.x, size2.y);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.color = Ink;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        return text;
    }

    private static Button MakeButton(string name, Transform parent, string label, Font font,
        Vector2 position, Vector2 size, Color background, Color textColor)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size.x, size.y);

        var image = rect.gameObject.AddComponent<Image>();
        image.color = background;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var text = MakeText("Label", rect, label, font, 22, Vector2.zero, size);
        text.color = textColor;

        return button;
    }
}
