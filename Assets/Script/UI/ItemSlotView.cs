using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个物品格子：显示图标/数量/选中圈/已装备头像，并把左右键点击与拖拽转发给宿主。
/// 自己不存数据、不查背包，只负责「这一格长什么样」。
/// </summary>
public sealed class ItemSlotView : MonoBehaviour,
    IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private Image selectionRing;
    [SerializeField] private Image equippedBadge;
    [SerializeField] private Text countText;

    public int Index { get; private set; } = -1;

    public ItemGridView Owner { get; private set; }

    public void Bind(ItemGridView owner, int index)
    {
        Owner = owner;
        Index = index;
    }

    /// <summary>运行时创建的格子用它接线（编辑器里则是序列化赋值）。</summary>
    public void BindParts(Image backgroundImage, Image iconImage, Image ring, Image badge, Text text)
    {
        background = backgroundImage;
        icon = iconImage;
        selectionRing = ring;
        equippedBadge = badge;
        countText = text;
    }

    /// <summary>刷新显示。count ≤ 0 表示空格子。</summary>
    public void Show(Sprite sprite, Color color, int count, bool selected, bool equipped = false, Sprite badge = null)
    {
        if (icon != null)
        {
            icon.enabled = count > 0;
            icon.sprite = sprite;
            icon.color = color;
        }

        if (countText != null)
        {
            countText.enabled = count > 0;
            countText.text = count > 0 ? FormatCount(count) : string.Empty;
        }

        if (equippedBadge != null)
        {
            equippedBadge.enabled = equipped && count > 0;
            if (badge != null) equippedBadge.sprite = badge;
        }

        SetSelected(selected);
    }

    public void SetSelected(bool selected)
    {
        if (selectionRing != null) selectionRing.enabled = selected;
    }

    /// <summary>万为单位，和参考图一致（27700 → 2.77万）。</summary>
    public static string FormatCount(int count)
    {
        if (count < 10000) return count.ToString();

        float wan = count / 10000f;

        return wan >= 100f ? $"{wan:0}万" : $"{wan:0.##}万";
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            Owner?.Host?.RightClickSlot(Owner, Index, eventData);
            return;
        }

        Owner?.Host?.ClickSlot(Owner, Index);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Owner?.Host?.BeginDrag(Owner, Index, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        Owner?.Host?.DragTo(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        Owner?.Host?.EndDrag();
    }

    public void OnDrop(PointerEventData eventData)
    {
        Owner?.Host?.DropOn(Owner, Index);
    }
}
