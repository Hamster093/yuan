using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成登录面板预制体：Assets/Resources/UI/Login/LoginPanel.prefab
/// 菜单：Tools/社交/生成登录界面预制体
/// </summary>
public static class LoginUIPrefabBuilder
{
    private const string RootFolder = "Assets/Resources/UI/Login";
    private const string PanelPath = RootFolder + "/LoginPanel.prefab";
    private const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    private static Font _font;

    [MenuItem("Tools/社交/生成登录界面预制体")]
    public static void BuildWithDialog()
    {
        if (!Build()) return;

        EditorUtility.DisplayDialog("登录 UI", "已生成：\n" + PanelPath, "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath);
    }

    [MenuItem("Tools/社交/在当前场景放置登录面板")]
    public static void PlaceInScene()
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
        Undo.RegisterCreatedObjectUndo(instance, "Place Login Panel");
        Selection.activeGameObject = instance;

        if (SceneManager.GetActiveScene().name != "LogInScenes")
        {
            Debug.LogWarning("[LOGIN] 当前不是 LogInScenes；运行时 LoginPanelBootstrap 只会在 LogInScenes 自动创建。");
        }
    }

    private static bool Build()
    {
        _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (_font == null)
        {
            Debug.LogError($"[LOGIN] 找不到中文字体：{FontPath}");
            return false;
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/UI");
        EnsureFolder(RootFolder);

        var root = NewRect("LoginPanel", null,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var window = NewRect("Window", root,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(520f, 420f));

        MakeImage(window, new Color(0.04f, 0.05f, 0.08f, 0.96f));

        var title = NewRect("Title", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -18f), new Vector2(300f, 34f));
        MakeText(title, "账号登录", 26, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.8f, 1f));

        Button loginTab = NewButton("TabLogin", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -72f), new Vector2(120f, 40f),
            "登录", new Color(0.2f, 0.45f, 0.8f, 1f), 17, out _);

        Button registerTab = NewButton("TabRegister", window,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(152f, -72f), new Vector2(120f, 40f),
            "注册", new Color(0.12f, 0.14f, 0.18f, 1f), 17, out _);

        var loginPage = NewRect("LoginPage", window,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(loginPage, 24f, 20f, 24f, 128f);

        NewInput("Username", loginPage, new Vector2(0f, -10f), new Vector2(460f, 42f),
            "账号（3~16 位）", out var loginUsername);

        NewInput("Password", loginPage, new Vector2(0f, -66f), new Vector2(460f, 42f),
            "密码（4~32 位）", out var loginPassword);
        loginPassword.contentType = InputField.ContentType.Password;

        Button loginButton = NewButton("LoginButton", loginPage,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -126f), new Vector2(460f, 46f),
            "登录", new Color(0.2f, 0.5f, 0.85f, 1f), 18, out _);

        var registerPage = NewRect("RegisterPage", window,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(registerPage, 24f, 20f, 24f, 128f);
        registerPage.gameObject.SetActive(false);

        NewInput("Username", registerPage, new Vector2(0f, -4f), new Vector2(460f, 40f),
            "账号（3~16 位）", out var registerUsername);

        NewInput("Password", registerPage, new Vector2(0f, -54f), new Vector2(460f, 40f),
            "密码（4~32 位）", out var registerPassword);
        registerPassword.contentType = InputField.ContentType.Password;

        NewInput("Nickname", registerPage, new Vector2(0f, -104f), new Vector2(460f, 40f),
            "昵称（1~12 位）", out var registerNickname);

        Button registerButton = NewButton("RegisterButton", registerPage,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -158f), new Vector2(460f, 46f),
            "注册并登录", new Color(0.2f, 0.55f, 0.4f, 1f), 18, out _);

        var status = NewRect("Status", window,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 20f), new Vector2(472f, 30f));
        MakeText(status, string.Empty, 15, TextAnchor.MiddleLeft, new Color(1f, 0.55f, 0.55f, 1f));

        var panel = root.gameObject.AddComponent<LoginPanel>();
        panel.window = window.gameObject;
        panel.loginTab = loginTab;
        panel.registerTab = registerTab;
        panel.loginPage = loginPage.gameObject;
        panel.registerPage = registerPage.gameObject;
        panel.loginUsername = loginUsername;
        panel.loginPassword = loginPassword;
        panel.loginButton = loginButton;
        panel.registerUsername = registerUsername;
        panel.registerPassword = registerPassword;
        panel.registerNickname = registerNickname;
        panel.registerButton = registerButton;
        panel.statusText = status.GetComponent<Text>();

        PrefabUtility.SaveAsPrefabAsset(root.gameObject, PanelPath);
        Object.DestroyImmediate(root.gameObject);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return true;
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

        var background = MakeImage(rect, new Color(0.08f, 0.1f, 0.14f, 1f));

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
        field.characterLimit = 32;

        return field;
    }

    private static Canvas FindCanvas()
    {
        var existing = GameObject.Find("[LoginPreviewCanvas]");
        if (existing != null)
        {
            var canvas = existing.GetComponent<Canvas>();
            if (canvas != null) return canvas;
        }

        var canvasGo = new GameObject("[LoginPreviewCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Login Canvas");

        var created = canvasGo.GetComponent<Canvas>();
        created.renderMode = RenderMode.ScreenSpaceOverlay;
        created.sortingOrder = 1000;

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

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
