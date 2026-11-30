using UnityEngine.EventSystems;

/// <summary>
/// 物品网格的宿主：格子只负责把点击/拖拽转出来，具体行为由宿主决定。
/// 这样可以同一套网格分别用在背包、强化仓库等不同界面里。
/// </summary>
public interface IItemGridHost
{
    void ClickSlot(ItemGridView view, int index);

    /// <summary>右键：通常用来弹"装备/卸下"菜单。</summary>
    void RightClickSlot(ItemGridView view, int index, PointerEventData eventData);

    void BeginDrag(ItemGridView view, int index, PointerEventData eventData);

    void DragTo(PointerEventData eventData);

    void EndDrag();

    void DropOn(ItemGridView view, int index);
}
