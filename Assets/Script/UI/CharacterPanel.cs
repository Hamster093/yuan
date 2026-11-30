using UnityEngine;
using UnityEngine.UI;

/// <summary>角色面板：展示角色信息，右侧竖排按钮用于切换装备页。</summary>
public sealed class CharacterPanel : UIPanel
{
    [SerializeField] private Button equipmentTabButton;

    [SerializeField, Tooltip("Side2：打开背包面板")]
    private Button backpackTabButton;

    [SerializeField, Tooltip("Side4：打开强化面板")]
    private Button enhanceTabButton;

    [SerializeField] private Button closeButton;

    protected override void Awake()
    {
        base.Awake();

        if (equipmentTabButton != null)
        {
            equipmentTabButton.onClick.AddListener(() => UIManager.Instance.Open("equipment"));
        }

        if (backpackTabButton != null)
        {
            backpackTabButton.onClick.AddListener(() => UIManager.Instance.Open("backpack"));
        }

        if (enhanceTabButton != null)
        {
            enhanceTabButton.onClick.AddListener(() => UIManager.Instance.Open("enhance"));
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseSelf);
        }
    }

    private void CloseSelf()
    {
        UIManager.Instance.Close(PanelId);
    }
}
