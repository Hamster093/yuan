using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 传送列表面板（id = anchormenu）。
/// 结构放在预制体里（背景/标题/关闭/滚动视图都由你调整），
/// 这里只负责：打开时把已解锁锚点填进 Content，点一行就传送。
///
/// 行是运行时生成的（数量不定），每行高 52，由 VerticalLayoutGroup 排版。
/// </summary>
public sealed class AnchorMenuPanel : UIPanel
{
    [SerializeField, Tooltip("滚动视图的 Content（挂 VerticalLayoutGroup + ContentSizeFitter）")]
    private RectTransform content;

    [SerializeField] private Button closeButton;

    [SerializeField] private Text titleText;

    [SerializeField] private Font font;

    private readonly List<GameObject> _rows = new List<GameObject>();

    protected override void Awake()
    {
        base.Awake();

        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    protected override void OnOpened()
    {
        Rebuild();
    }

    protected override void OnClosed()
    {
        Clear();
    }

    private void Rebuild()
    {
        Clear();

        if (content == null)
        {
            Debug.LogWarning("[ANCHOR] 面板没有配置 Content", this);
            return;
        }

        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 20);

        var anchors = AnchorRegistry.UnlockedAnchors();

        if (titleText != null) titleText.text = $"传送（{anchors.Count}）";

        foreach (var anchor in anchors)
        {
            AddRow(anchor);
        }
    }

    private void AddRow(TeleportAnchor anchor)
    {
        var go = new GameObject("Row_" + anchor.AnchorId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(content, false);

        var layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = 52f;
        layout.minHeight = 52f;

        var bg = go.GetComponent<Image>();
        bg.color = new Color(0.36f, 0.36f, 0.38f, 0.95f);

        var button = go.GetComponent<Button>();
        button.targetGraphic = bg;
        button.onClick.AddListener(() =>
        {
            Close();
            ScreenFader.Ensure().PlayTeleport(anchor);
        });

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(go.transform, false);

        var rect = (RectTransform)textGo.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12f, 0f);
        rect.offsetMax = new Vector2(-12f, 0f);

        var text = textGo.GetComponent<Text>();
        text.font = font;
        text.fontSize = 20;
        text.text = anchor.DisplayName;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = Color.white;
        text.raycastTarget = false;

        _rows.Add(go);
    }

    private void Clear()
    {
        foreach (var row in _rows)
        {
            if (row != null) Destroy(row);
        }

        _rows.Clear();
    }
}
