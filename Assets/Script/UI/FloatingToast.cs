using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用飘字提示：屏幕右侧中间弹出「图标 + 文字」，上浮淡出。
/// 金币只是其中一种用法；以后拾取材料、获得经验都走这里。
///
///   FloatingToast.Show("+3 晶核", icon);
///   FloatingToast.ShowGold(200);
///
/// 自动创建，不需要挂场景。图标从 Resources 读取，读不到就只显示文字。
/// </summary>
public sealed class FloatingToast : MonoBehaviour
{
    private const string GoldIconPath = "UI/gold_icon";

    private const float RowSpacing = 56f;
    private const float FloatDistance = 56f;
    private const float LifeTime = 1.1f;

    private static FloatingToast _instance;

    private RectTransform _root;
    private Font _font;
    private Sprite _goldIcon;
    private int _activeRows;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<FloatingToast>() != null) return;

        var go = new GameObject("[FloatingToast]");
        DontDestroyOnLoad(go);
        go.AddComponent<FloatingToast>();
    }

    /// <summary>弹一条飘字。icon 为空则只显示文字。</summary>
    public static void Show(string text, Sprite icon = null, Color? color = null)
    {
        if (string.IsNullOrEmpty(text)) return;

        Ensure();

        _instance.StartCoroutine(_instance.ShowRow(text, icon, color ?? new Color(1f, 0.85f, 0.3f, 1f)));
    }

    /// <summary>金币飘字（带金币图标）。</summary>
    public static void ShowGold(int amount)
    {
        if (amount <= 0) return;

        Ensure();

        _instance.StartCoroutine(_instance.ShowRow($"+{amount}", _instance._goldIcon,
            new Color(1f, 0.85f, 0.3f, 1f)));
    }

    private static void Ensure()
    {
        if (_instance != null) return;

        var existing = FindObjectOfType<FloatingToast>();
        if (existing != null)
        {
            _instance = existing;
            return;
        }

        var go = new GameObject("[FloatingToast]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<FloatingToast>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        _goldIcon = Resources.Load<Sprite>(GoldIconPath);
        _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 26);

        Build();

        GoldNotifications.Gained += OnGoldGained;
    }

    private void OnDestroy()
    {
        GoldNotifications.Gained -= OnGoldGained;

        if (_instance == this) _instance = null;
    }

    private void OnGoldGained(int amount)
    {
        ShowGold(amount);
    }

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootGo = new GameObject("Root", typeof(RectTransform));
        rootGo.transform.SetParent(canvasGo.transform, false);

        _root = (RectTransform)rootGo.transform;
        _root.anchorMin = new Vector2(1f, 0.5f);
        _root.anchorMax = new Vector2(1f, 0.5f);
        _root.pivot = new Vector2(1f, 0.5f);
        _root.anchoredPosition = new Vector2(150f, -300f);
        _root.sizeDelta = new Vector2(300f, 400f);
    }

    private IEnumerator ShowRow(string content, Sprite icon, Color color)
    {
        int slot = _activeRows++;
        float y = -slot * RowSpacing;

        var rowGo = new GameObject("Toast", typeof(RectTransform));
        rowGo.transform.SetParent(_root, false);

        var row = (RectTransform)rowGo.transform;
        row.anchorMin = new Vector2(1f, 0.5f);
        row.anchorMax = new Vector2(1f, 0.5f);
        row.pivot = new Vector2(1f, 0.5f);
        row.anchoredPosition = new Vector2(0f, y);
        row.sizeDelta = new Vector2(280f, 48f);

        float textOffset = 0f;

        if (icon != null)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rowGo.transform, false);

            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(40f, 40f);

            var image = iconGo.GetComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;

            textOffset = 48f;
        }

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(rowGo.transform, false);

        var textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = new Vector2(0f, 0.5f);
        textRect.anchorMax = new Vector2(1f, 0.5f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(textOffset, 0f);
        textRect.sizeDelta = new Vector2(-textOffset, 44f);

        var text = textGo.GetComponent<Text>();
        text.font = _font;
        text.fontSize = 26;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        float elapsed = 0f;

        while (elapsed < LifeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / LifeTime);

            row.anchoredPosition = new Vector2(0f, y + FloatDistance * t);

            float alpha = t < 0.6f ? 1f : Mathf.InverseLerp(1f, 0.6f, t);
            SetAlpha(rowGo, alpha);

            yield return null;
        }

        Destroy(rowGo);
        _activeRows = Mathf.Max(0, _activeRows - 1);
    }

    private static void SetAlpha(GameObject root, float alpha)
    {
        foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
        {
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
