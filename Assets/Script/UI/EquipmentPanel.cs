using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 装备面板（id = equipment）：5 个槽位可点击查看详情，"更换"按钮切换装备状态（占位逻辑）。
///
/// 页签与另外三个面板保持一致：Side1~4 + Close 都按名字绑定、统一走 UIManager.Open&lt;T&gt;()，
/// 不再用序列化字段拖按钮（那种引用一断就静默失效）。
/// </summary>
public sealed class EquipmentPanel : UIPanel
{
    [Header("槽位")]
    [SerializeField] private Button[] slotButtons = new Button[5];
    [SerializeField] private Text[] slotLabels = new Text[5];

    [Header("详情")]
    [SerializeField] private Text detailTitle;
    [SerializeField] private Text detailBody;
    [SerializeField] private Button replaceButton;

    private int _selected = -1;

    private static readonly string[] SlotNames = { "护甲", "配件·一", "配件·二", "护手", "战术物品" };

    private static readonly string[] SlotDetails =
    {
        "防御力 +140\n智识 +109\n意志 +309",
        "攻击力 +96\n暴击率 +4.2%",
        "攻击力 +88\n暴击伤害 +12%",
        "敏捷 +72\n终结技充能 +18%",
        "使用后每秒回复 5% 最大生命值，持续 6 秒。",
    };

    protected override void Awake()
    {
        base.Awake();

        BindTabs();

        for (int i = 0; i < slotButtons.Length; i++)
        {
            int index = i;
            if (slotButtons[i] != null) slotButtons[i].onClick.AddListener(() => Select(index));
        }

        if (replaceButton != null) replaceButton.onClick.AddListener(ToggleEquip);
    }

    /// <summary>侧边四个页签 + 关闭：按名字找，找不到会明确报错。</summary>
    private void BindTabs()
    {
        UiFactory.BindButton(transform, "Close", Close);
        UiFactory.BindButton(transform, "Side1", () => UIManager.Open<CharacterPanel>());
        UiFactory.BindButton(transform, "Side2", () => UIManager.Open<BackpackPanel>());
        UiFactory.BindButton(transform, "Side3", () => UIManager.Open<EquipmentPanel>());
        UiFactory.BindButton(transform, "Side4", () => UIManager.Open<EnhancePanel>());
    }

    protected override void OnOpened()
    {
        if (_selected < 0) Select(0);
    }

    private void Select(int index)
    {
        _selected = index;

        if (detailTitle != null) detailTitle.text = SlotNames[index];
        if (detailBody != null) detailBody.text = SlotDetails[index];

        if (slotLabels == null) return;

        for (int i = 0; i < slotLabels.Length; i++)
        {
            if (slotLabels[i] == null) continue;

            slotLabels[i].text = i == index ? "已选中" : "";
        }
    }

    private void ToggleEquip()
    {
        if (_selected < 0) return;

        if (slotLabels != null && _selected < slotLabels.Length && slotLabels[_selected] != null)
        {
            slotLabels[_selected].text = "已装备";
        }

        if (detailBody != null)
        {
            detailBody.text = SlotDetails[_selected] + "\n\n<已装备>";
        }
    }
}
