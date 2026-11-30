using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 仓库 + 背包同屏面板。
///
/// 交互全部走事件：格子点击、拖拽、放置都是 EventSystem 回调，
/// 容器内容变化靠 Inventory.Changed，没有任何 Update 轮询。
///
/// 布局由 Tools/UI/生成背包与仓库界面 生成，这里只负责逻辑。
/// </summary>
public sealed class InventoryWindow : UIPanel
{
    [Header("两侧视图")]
    [SerializeField] private ItemGridView warehouseView;

    [SerializeField] private ItemGridView backpackView;

    [Header("文案")]
    [SerializeField, Tooltip("右侧容量显示，例如 4/40")]
    private Text capacityText;

    [Header("按钮")]
    [SerializeField] private Button closeButton;

    [SerializeField, Tooltip("删除当前选中的物品")]
    private Button trashButton;

    [SerializeField, Tooltip("把背包里的东西全部放进仓库")]
    private Button storeAllButton;

    [Header("拖拽")]
    [SerializeField, Tooltip("拖拽图标所在的层，通常是整屏")]
    private RectTransform dragLayer;

    [SerializeField, Tooltip("跟随鼠标的图标，平时隐藏")]
    private Image dragGhost;

    [Header("分类页签（占位）")]
    [SerializeField] private Button[] categoryTabs = new Button[0];

    [SerializeField] private Image[] categoryTabBackgrounds = new Image[0];

    [SerializeField] private Color tabActiveColor = new Color(0.85f, 0.85f, 0.9f, 0.95f);

    [SerializeField] private Color tabIdleColor = new Color(0.45f, 0.47f, 0.52f, 0.55f);

    [SerializeField] private bool debugLogs;

    private ItemGridView _selectedView;
    private int _selectedIndex = -1;

    private ItemGridView _dragSource;
    private int _dragIndex = -1;

    protected override void Awake()
    {
        base.Awake();

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (trashButton != null) trashButton.onClick.AddListener(DeleteSelected);
        if (storeAllButton != null) storeAllButton.onClick.AddListener(StoreAll);

        for (int i = 0; i < categoryTabs.Length; i++)
        {
            if (categoryTabs[i] == null) continue;

            int index = i;
            categoryTabs[i].onClick.AddListener(() => SelectCategory(index));
        }
    }

    private void OnEnable()
    {
        if (backpackView != null && backpackView.Inventory != null)
        {
            backpackView.Inventory.Changed += RefreshCapacity;
        }

        if (warehouseView != null && warehouseView.Inventory != null)
        {
            warehouseView.Inventory.Changed += RefreshCapacity;
        }
    }

    private void OnDisable()
    {
        if (backpackView != null && backpackView.Inventory != null)
        {
            backpackView.Inventory.Changed -= RefreshCapacity;
        }

        if (warehouseView != null && warehouseView.Inventory != null)
        {
            warehouseView.Inventory.Changed -= RefreshCapacity;
        }
    }

    protected override void OnOpened()
    {
        BindViews();
        RefreshCapacity();

        if (debugLogs) Debug.Log("[BAG] 打开仓库/背包");
    }

    protected override void OnClosed()
    {
        ClearSelection();
        CancelDrag();
    }

    private void BindViews()
    {
        if (warehouseView != null) warehouseView.Setup(this);
        if (backpackView != null) backpackView.Setup(this);
    }

    // ---------------------------------------------------------------- 选中

    public void ClickSlot(ItemGridView view, int index)
    {
        if (view == null || view.Inventory == null) return;

        if (view.Inventory.GetStack(index) == null)
        {
            ClearSelection();
            return;
        }

        Select(view, index);
    }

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

    // ---------------------------------------------------------------- 按钮

    /// <summary>删除当前高亮选中的那一格，删除后列表自动补位。</summary>
    public void DeleteSelected()
    {
        if (_selectedView == null || _selectedIndex < 0) return;

        var inventory = _selectedView.Inventory;
        int index = _selectedIndex;

        ClearSelection();

        if (inventory != null) inventory.RemoveAt(index);

        RefreshCapacity();
    }

    /// <summary>一键存放：把背包里的所有物品搬进仓库。</summary>
    public void StoreAll()
    {
        if (backpackView == null || warehouseView == null) return;

        var from = backpackView.Inventory;
        var to = warehouseView.Inventory;
        if (from == null || to == null) return;

        ClearSelection();

        // 从后往前搬，避免搬走一个就把后面的索引顶前
        for (int i = from.Stacks.Count - 1; i >= 0; i--)
        {
            if (from.MoveTo(to, i)) continue;

            // 搬不动：仓库满了且无法合并，直接停
            if (to.FreeSlots <= 0) break;
        }

        RefreshCapacity();

        if (debugLogs) Debug.Log($"[BAG] 一键存放完成，仓库 {to.SlotCount}/{to.SlotCapacity}，背包 {from.SlotCount}/{from.SlotCapacity}");
    }

    /// <summary>分类页签目前是占位：只切高亮，不做筛选。</summary>
    private void SelectCategory(int index)
    {
        for (int i = 0; i < categoryTabBackgrounds.Length; i++)
        {
            if (categoryTabBackgrounds[i] == null) continue;

            categoryTabBackgrounds[i].color = i == index ? tabActiveColor : tabIdleColor;
        }

        if (debugLogs) Debug.Log($"[BAG] 分类页签 {index}（占位，未接筛选）");
    }

    // ---------------------------------------------------------------- 拖拽

    public void BeginDrag(ItemGridView view, int index, PointerEventData eventData)
    {
        if (view == null || view.Inventory == null) return;

        var stack = view.Inventory.GetStack(index);
        if (stack == null) return;

        _dragSource = view;
        _dragIndex = index;

        Select(view, index);

        if (dragGhost == null) return;

        var data = view.Inventory.GetItemData(index);

        dragGhost.sprite = data != null && data.Icon != null ? data.Icon : view.FallbackSprite;
        dragGhost.color = Color.white;
        dragGhost.enabled = true;
        dragGhost.transform.SetAsLastSibling();

        MoveGhost(eventData);
    }

    public void DragTo(PointerEventData eventData)
    {
        if (dragGhost != null && dragGhost.enabled) MoveGhost(eventData);
    }

    public void EndDrag()
    {
        CancelDrag();
    }

    /// <summary>松手落在某个格子上。</summary>
    public void DropOn(ItemGridView targetView, int targetIndex)
    {
        if (_dragSource == null) return;

        if (targetView == _dragSource && targetIndex == _dragIndex)
        {
            CancelDrag();
            return;
        }

        if (targetView == null || targetView.Inventory == null)
        {
            CancelDrag();
            return;
        }

        var source = _dragSource;
        int index = _dragIndex;

        CancelDrag();
        ClearSelection();

        source.Inventory.MoveTo(targetView.Inventory, index);

        RefreshCapacity();
    }

    private void CancelDrag()
    {
        _dragSource = null;
        _dragIndex = -1;

        if (dragGhost != null) dragGhost.enabled = false;
    }

    private void MoveGhost(PointerEventData eventData)
    {
        if (dragGhost == null || dragLayer == null) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dragLayer, eventData.position, eventData.pressEventCamera, out var local))
        {
            dragGhost.rectTransform.anchoredPosition = local;
        }
    }

    // ---------------------------------------------------------------- 文案

    private void RefreshCapacity()
    {
        if (capacityText == null) return;

        var bag = backpackView != null ? backpackView.Inventory : null;

        capacityText.text = bag != null
            ? $"{bag.SlotCount}/{bag.SlotCapacity}"
            : "-/-";
    }
}
