using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成右下提示预制体：
///   Assets/Resources/UI/Toast/FloatingToast.prefab
///   Assets/Resources/UI/Toast/ToastRow.prefab
/// 菜单位置：Tools/UI/生成右下提示预制体
/// </summary>
public static class FloatingToastPrefabBuilder
{
    private const string Folder = "Assets/Resources/UI/Toast";
    private const string PanelPath = Folder + "/FloatingToast.prefab";
    private const string RowPath = Folder + "/ToastRow.prefab";
    private const string FontPath = "Assets/UI/Fonts/SimHei.ttf";
    private const string GoldIconPath = "UI/gold_icon";

    [MenuItem("Tools/UI/生成右下提示预制体")]
    public static void BuildWithDialog()
    {
        if (!Build()) return;

        EditorUtility.DisplayDialog("右下提示", "已生成：\n" + PanelPath + "\n" + RowPath, "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
    }

    private static bool Build()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            Debug.LogError($"[TOAST] 找不到字体：{FontPath}");
            return false;
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/UI");
        EnsureFolder(Folder);

        BuildRow(font);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildPanel(font);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return true;
    }

    private static void BuildRow(Font font)
    {
        var root = NewRect("ToastRow", null, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 56f));

        var background = root.gameObject.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0f);
        background.raycastTarget = false;

        var iconRect = NewRect("Icon", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(34f, 34f));
        var icon = iconRect.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var labelRect = NewRect("Label", root, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        labelRect.offsetMin = new Vector2(52f, 4f);
        labelRect.offsetMax = new Vector2(-10f, -4f);

        var label = labelRect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = 18;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = Color.white;
        label.raycastTarget = false;
        label.supportRichText = true;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;

        var row = root.gameObject.AddComponent<ToastRow>();
        row.icon = icon;
        row.label = label;

        PrefabUtility.SaveAsPrefabAsset(root.gameObject, RowPath);
        Object.DestroyImmediate(root.gameObject);
    }

    private static void BuildPanel(Font font)
    {
        var root = new GameObject("FloatingToast");

        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(root.transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootRect = NewRect("Root", canvasGo.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-40f, -180f), new Vector2(300f, 400f));

        var toast = root.AddComponent<FloatingToast>();
        toast.canvas = canvas;
        toast.root = rootRect;
        toast.rowPrefab = AssetDatabase.LoadAssetAtPath<ToastRow>(RowPath);
        toast.font = font;
        toast.goldIcon = Resources.Load<Sprite>(GoldIconPath);

        PrefabUtility.SaveAsPrefabAsset(root, PanelPath);
        Object.DestroyImmediate(root);
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        return rect;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
