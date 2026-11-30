using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 白底风格 UI 的小工具集：面板/文字/按钮/网格。
/// 配色与 CharacterPanel 保持一致（底图近白、正文近黑、按钮灰、强调黄）。
/// </summary>
public static class UiFactory
{
    public static readonly Color Background = new Color(0.97f, 0.97f, 0.97f, 0.97f);
    public static readonly Color Ink = new Color(0.10f, 0.10f, 0.11f, 1f);
    public static readonly Color Sub = new Color(0.45f, 0.46f, 0.48f, 1f);
    public static readonly Color ButtonColor = new Color(0.36f, 0.36f, 0.38f, 1f);
    public static readonly Color PanelColor = new Color(0.90f, 0.90f, 0.91f, 1f);
    public static readonly Color CellColor = new Color(0.84f, 0.85f, 0.87f, 1f);
    public static readonly Color Accent = new Color(0.95f, 0.82f, 0.05f, 1f);

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        return (RectTransform)go.transform;
    }

    public static RectTransform Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);

        return rect;
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color color)
    {
        var rect = Rect(name, parent);
        Place(rect, x, y, w, h);

        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;

        return image;
    }

    public static Text Text(string name, Transform parent, string content, int size, TextAnchor anchor,
        Font font, Color color)
    {
        var rect = Rect(name, parent);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    public static Button Button(string name, Transform parent, string label, int fontSize,
        Vector2 position, Vector2 size, Sprite sprite, Font font, out Image background)
    {
        var rect = Rect(name, parent);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        background = rect.gameObject.AddComponent<Image>();
        background.sprite = sprite;
        background.color = ButtonColor;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;

        var text = Text("Label", rect, label, fontSize, TextAnchor.MiddleCenter, font, Color.white);
        Stretch((RectTransform)text.transform);

        return button;
    }

    /// <summary>建一个可上下滚动的网格区域，返回内容节点与网格组件。</summary>
    public static ItemGridView GridScroll(string name, Transform parent, RectTransform place,
        Inventory inventory, int columns, float cell, Sprite white, Sprite ring, Font font)
    {
        var area = Rect(name, parent);
        Place(area, place.anchoredPosition.x, place.anchoredPosition.y, place.sizeDelta.x, place.sizeDelta.y);

        var bg = area.gameObject.AddComponent<Image>();
        bg.sprite = white;
        bg.color = CellColor;

        var viewport = Rect("Viewport", area);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = GridContent(viewport, columns, cell);

        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        return Attach(area.gameObject, content, inventory, 0, cell, white, ring, font);
    }

    /// <summary>固定网格（不滚动），用于背包这种固定 40 格。</summary>
    public static ItemGridView GridFixed(string name, Transform parent, RectTransform place,
        Inventory inventory, int columns, float cell, Sprite white, Sprite ring, Font font)
    {
        var area = Rect(name, parent);
        Place(area, place.anchoredPosition.x, place.anchoredPosition.y, place.sizeDelta.x, place.sizeDelta.y);
        area.gameObject.AddComponent<RectMask2D>();

        var content = GridContent(area, columns, cell);

        return Attach(area.gameObject, content, inventory, 0, cell, white, ring, font);
    }

    private static RectTransform GridContent(RectTransform parent, int columns, float cell)
    {
        var content = Rect("Content", parent);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var layout = content.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(cell, cell);
        layout.spacing = new Vector2(6f, 6f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Mathf.Max(1, columns);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.padding = new RectOffset(4, 4, 4, 4);

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return content;
    }

    private static ItemGridView Attach(GameObject host, RectTransform content, Inventory inventory,
        int maxSlots, float cell, Sprite white, Sprite ring, Font font)
    {
        var grid = host.AddComponent<ItemGridView>();
        grid.Configure(inventory, content, maxSlots, white, ring, font, new Vector2(cell, cell));

        return grid;
    }

    /// <summary>按名字找按钮并注册回调（递归查找，找不到会报错而不是静默失败）。</summary>
    public static void BindButton(Transform root, string childName, UnityEngine.Events.UnityAction action)
    {
        if (root == null) return;

        var button = FindButton(root, childName);
        if (button == null)
        {
            Debug.LogError($"[UI] {root.name} 下找不到按钮 {childName}，这个入口会失效", root);
            return;
        }

        button.onClick.AddListener(action);
    }

    private static Button FindButton(Transform node, string childName)
    {
        if (node.name == childName)
        {
            var self = node.GetComponent<Button>();
            if (self != null) return self;
        }

        for (int i = 0; i < node.childCount; i++)
        {
            var found = FindButton(node.GetChild(i), childName);
            if (found != null) return found;
        }

        return null;
    }
}