using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把 PlayerEquipment 的装备显示到面板槽位上。
///
/// 槽位按「容器」处理：容器本身是底图（不要改它），真正的物品图是容器下的子 Image。
/// 子图不存在时会自动创建一个（EquipmentPanel 的 Slot3 就缺图）。
///
/// 两套命名都兼容：
///   CharacterPanel：WeaponSlot + EquipSlot1~5
///   EquipmentPanel：Slot0~Slot4
/// </summary>
[DisallowMultipleComponent]
public sealed class EquipmentSlotsView : MonoBehaviour
{
    [SerializeField, Tooltip("装备栏；留空自动找")]
    private PlayerEquipment equipment;

    [SerializeField, Tooltip("没装备时隐藏物品图（底图保留）")]
    private bool hideWhenEmpty = true;

    private Image _weaponIcon;
    private readonly Image[] _slotIcons = new Image[5];

    private static readonly string[] CharacterSlots = { "EquipSlot1", "EquipSlot2", "EquipSlot3", "EquipSlot4", "EquipSlot5" };
    private static readonly string[] EquipmentSlots = { "Slot0", "Slot1", "Slot2", "Slot3", "Slot4" };

    private void Awake()
    {
        Resolve();
    }

    private void OnEnable()
    {
        if (equipment != null) equipment.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (equipment != null) equipment.Changed -= Refresh;
    }

    private void Resolve()
    {
        if (equipment == null) equipment = FindObjectOfType<PlayerEquipment>(true);

        var weaponContainer = FindDeep(transform, "WeaponSlot");
        if (weaponContainer != null) _weaponIcon = EnsureIcon(weaponContainer);

        // 先试 CharacterPanel 的命名，再试 EquipmentPanel 的
        for (int i = 0; i < 5; i++)
        {
            var container = FindDeep(transform, CharacterSlots[i]);
            if (container == null) container = FindDeep(transform, EquipmentSlots[i]);
            if (container == null) continue;

            _slotIcons[i] = EnsureIcon(container);
        }
    }

    /// <summary>取容器下的物品图；没有就建一个铺满容器的子 Image。</summary>
    private static Image EnsureIcon(Transform container)
    {
        var existing = container.Find("ItemIcon");
        if (existing != null)
        {
            var image = existing.GetComponent<Image>();
            if (image != null) return image;
        }

        var go = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(container, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(4f, 4f);
        rect.offsetMax = new Vector2(-4f, -4f);

        var icon = go.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.enabled = false;

        return icon;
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

    /// <summary>刷新所有槽位显示。</summary>
    public void Refresh()
    {
        if (equipment == null) return;

        Apply(_weaponIcon, equipment.GetEquipped(PlayerEquipment.Slot.Weapon));

        for (int i = 0; i < 5; i++)
        {
            Apply(_slotIcons[i], equipment.GetEquipped((PlayerEquipment.Slot)((int)PlayerEquipment.Slot.Slot1 + i)));
        }
    }

    private void Apply(Image icon, ItemData item)
    {
        if (icon == null) return;

        if (item == null || item.Icon == null)
        {
            if (hideWhenEmpty) icon.enabled = false;
            else icon.sprite = null;

            return;
        }

        icon.sprite = item.Icon;
        icon.enabled = true;
    }
}
