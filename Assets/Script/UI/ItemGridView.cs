using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 物品网格：按容器的格子数生成格子对象，订阅 Inventory.Changed 刷新。
/// 不轮询——内容变了才有事件，没变化时一个 Update 都不跑。
///
/// 仓库和背包都用它，只是挂的 Inventory 和格子数不同。
/// </summary>
[DisallowMultipleComponent]
public sealed class ItemGridView : MonoBehaviour
{
    [SerializeField] private Inventory inventory;

    [SerializeField, Tooltip("格子往这里生成；留空则用本物体")]
    private RectTransform content;

    [SerializeField, Tooltip("格子数量；0 = 用容器容量")]
    private int maxSlots;

    [SerializeField, Tooltip("没有图标时用的纯白贴图")]
    private Sprite fallbackSprite;

    [SerializeField, Tooltip("选中高亮圈（ui_ring）")]
    private Sprite ringSprite;

    [SerializeField, Tooltip("已装备标记：显示在格子右上角（角色头像）")]
    private Sprite badgeSprite;

    [SerializeField, Tooltip("装备栏；配了才会显示已装备标记")]
    private PlayerEquipment equipment;

    [SerializeField, Tooltip("数字用的字体；留空则从系统取一个中文字体")]
    private Font font;

    [SerializeField] private Vector2 slotSize = new Vector2(92f, 92f);

    [SerializeField] private Color slotColor = new Color(0.16f, 0.17f, 0.20f, 0.9f);

    [SerializeField] private Color countColor = Color.white;

    /// <summary>品质配色，索引 0 = 1 星。</summary>
    [SerializeField]
    private Color[] rarityColors =
    {
        new Color(0.62f, 0.66f, 0.72f),   // 1
        new Color(0.42f, 0.72f, 0.52f),   // 2
        new Color(0.38f, 0.60f, 0.88f),   // 3
        new Color(0.72f, 0.46f, 0.86f),   // 4
        new Color(0.95f, 0.72f, 0.32f),   // 5
    };

    private readonly List<ItemSlotView> _slots = new List<ItemSlotView>();
    private IItemGridHost _host;
    private bool _subscribed;

    public IItemGridHost Host => _host;

    public Inventory Inventory => inventory;

    public Sprite FallbackSprite => fallbackSprite;

    /// <summary>格子的父节点（用于运行时补滚动）。</summary>
    public RectTransform ContentRoot => content != null ? content : (RectTransform)transform;

    public int SelectedIndex { get; private set; } = -1;

    /// <summary>强制格子数量并重建（预制体里存错 maxSlots 时用）。</summary>
    public void SetMaxSlots(int count)
    {
        if (count <= 0 || count == maxSlots) return;

        maxSlots = count;

        foreach (var slot in _slots)
        {
            if (slot != null) Destroy(slot.gameObject);
        }

        _slots.Clear();
        EnsureSlots();
        Refresh();
    }

    /// <summary>
    /// 分类过滤：设了之后只显示该分类的物品，其余格子留空。
    /// 注意格子索引与库存索引不再一一对应，点击时用 <see cref="InventoryIndexAt"/> 换算。
    /// </summary>
    public void SetFilter(ItemData.Category? category)
    {
        _filter = category;
        _visible.Clear();

        if (inventory != null)
        {
            for (int i = 0; i < inventory.Stacks.Count; i++)
            {
                if (!Matches(i)) continue;
                _visible.Add(i);
            }
        }

        Refresh();
    }

    /// <summary>把界面上的第 slot 个格子换算成库存索引；空格返回 -1。</summary>
    public int InventoryIndexAt(int slot)
    {
        if (_filter == null) return slot;

        return slot >= 0 && slot < _visible.Count ? _visible[slot] : -1;
    }

    private ItemData.Category? _filter;
    private readonly List<int> _visible = new List<int>();

    private bool Matches(int inventoryIndex)
    {
        if (_filter == null) return true;

        var data = inventory != null ? inventory.GetItemData(inventoryIndex) : null;

        return data != null && data.ItemCategory == _filter.Value;
    }

    /// <summary>
    /// 运行时配置（界面在代码里搭的时候用）。配置完再调 Setup 绑定宿主。
    /// </summary>
    public void Configure(Inventory target, RectTransform contentRect, int maxSlotCount,
        Sprite fallback, Sprite ring, Font textFont, Vector2 cellSize)
    {
        inventory = target;
        content = contentRect;
        maxSlots = maxSlotCount;
        fallbackSprite = fallback;
        ringSprite = ring;
        font = textFont;
        slotSize = cellSize;
    }

    /// <summary>运行时换绑库存（沿用旧界面的网格时用，会重新订阅事件）。</summary>
    public void SetInventory(Inventory target)
    {
        if (target == inventory) return;

        if (_subscribed && inventory != null) inventory.Changed -= Refresh;

        inventory = target;

        if (_subscribed && inventory != null) inventory.Changed += Refresh;

        Refresh();
    }

    /// <summary>运行时换绑装备栏（用于显示已装备标记）。</summary>
    public void SetEquipment(PlayerEquipment source)
    {
        equipment = source;
        Refresh();
    }

    public void SetBadgeSprite(Sprite sprite)
    {
        badgeSprite = sprite;
    }

    public void Setup(IItemGridHost host)
    {
        _host = host;
        EnsureSlots();
        Refresh();

        if (!_subscribed && inventory != null)
        {
            inventory.Changed += Refresh;
            _subscribed = true;
        }
    }

    private void OnEnable()
    {
        if (!_subscribed && inventory != null)
        {
            inventory.Changed += Refresh;
            _subscribed = true;
        }

        Refresh();
    }

    private void OnDisable()
    {
        if (!_subscribed || inventory == null) return;

        inventory.Changed -= Refresh;
        _subscribed = false;
    }

    /// <summary>重建格子对象（容量变了才需要）。</summary>
    private void EnsureSlots()
    {
        int wanted = maxSlots > 0 ? maxSlots : (inventory != null ? inventory.SlotCapacity : 0);

        if (wanted <= 0) wanted = 1;
        if (wanted > 500) wanted = 500;

        var parent = content != null ? content : (RectTransform)transform;

        // 数量对得上就复用，避免每次打开面板都重建
        if (_slots.Count == wanted) return;

        foreach (var slot in _slots)
        {
            if (slot != null) Destroy(slot.gameObject);
        }

        _slots.Clear();

        for (int i = 0; i < wanted; i++)
        {
            _slots.Add(CreateSlot(parent, i));
        }
    }

    private ItemSlotView CreateSlot(RectTransform parent, int index)
    {
        var go = new GameObject($"Slot_{index:00}", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.sizeDelta = slotSize;

        var background = go.GetComponent<Image>();
        background.color = slotColor;
        background.raycastTarget = true;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(go.transform, false);

        var iconRect = (RectTransform)iconGo.transform;
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(6f, 6f);
        iconRect.offsetMax = new Vector2(-6f, -6f);

        var icon = iconGo.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.enabled = false;

        var ringGo = new GameObject("Selected", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(go.transform, false);

        var ringRect = (RectTransform)ringGo.transform;
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = new Vector2(-3f, -3f);
        ringRect.offsetMax = new Vector2(3f, 3f);

        var ring = ringGo.GetComponent<Image>();
        ring.sprite = ringSprite;
        ring.raycastTarget = false;
        ring.enabled = false;

        // 右上角「已装备」头像
        var badgeGo = new GameObject("Equipped", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(go.transform, false);

        var badgeRect = (RectTransform)badgeGo.transform;
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(1f, 1f);
        badgeRect.anchoredPosition = new Vector2(-2f, -2f);
        badgeRect.sizeDelta = new Vector2(28f, 28f);

        var badgeImage = badgeGo.GetComponent<Image>();
        badgeImage.sprite = badgeSprite;
        badgeImage.raycastTarget = false;
        badgeImage.enabled = false;

        var countGo = new GameObject("Count", typeof(RectTransform), typeof(Text));
        countGo.transform.SetParent(go.transform, false);

        var countRect = (RectTransform)countGo.transform;
        countRect.anchorMin = new Vector2(1f, 0f);
        countRect.anchorMax = new Vector2(1f, 0f);
        countRect.pivot = new Vector2(1f, 0f);
        countRect.anchoredPosition = new Vector2(-4f, 2f);
        countRect.sizeDelta = new Vector2(slotSize.x - 8f, 22f);

        var text = countGo.GetComponent<Text>();
        text.font = font != null ? font : FallbackFont();
        text.fontSize = 16;
        text.color = countColor;
        text.alignment = TextAnchor.LowerRight;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        var view = go.AddComponent<ItemSlotView>();
        view.Bind(this, index);
        view.BindParts(background, icon, ring, badgeImage, text);

        return view;
    }

    public void Refresh()
    {
        if (inventory == null) return;

        if (_filter != null)
        {
            _visible.Clear();

            for (int i = 0; i < inventory.Stacks.Count; i++)
            {
                if (Matches(i)) _visible.Add(i);
            }
        }

        EnsureSlots();

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            if (slot == null) continue;

            int source = _filter == null ? i : (i < _visible.Count ? _visible[i] : -1);

            if (source < 0)
            {
                slot.Show(null, Color.white, 0, false);
                continue;
            }

            var stack = inventory.GetStack(source);
            var data = inventory.GetItemData(source);

            if (stack == null || stack.count <= 0)
            {
                slot.Show(null, Color.white, 0, i == SelectedIndex);
                continue;
            }

            var sprite = data != null && data.Icon != null ? data.Icon : fallbackSprite;
            bool equipped = equipment != null && equipment.IsEquipped(stack.itemId);

            // 保持素材原色：品质色染色会把彩色图标冲成白色
            slot.Show(sprite, Color.white, stack.count, i == SelectedIndex, equipped, badgeSprite);
        }
    }

    private Color RarityColor(int rarity)
    {
        if (rarityColors == null || rarityColors.Length == 0) return Color.white;

        int index = Mathf.Clamp(rarity - 1, 0, rarityColors.Length - 1);

        return rarityColors[index];
    }

    public void SetSelected(int index)
    {
        SelectedIndex = index;

        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i] != null) _slots[i].SetSelected(i == index);
        }
    }

    private static Font FallbackFont()
    {
        // 没指定字体时退到系统中文字体，避免"方块字"
        return Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 16);
    }
}
