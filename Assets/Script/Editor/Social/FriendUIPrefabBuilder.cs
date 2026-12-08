using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 生成好友界面的预制体（Assets/Resources/UI/Social）。
///
/// 菜单：
///   Tools/社交/生成好友界面预制体
///   Tools/社交/在当前场景放置好友面板（预览）
///
/// 生成后可以直接在 Prefab Mode 里微调布局/颜色/字体，运行时脚本只负责填数据。
/// </summary>
public static class FriendUIPrefabBuilder
{
    private const string RootFolder = "Assets/Resources/UI/Social";
    private const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    private const string FriendRowPath = RootFolder + "/FriendRow.prefab";
    private const string RequestRowPath = RootFolder + "/FriendRequestRow.prefab";
    private const string ChatPath = RootFolder + "/PrivateChatWindow.prefab";
    private const string PanelPath = RootFolder + "/FriendPanel.prefab";

    private static Font _font;

    [MenuItem("Tools/社交/生成好友界面预制体")]
    public static void BuildAllWithDialog()
    {
        if (!BuildAll())
        {
            EditorUtility.DisplayDialog("好友 UI", "生成失败：请检查 Console（常见原因是 SimHei.ttf 路径）。", "好");
            return;
        }

        EditorUtility.DisplayDialog("好友 UI", "预制体已生成到：\n" + RootFolder, "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
    }

    [MenuItem("Tools/社交/在当前场景放置好友面板（预览）")]
    public static void PlacePreview()
    {
        // 已经生成过就用现有预制体，避免覆盖你在 Prefab Mode 里的微调
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);

        if (prefab == null)
        {
            if (!BuildAll()) return;
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
        }

        if (prefab == null) return;

        var canvas = FindPreviewCanvas();
        EnsureEventSystem();

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        Undo.RegisterCreatedObjectUndo(instance, "Place Friend Panel");

        var panel = instance.GetComponent<FriendPanel>();
        if (panel != null) panel.previewMode = true;

        Selection.activeGameObject = instance;

        EditorUtility.DisplayDialog("好友 UI", "已放到当前场景（预览模式）。\n进入 Play 后按 F2 打开。", "好");
    }

    private static Canvas FindPreviewCanvas()
    {
        var existing = GameObject.Find("[FriendPanelPreviewCanvas]");

        if (existing != null)
        {
            var existingCanvas = existing.GetComponent<Canvas>();
            if (existingCanvas != null) return existingCanvas;
        }

        var canvasGo = new GameObject("[FriendPanelPreviewCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Friend Canvas");

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    // ---------------------------------------------------------------- build

    private static bool BuildAll()
    {
        _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        if (_font == null)
        {
            Debug.LogError($"[FriendUI] 找不到中文字体：{FontPath}");
            return false;
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/UI");
        EnsureFolder(RootFolder);

        BuildFriendRow();
        BuildRequestRow();
        BuildChatWindow();
        BuildPanel();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return true;
    }

    private static void BuildFriendRow()
    {
        var root = NewRect("FriendRow", null,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(860f, 92f));

        MakeImage(root, new Color(0.08f, 0.09f, 0.12f, 0.88f));

        var avatar = NewRect("Avatar", root.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(14f, -10f), new Vector2(72f, 72f));
        MakeImage(avatar, new Color(0.16f, 0.2f, 0.27f, 1f));

        var avatarTextRoot = NewRect("Initial", avatar.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(avatarTextRoot, 2f, 2f, 2f, 2f);
        MakeText(avatarTextRoot, "?", 26, TextAnchor.MiddleCenter, Color.white);

        var name = NewRect("Name", root.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(100f, -16f), new Vector2(520f, 30f));
        MakeText(name, "玩家名字", 22, TextAnchor.MiddleLeft, Color.white);

        var status = NewRect("Status", root.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(100f, -50f), new Vector2(200f, 24f));
        MakeText(status, "在线", 15, TextAnchor.MiddleLeft, new Color(0.35f, 0.95f, 0.6f, 1f));

        Button chat = NewButton("ChatButton", root.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-14f, -24f), new Vector2(96f, 44f),
            "私聊", new Color(0.18f, 0.42f, 0.75f, 1f), 16, out _);

        var row = root.gameObject.AddComponent<FriendRow>();
        row.avatar = root.Find("Avatar").GetComponent<Image>();
        row.avatarLabel = root.Find("Avatar/Initial").GetComponent<Text>();
        row.nameText = root.Find("Name").GetComponent<Text>();
        row.statusText = root.Find("Status").GetComponent<Text>();
        row.chatButton = chat;

        Save(root.gameObject, FriendRowPath);
    }

    private static void BuildRequestRow()
    {
        var root = NewRect("FriendRequestRow", null,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(860f, 56f));

        MakeImage(root, new Color(0.08f, 0.09f, 0.12f, 0.88f));

        var name = NewRect("Name", root.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -14f), new Vector2(560f, 28f));
        MakeText(name, "申请人", 18, TextAnchor.MiddleLeft, Color.white);

        Button accept = NewButton("Accept", root.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-110f, 0f), new Vector2(80f, 36f),
            "接受", new Color(0.2f, 0.55f, 0.35f, 1f), 15, out _);

        Button reject = NewButton("Reject", root.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-16f, 0f), new Vector2(80f, 36f),
            "拒绝", new Color(0.45f, 0.2f, 0.2f, 1f), 15, out _);

        var row = root.gameObject.AddComponent<FriendRequestRow>();
        row.nameText = root.Find("Name").GetComponent<Text>();
        row.acceptButton = accept;
        row.rejectButton = reject;

        Save(root.gameObject, RequestRowPath);
    }

    private static void BuildChatWindow()
    {
        var root = NewRect("PrivateChatWindow", null,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 420f));

        MakeImage(root, new Color(0.05f, 0.06f, 0.09f, 0.97f));

        var title = NewRect("Title", root.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -12f), new Vector2(320f, 30f));
        MakeText(title, "私聊", 20, TextAnchor.MiddleLeft, Color.white);

        Button close = NewButton("Close", root.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-12f, -12f), new Vector2(32f, 32f),
            "×", new Color(0.28f, 0.12f, 0.12f, 1f), 20, out _);

        var scroll = Scroll("ChatScroll", root.transform,
            new Vector2(16f, -52f), new Vector2(428f, 300f), false, false, out var content);

        var log = content.gameObject.AddComponent<Text>();
        log.font = _font;
        log.fontSize = 15;
        log.alignment = TextAnchor.UpperLeft;
        log.color = Color.white;
        log.horizontalOverflow = HorizontalWrapMode.Wrap;
        log.verticalOverflow = VerticalWrapMode.Overflow;
        log.supportRichText = false;
        log.raycastTarget = false;
        log.text = string.Empty;

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        NewInput("Input", root.transform,
            new Vector2(16f, 16f), new Vector2(340f, 40f),
            "输入私聊内容，回车发送", out var input);

        // 输入框贴底：NewInput 默认按左上角定位，这里改回左下角
        var inputRect = (RectTransform)input.transform;
        inputRect.anchorMin = new Vector2(0f, 0f);
        inputRect.anchorMax = new Vector2(0f, 0f);
        inputRect.pivot = new Vector2(0f, 0f);
        inputRect.anchoredPosition = new Vector2(16f, 16f);

        Button send = NewButton("Send", root.transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(364f, 16f), new Vector2(80f, 40f),
            "发送", new Color(0.18f, 0.42f, 0.75f, 1f), 16, out _);

        var window = root.gameObject.AddComponent<PrivateChatWindow>();
        window.titleText = title.GetComponent<Text>();
        window.scrollRect = scroll;
        window.logText = log;
        window.inputField = input;
        window.sendButton = send;
        window.closeButton = close;

        Save(root.gameObject, ChatPath);
    }

    private static void BuildPanel()
    {
        var root = NewRect("FriendPanel", null,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var window = NewRect("Window", root.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(920f, 620f));

        MakeImage(window, new Color(0.04f, 0.05f, 0.07f, 0.95f));

        var title = NewRect("Title", window.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -18f), new Vector2(300f, 34f));
        MakeText(title, "好友", 26, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.8f, 1f));

        Button close = NewButton("Close", window.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-18f, -16f), new Vector2(40f, 40f),
            "×", new Color(0.28f, 0.12f, 0.12f, 1f), 22, out _);

        Button friendsTab = NewButton("TabFriends", window.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -72f), new Vector2(120f, 44f),
            "好友", new Color(0.2f, 0.45f, 0.8f, 1f), 18, out _);

        Button addTab = NewButton("TabAdd", window.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(152f, -72f), new Vector2(150f, 44f),
            "添加好友", new Color(0.12f, 0.14f, 0.18f, 1f), 18, out _);

        // ---- friends page
        var friendsPage = NewRect("FriendsPage", window.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(friendsPage, 16f, 16f, 16f, 128f);

        Scroll("FriendScroll", friendsPage, Vector2.zero, Vector2.zero, true, true, out var friendContent);

        // ---- add page
        var addPage = NewRect("AddPage", window.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(addPage, 16f, 16f, 16f, 128f);

        NewInput("IdInput", addPage,
            new Vector2(24f, -24f), new Vector2(300f, 40f),
            "输入玩家 ID", out var idInput);

        Button addButton = NewButton("AddButton", addPage,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(336f, -24f), new Vector2(110f, 40f),
            "添加", new Color(0.2f, 0.5f, 0.8f, 1f), 16, out _);

        var status = NewRect("Status", addPage,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(460f, -28f), new Vector2(420f, 28f));
        MakeText(status, string.Empty, 15, TextAnchor.MiddleLeft, new Color(0.75f, 0.9f, 1f, 1f));

        Scroll("RequestScroll", addPage,
            new Vector2(24f, -84f), new Vector2(872f, 360f), false, true, out var requestContent);

        // ---- nested private chat prefab
        var chatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChatPath);
        var chatInstance = (GameObject)PrefabUtility.InstantiatePrefab(chatPrefab, window.transform);

        var chatRect = (RectTransform)chatInstance.transform;
        chatRect.anchorMin = new Vector2(0.5f, 0.5f);
        chatRect.anchorMax = new Vector2(0.5f, 0.5f);
        chatRect.pivot = new Vector2(0.5f, 0.5f);
        chatRect.anchoredPosition = Vector2.zero;
        chatRect.sizeDelta = new Vector2(460f, 420f);

        chatInstance.SetActive(false);

        var panel = root.gameObject.AddComponent<FriendPanel>();
        panel.window = window.gameObject;
        panel.titleText = title.GetComponent<Text>();
        panel.closeButton = close;
        panel.friendsTab = friendsTab;
        panel.addTab = addTab;
        panel.friendsPage = friendsPage.gameObject;
        panel.addPage = addPage.gameObject;
        panel.friendContent = friendContent;
        panel.friendRowPrefab = AssetDatabase.LoadAssetAtPath<FriendRow>(FriendRowPath);
        panel.addIdInput = idInput;
        panel.addButton = addButton;
        panel.requestContent = requestContent;
        panel.requestRowPrefab = AssetDatabase.LoadAssetAtPath<FriendRequestRow>(RequestRowPath);
        panel.statusText = status.GetComponent<Text>();
        panel.chatWindow = chatInstance.GetComponent<PrivateChatWindow>();

        // Prefab Mode 打开时默认展示好友页；运行时 ShowTab 会重新切
        addPage.gameObject.SetActive(false);

        Save(root.gameObject, PanelPath);
    }

    // ---------------------------------------------------------------- helpers

    private static RectTransform NewRect(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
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

    private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Image MakeImage(RectTransform rect, Color color, bool raycastTarget = true)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Text MakeText(RectTransform rect, string content, int size, TextAnchor alignment, Color color)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.text = content;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private static Button NewButton(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size,
        string label, Color background, int fontSize, out Text labelText)
    {
        var rect = NewRect(name, parent, anchorMin, anchorMax, pivot, position, size);

        var image = MakeImage(rect, background, true);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var labelRect = NewRect("Label", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        Stretch(labelRect, 4f, 2f, 4f, 2f);

        labelText = MakeText(labelRect, label, fontSize, TextAnchor.MiddleCenter, Color.white);

        return button;
    }

    private static InputField NewInput(string name, Transform parent, Vector2 position, Vector2 size,
        string placeholderText, out InputField field)
    {
        var rect = NewRect(name, parent,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            position, size);

        var background = MakeImage(rect, new Color(0.08f, 0.1f, 0.14f, 1f), true);

        field = rect.gameObject.AddComponent<InputField>();

        var textRect = NewRect("Text", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        Stretch(textRect, 10f, 4f, 10f, 4f);
        var text = MakeText(textRect, string.Empty, 16, TextAnchor.MiddleLeft, Color.white);
        text.supportRichText = false;

        var placeholderRect = NewRect("Placeholder", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        Stretch(placeholderRect, 10f, 4f, 10f, 4f);
        var placeholder = MakeText(placeholderRect, placeholderText, 16, TextAnchor.MiddleLeft,
            new Color(1f, 1f, 1f, 0.35f));

        field.textComponent = text;
        field.placeholder = placeholder;
        field.targetGraphic = background;
        field.lineType = InputField.LineType.SingleLine;
        field.characterLimit = 120;

        return field;
    }

    private static ScrollRect Scroll(string name, Transform parent, Vector2 position, Vector2 size,
        bool stretch, bool rows, out RectTransform content)
    {
        var rect = NewRect(name, parent,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            position, size);

        if (stretch) Stretch(rect, 0f, 0f, 0f, 0f);

        MakeImage(rect, new Color(0f, 0f, 0f, 0.18f), true);

        var scroll = rect.gameObject.AddComponent<ScrollRect>();

        var viewport = NewRect("Viewport", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        Stretch(viewport, 2f, 2f, 2f, 2f);

        viewport.gameObject.AddComponent<RectMask2D>();
        MakeImage(viewport, new Color(1f, 1f, 1f, 0.01f), true);

        content = NewRect("Content", viewport,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, Vector2.zero);

        if (rows)
        {
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        return scroll;
    }

    private static void Save(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        var go = new GameObject("[EventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
    }
}
