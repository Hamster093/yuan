using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 金币获得提示：屏幕右侧中间弹出「金币图标 +200」，上浮淡出。
/// 自动创建，不需要挂场景。
///
/// 图标从 Resources/UI/gold_icon 读取（跑一次 Tools/UI/准备金币图标 生成）。
/// 读不到就退化成纯文字，不会报错。
/// </summary>
public sealed class GoldToast : MonoBehaviour
{
    private const string IconResourcePath = "UI/gold_icon";

    /// <summary>多条同时出现时的纵向间距。</summary>
    private const float RowSpacing = 56f;

    /// <summary>上浮距离与时长。</summary>
    private const float FloatDistance = 56f;
    private const float LifeTime = 1.1f;

    private static GoldToast _instance;

    private RectTransform _root;
    private Sprite _icon;
    private Font _font;
    private int _activeRows;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<GoldToast>() != null) return;

        var go = new GameObject("[GoldToast]");
        DontDestroyOnLoad(go);
        go.AddComponent<GoldToast>();
    }

    private void Awake()
    {
        _instance = this;

        _icon = Resources.Load<Sprite>(IconResourcePath);
        _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 26);

        Build();

        GoldNotifications.Gained += OnGained;
    }

    private void OnDestroy()
    {
        GoldNotifications.Gained -= OnGained;

        if (_instance == this) _instance = null;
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
        _root.anchoredPosition = new Vector2(-80f, 0f);
        _root.sizeDelta = new Vector2(240f, 400f);
    }

    private void OnGained(int amount)
    {
        StartCoroutine(ShowRow(amount));
    }

    private IEnumerator ShowRow(int amount)
    {
        int slot = _activeRows++;
        float y = -slot * RowSpacing;

        var rowGo = new GameObject("Gold+", typeof(RectTransform));
        rowGo.transform.SetParent(_root, false);

        var row = (RectTransform)rowGo.transform;
        row.anchorMin = new Vector2(1f, 0.5f);
        row.anchorMax = new Vector2(1f, 0.5f);
        row.pivot = new Vector2(1f, 0.5f);
        row.anchoredPosition = new Vector2(0f, y);
        row.sizeDelta = new Vector2(220f, 48f);

        // 图标
        if (_icon != null)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rowGo.transform, false);

            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(0f, 0f);
            iconRect.sizeDelta = new Vector2(40f, 40f);

            var image = iconGo.GetComponent<Image>();
            image.sprite = _icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        // 文字
        var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(rowGo.transform, false);

        var textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = new Vector2(0f, 0.5f);
        textRect.anchorMax = new Vector2(1f, 0.5f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(_icon != null ? 48f : 0f, 0f);
        textRect.sizeDelta = new Vector2(-(_icon != null ? 48f : 0f), 44f);

        var text = textGo.GetComponent<Text>();
        text.font = _font;
        text.fontSize = 26;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = new Color(1f, 0.85f, 0.3f, 1f);
        text.text = $"+{amount}";
        text.raycastTarget = false;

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
