using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 传送列表：运行时生成的极简浮层，列出所有已解锁锚点，点一下就传送。
/// 没有预制体依赖，靠 UiFactory 的白底样式。
/// </summary>
public static class AnchorMenu
{
    private static GameObject _root;
    private static Font _font;

    private static Font GetFont()
    {
        if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 20);

        return _font;
    }

    public static void Open(TeleportAnchor current)
    {
        Close();

        var canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("[ANCHOR] 找不到 Canvas，无法打开传送列表");
            return;
        }

        var anchors = AnchorRegistry.UnlockedAnchors();
        if (anchors.Count == 0) return;

        _root = new GameObject("AnchorMenu", typeof(RectTransform), typeof(Image));
        _root.transform.SetParent(canvas.transform, false);

        var rect = (RectTransform)_root.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(360f, 90f + anchors.Count * 56f);

        var bg = _root.GetComponent<Image>();
        bg.color = new Color(0.97f, 0.97f, 0.97f, 0.98f);

        var title = MakeText("Title", "传送", 22, new Vector2(16f, -12f), new Vector2(300f, 36f));
        title.alignment = TextAnchor.MiddleLeft;

        float y = -56f;

        foreach (var anchor in anchors)
        {
            var target = anchor;
            var label = target == current ? $"{target.DisplayName}（当前）" : target.DisplayName;

            var button = UiFactory.Button($"Btn_{target.AnchorId}", _root.transform, label, 20,
                new Vector2(16f, y), new Vector2(328f, 46f), null, GetFont(), out var buttonBg);

            buttonBg.color = target == current
                ? new Color(0.72f, 0.72f, 0.74f, 0.95f)
                : new Color(0.36f, 0.36f, 0.38f, 0.95f);

            button.onClick.AddListener(() =>
            {
                AnchorRegistry.TeleportTo(target);
                Close();
            });

            y -= 56f;
        }

        var close = UiFactory.Button("Close", _root.transform, "关闭", 18,
            new Vector2(16f, y - 4f), new Vector2(328f, 40f), null, GetFont(), out var closeBg);

        closeBg.color = new Color(0.55f, 0.56f, 0.58f, 0.95f);
        close.onClick.AddListener(Close);

        rect.sizeDelta = new Vector2(360f, 100f + anchors.Count * 56f);
    }

    public static void Close()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
    }

    private static Text MakeText(string name, string content, int size, Vector2 position, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(_root.transform, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = sizeDelta;

        var text = go.GetComponent<Text>();
        text.font = GetFont();
        text.fontSize = size;
        text.text = content;
        text.color = new Color(0.1f, 0.1f, 0.11f, 1f);
        text.raycastTarget = false;

        return text;
    }
}
