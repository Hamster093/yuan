using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成传送列表面板预制体（带滚动视图），放进场景并登记到 UIManager。
///
/// 菜单：Tools/UI/生成传送列表面板
/// </summary>
public static class AnchorMenuPanelSetupMenu
{
    const string PrefabPath = "Assets/UI/AnchorMenuPanel.prefab";
    const string SpriteFolder = "Assets/UI/Sprites";
    const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    [MenuItem("Tools/UI/生成传送列表面板", false, 92)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("传送面板", "请先退出 Play 模式", "好");
            return;
        }

        var white = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ui_white.png");
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        // 临时在场景里搭，再存成预制体
        var canvasGo = new GameObject("AnchorMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = canvasGo.AddComponent<AnchorMenuPanel>();

        // 背景
        var bg = CreateRect("Background", canvasGo.transform);
        Stretch(bg);
        var bgImage = bg.gameObject.AddComponent<Image>();
        bgImage.sprite = white;
        bgImage.color = new Color(0.12f, 0.13f, 0.15f, 0.75f);

        // 窗口
        var window = CreateRect("Window", canvasGo.transform);
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(560f, 640f);

        var windowBg = window.gameObject.AddComponent<Image>();
        windowBg.sprite = white;
        windowBg.color = new Color(0.97f, 0.97f, 0.97f, 0.98f);

        var title = CreateText("Title", window, "传送", 30, TextAnchor.MiddleLeft, font);
        Place((RectTransform)title.transform, 24f, -16f, 360f, 44f);

        var close = CreateButton("Close", window, "×", font, white, new Vector2(492f, -14f), new Vector2(48f, 48f));
        var closeBg = close.GetComponent<Image>();
        closeBg.color = new Color(0.36f, 0.36f, 0.38f, 0.95f);

        // 滚动视图
        var scrollGo = CreateRect("Scroll", window);
        Place(scrollGo, 24f, -76f, 512f, 520f);

        var viewport = CreateRect("Viewport", scrollGo);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var layoutGroup = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layoutGroup.spacing = 8f;
        layoutGroup.padding = new RectOffset(4, 4, 4, 4);
        layoutGroup.childControlHeight = false;
        layoutGroup.childControlWidth = true;
        layoutGroup.childForceExpandHeight = false;

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        // 接线
        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = "anchormenu";
        so.FindProperty("fullscreen").boolValue = true;
        so.FindProperty("startHidden").boolValue = true;
        so.FindProperty("content").objectReferenceValue = content;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("font").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 存预制体
        var prefab = PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabPath);
        Object.DestroyImmediate(canvasGo);

        // 放进场景
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        var parent = uiRoot != null ? uiRoot.transform : null;
        PrefabUtility.InstantiatePrefab(prefab, parent);

        RegisterToManager(prefab);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log($"[ANCHOR] 传送面板已生成：{PrefabPath}（滚动视图 + 行高 52），并放进场景。");
    }

    static void RegisterToManager(GameObject prefab)
    {
        var manager = Object.FindObjectOfType<UIManager>(true);
        if (manager == null) return;

        var component = prefab.GetComponent<UIPanel>();
        if (component == null) return;

        var so = new SerializedObject(manager);
        var list = so.FindProperty("panelPrefabs");

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == component) return;
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = component;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);
    }

    // ---------------------------------------------------------------- 基础件

    static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        return (RectTransform)go.transform;
    }

    static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Text CreateText(string name, Transform parent, string content, int size, TextAnchor anchor, Font font)
    {
        var rect = CreateRect(name, parent);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = new Color(0.1f, 0.1f, 0.11f, 1f);
        text.raycastTarget = false;

        return text;
    }

    static Button CreateButton(string name, Transform parent, string label, Font font, Sprite sprite,
        Vector2 position, Vector2 size)
    {
        var rect = CreateRect(name, parent);
        Place(rect, position.x, position.y, size.x, size.y);

        var bg = rect.gameObject.AddComponent<Image>();
        bg.sprite = sprite;
        bg.color = new Color(0.36f, 0.36f, 0.38f, 0.95f);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;

        var text = CreateText("Label", rect, label, 24, TextAnchor.MiddleCenter, font);
        text.color = Color.white;
        Stretch((RectTransform)text.transform);

        return button;
    }
}
