using UnityEngine;
using UnityEngine.UI;

/// <summary>最简单的面板：一个标题 + 关闭按钮，用于寻访 / 商店这类还没做内容的入口。</summary>
public sealed class SimplePanel : UIPanel
{
    [SerializeField] private Button closeButton;

    protected override void Awake()
    {
        base.Awake();

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(() => UIManager.Instance.Close(PanelId));
        }
    }
}
