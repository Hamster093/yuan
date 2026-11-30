using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把 PlayerEquipment 的装备显示到面板槽位上。
/// 按名字找槽位：WeaponSlot（武器）+ EquipSlot1~EquipSlot5（五个部位）。
///
/// CharacterPanel 和 EquipmentPanel 共用这一个组件：
/// 谁挂了它，谁的槽位就会随装备变化自动刷新（订阅 PlayerEquipment.Changed，无轮询）。
/// </summary>
[DisallowMultipleComponent]
public sealed class EquipmentSlotsView : MonoBehaviour
{
    [SerializeField, Tooltip("装备栏；留空会自动在场景里找")]
    private PlayerEquipment equipment;

    [SerializeField, Tooltip("武器槽的 Image；留空按名字 WeaponSlot 找")]
    private Image weaponSlot;

    [SerializeField, Tooltip("五个部位槽的 Image；留空按名字 EquipSlot1~5 找")]
    private Image[] equipSlots = new Image[5];

    [SerializeField, Tooltip("没装备时把槽位图隐藏（避免显示白块）")]
    private bool hideWhenEmpty = true;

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

        if (weaponSlot == null) weaponSlot = FindImage("WeaponSlot", "武器");

        if (equipSlots == null || equipSlots.Length < 5) equipSlots = new Image[5];

        // 两套命名都兼容：CharacterPanel 用 EquipSlot1~5，EquipmentPanel 用 hujia / shipinN
        string[][] candidates =
        {
            new[] { "EquipSlot1", "hujia_Image" },
            new[] { "EquipSlot2", "shipin1_Image" },
            new[] { "EquipSlot3", "shipin2_Image" },
            new[] { "EquipSlot4", "shipin3_Image" },
            new[] { "EquipSlot5", "shipin4_Image" },
        };

        for (int i = 0; i < 5; i++)
        {
            if (equipSlots[i] != null) continue;

            equipSlots[i] = FindImage(candidates[i]);
        }
    }

    private Image FindImage(params string[] nodeNames)
    {
        foreach (var nodeName in nodeNames)
        {
            foreach (var image in GetComponentsInChildren<Image>(true))
            {
                if (image.name == nodeName) return image;
            }
        }

        return null;
    }

    /// <summary>刷新所有槽位显示。</summary>
    public void Refresh()
    {
        if (equipment == null) return;

        Apply(weaponSlot, equipment.GetEquipped(PlayerEquipment.Slot.Weapon));

        for (int i = 0; i < 5; i++)
        {
            Apply(equipSlots[i], equipment.GetEquipped((PlayerEquipment.Slot)((int)PlayerEquipment.Slot.Slot1 + i)));
        }
    }

    private void Apply(Image slot, ItemData item)
    {
        if (slot == null) return;

        if (item == null)
        {
            if (hideWhenEmpty) slot.enabled = false;
            else slot.sprite = null;

            return;
        }

        slot.sprite = item.Icon;
        slot.enabled = item.Icon != null;
        slot.preserveAspect = true;
    }
}
