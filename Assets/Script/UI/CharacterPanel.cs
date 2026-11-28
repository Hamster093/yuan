using UnityEngine;
using UnityEngine.UI;

/// <summary>角色面板：展示角色信息，右侧竖排按钮用于切换装备页。</summary>
public sealed class CharacterPanel : UIPanel
{
    [SerializeField] private Button equipmentTabButton;
    [SerializeField] private Button closeButton;

    protected override void Awake()
    {
        base.Awake();

        if (equipmentTabButton != null)
        {
            equipmentTabButton.onClick.AddListener(() => UIManager.Instance.Open("equipment"));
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
