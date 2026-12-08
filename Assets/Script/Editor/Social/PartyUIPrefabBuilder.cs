using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成队伍面板预制体：
///   Assets/Resources/UI/Social/PartyPanel.prefab
///   Assets/Resources/UI/Social/PartyMemberRow.prefab
///   Assets/Resources/UI/Social/PartyInviteRow.prefab
/// 菜单：Tools/社交/生成队伍界面预制体
/// </summary>
public static class PartyUIPrefabBuilder
{
    private const string RootFolder = "Assets/Resources/UI/Social";
    private const string PanelPath = RootFolder + "/PartyPanel.prefab";
    private const string MemberRowPath = RootFolder + "/PartyMemberRow.prefab";
    private const string InviteRowPath = RootFolder + "/PartyInviteRow.prefab";
    private const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    private static Font _font;

    [MenuItem("Tools/社交/生成队伍界面预制体")]
    public static void BuildWithDialog()
    {
        if (!Build()) return;

        EditorUtility.DisplayDialog("队伍 UI", "已生成：\n" + PanelPath, "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
    }

    [MenuItem("Tools/社交/在当前场景放置队伍面板（预览）")]
    public static void PlacePreview()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
        if (prefab == null)
        {
            if (!Build()) return;
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
        }

        if (prefab == null) return;

        var canvas = FindCanvas();
        EnsureEventSystem();

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        Undo.RegisterCreatedObjectUndo(instance, "Place Party Panel");

        var panel = instance.GetComponent<PartyPanel>();
        if (panel != null) panel.previewMode = true;

        Selection.activeGameObject = instance;

        if (SceneManager.GetActiveScene().name == "LogInScenes")
        {
            Debug.LogWarning("[PARTY] 登录场景不会自动创建队伍面板；预览没问题，运行时请放到 GameScenes/BossArena。");
        }
    }

    private static bool Build()
    {
        _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (_font == null)
        {
            Debug.LogError($"[PARTY] 找不到中文字体：{FontPath}");
            return false;
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/UI");
        EnsureFolder(RootFolder);

        BuildMemberRow();
        BuildInviteRow();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildPanel();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return true;
    }

    private static void BuildMemberRow()
    {
        var root = NewRect("PartyMemberRow", null,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 40f));

        MakeImage(root, new Color(0.08f, 0.1f, 0.14f, 0.95f));

        var layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 40f;
        layout.minHeight = 40f;

        var nameRect = NewRect("Name", root,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(12f, 0f), new Vector2(210f, 0f));
        nameRect.offsetMin = new Vector2(12f, 4f);
        nameRect.offsetMax = new Vector2(222f, -4f);
        var nameText = MakeText(nameRect, "玩家", 16, TextAnchor.MiddleLeft, Color.white);
        nameText.horizontalOverflow = HorizontalWrapMode.Overflow;

        var roleRect = NewRect("Role", root,
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
            new Vector2(-170f, 0f), new Vector2(80f, 0f));
        roleRect.offsetMin = new Vector2(-170f, 4f);
        roleRect.offsetMax = new Vector2(-86f, -4f);
        var roleText = MakeText(roleRect, "队员", 14, TextAnchor.MiddleRight, new Color(0.65f, 0.68f, 0.75f, 1f));

        Button kick = NewButton("Kick", root,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-10f, 0f), new Vector2(68f, 28f),
            "移出", new Color(0.45f, 0.16f, 0.16f, 1f), 13, out _);

        var row = root.gameObject.AddComponent<PartyMemberRow>();
        row.nameText = nameText;
        row.roleText = roleText;
        row.kickButton = kick;

        Save(root.gameObject, MemberRowPath);
    }

    private static void BuildInviteRow()
    {
        var root = NewRect("PartyInviteRow", null,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 36f));

        MakeImage(root, new Color(0.1f, 0.12f, 0.17f, 0.95f));

        var layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 36f;
        layout.minHeight = 36f;

        var nameRect = NewRect("Name", root,
            Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
            new Vector2(12f, 0f), new Vector2(220f, 0f));
        nameRect.offsetMin = new Vector2(12f, 2f);
        nameRect.offsetMax = new Vector2(232f, -2f);
        var nameText = MakeText(nameRect, "玩家", 15, TextAnchor.MiddleLeft, Color.white);

        Button accept = NewButton("Accept", root,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-128f, 0f), new Vector2(56f, 28f),
            "接受", new Color(0.16f, 0.45f, 0.26f, 1f), 13, out _);

        Button reject = NewButton("Reject", root,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-64f, 0f), new Vector2(56f, 28f),
            "拒绝", new Color(0.42f, 0.16f, 0.16f, 1f), 13, out _);

        var row = root.gameObject.AddComponent<PartyInviteRow>();
        row.nameText = nameText;
        row.acceptButton = accept;
        row.rejectButton = reject;

        Save(root.gameObject, InviteRowPath);
    }

    private static void BuildPanel()
    {
        var root = NewRect("PartyPanel", null,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var window = NewRect("Window", root,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 480f));

        MakeImage(window, new Color(0.04f, 0.05f, 0.08f, 0.97f));

        var title = NewRect("Title", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -14f), new Vector2(300f, 34f));
        var titleText = MakeText(title, "队伍", 24, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.8f, 1f));

        Button close = NewButton("Close", window,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-18f, -14f), new Vector2(34f, 34f),
            "×", new Color(0.18f, 0.2f, 0.25f, 1f), 20, out _);

        var memberLabel = NewRect("MemberLabel", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -58f), new Vector2(300f, 22f));
        MakeText(memberLabel, "成员", 15, TextAnchor.MiddleLeft, new Color(0.62f, 0.68f, 0.8f, 1f));

        var memberContent = NewRect("MemberContent", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -84f), new Vector2(420f, 180f));

        var memberLayout = memberContent.gameObject.AddComponent<VerticalLayoutGroup>();
        memberLayout.spacing = 6f;
        memberLayout.childAlignment = TextAnchor.UpperLeft;
        memberLayout.childControlWidth = true;
        memberLayout.childControlHeight = true;
        memberLayout.childForceExpandWidth = true;
        memberLayout.childForceExpandHeight = false;

        var inviteLabel = NewRect("InviteLabel", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -270f), new Vector2(300f, 22f));
        MakeText(inviteLabel, "收到的邀请", 15, TextAnchor.MiddleLeft, new Color(0.62f, 0.68f, 0.8f, 1f));

        var inviteContent = NewRect("InviteContent", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -296f), new Vector2(420f, 58f));

        var inviteLayout = inviteContent.gameObject.AddComponent<VerticalLayoutGroup>();
        inviteLayout.spacing = 6f;
        inviteLayout.childAlignment = TextAnchor.UpperLeft;
        inviteLayout.childControlWidth = true;
        inviteLayout.childControlHeight = true;
        inviteLayout.childForceExpandWidth = true;
        inviteLayout.childForceExpandHeight = false;

        var status = NewRect("Status", window,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(20f, 100f), new Vector2(420f, 24f));
        var statusText = MakeText(status, string.Empty, 14, TextAnchor.MiddleLeft,
            new Color(0.75f, 0.8f, 0.9f, 1f));

        NewInput("InviteId", window, new Vector2(20f, 16f), new Vector2(240f, 38f),
            "好友数字 ID", out var inviteIdInput);

        Button invite = NewButton("Invite", window,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(270f, 16f), new Vector2(150f, 38f),
            "邀请", new Color(0.2f, 0.45f, 0.7f, 1f), 15, out _);

        Button leave = NewButton("Leave", window,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(20f, 62f), new Vector2(150f, 32f),
            "离开队伍", new Color(0.4f, 0.16f, 0.16f, 1f), 14, out _);

        var hint = NewRect("Hint", window,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-20f, 62f), new Vector2(120f, 32f));
        MakeText(hint, "F3 关闭", 13, TextAnchor.MiddleRight, new Color(0.55f, 0.6f, 0.7f, 1f));

        var panel = root.gameObject.AddComponent<PartyPanel>();
        panel.window = window.gameObject;
        panel.titleText = titleText;
        panel.memberContent = memberContent;
        panel.memberRowPrefab = AssetDatabase.LoadAssetAtPath<PartyMemberRow>(MemberRowPath);
        panel.inviteContent = inviteContent;
        panel.inviteRowPrefab = AssetDatabase.LoadAssetAtPath<PartyInviteRow>(InviteRowPath);
        panel.inviteIdInput = inviteIdInput;
        panel.inviteButton = invite;
        panel.leaveButton = leave;
        panel.closeButton = close;
        panel.statusText = statusText;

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

    private static Image MakeImage(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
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

        var image = MakeImage(rect, background);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var labelRect = NewRect("Label", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        labelRect.offsetMin = new Vector2(4f, 2f);
        labelRect.offsetMax = new Vector2(-4f, -2f);

        labelText = MakeText(labelRect, label, fontSize, TextAnchor.MiddleCenter, Color.white);

        return button;
    }

    private static InputField NewInput(string name, Transform parent, Vector2 position, Vector2 size,
        string placeholderText, out InputField field)
    {
        var rect = NewRect(name, parent,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            position, size);

        var background = MakeImage(rect, new Color(0.08f, 0.1f, 0.14f, 1f));

        field = rect.gameObject.AddComponent<InputField>();

        var textRect = NewRect("Text", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        textRect.offsetMin = new Vector2(10f, 4f);
        textRect.offsetMax = new Vector2(-10f, -4f);
        var text = MakeText(textRect, string.Empty, 15, TextAnchor.MiddleLeft, Color.white);
        text.supportRichText = false;

        var placeholderRect = NewRect("Placeholder", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        placeholderRect.offsetMin = new Vector2(10f, 4f);
        placeholderRect.offsetMax = new Vector2(-10f, -4f);
        var placeholder = MakeText(placeholderRect, placeholderText, 15, TextAnchor.MiddleLeft,
            new Color(1f, 1f, 1f, 0.35f));

        field.textComponent = text;
        field.placeholder = placeholder;
        field.targetGraphic = background;
        field.lineType = InputField.LineType.SingleLine;
        field.characterLimit = 10;

        return field;
    }

    private static Canvas FindCanvas()
    {
        var existing = GameObject.Find("[PartyPreviewCanvas]");
        if (existing != null)
        {
            var canvas = existing.GetComponent<Canvas>();
            if (canvas != null) return canvas;
        }

        var canvasGo = new GameObject("[PartyPreviewCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Party Canvas");

        var created = canvasGo.GetComponent<Canvas>();
        created.renderMode = RenderMode.ScreenSpaceOverlay;
        created.sortingOrder = 80;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        return created;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        var go = new GameObject("[EventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
    }

    private static void Save(GameObject go, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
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
