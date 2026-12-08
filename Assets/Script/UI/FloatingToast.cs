using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 右下角提示区。优先使用 Resources/UI/Toast/FloatingToast.prefab；
/// 没生成预制体时退回运行时创建，保证功能不丢。
/// </summary>
public sealed class FloatingToast : MonoBehaviour
{
    private const string PrefabPath = "UI/Toast/FloatingToast";
    private const string GoldIconPath = "UI/gold_icon";

    private const float RowSpacing = 64f;
    private const float FloatDistance = 56f;
    private const float LifeTime = 2.2f;

    [Header("Prefab")]
    public Canvas canvas;
    public RectTransform root;
    public ToastRow rowPrefab;
    public Font font;
    public Sprite goldIcon;

    private static FloatingToast _instance;

    private int _activeRows;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<FloatingToast>() != null) return;

        Ensure();
    }

    public static void Show(string text, Sprite icon = null, Color? color = null)
    {
        if (string.IsNullOrEmpty(text)) return;

        Ensure();

        if (_instance == null) return;

        _instance.StartCoroutine(_instance.ShowRow(text, icon, color ?? new Color(1f, 0.85f, 0.3f, 1f)));
    }

    public static void ShowGold(int amount)
    {
        if (amount <= 0) return;

        Ensure();

        if (_instance == null) return;

        _instance.StartCoroutine(_instance.ShowRow($"+{amount}", _instance.goldIcon,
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

        var prefab = Resources.Load<GameObject>(PrefabPath);

        if (prefab != null)
        {
            var instance = Instantiate(prefab);
            DontDestroyOnLoad(instance);
            return;
        }

        var go = new GameObject("[FloatingToast]");
        DontDestroyOnLoad(go);
        go.AddComponent<FloatingToast>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        if (goldIcon == null) goldIcon = Resources.Load<Sprite>(GoldIconPath);
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);

        if (canvas == null || root == null || rowPrefab == null)
        {
            BuildFallback();
        }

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

    private void BuildFallback()
    {
        if (canvas == null)
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 520;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (root == null)
        {
            var rootGo = new GameObject("Root", typeof(RectTransform));
            rootGo.transform.SetParent(canvas.transform, false);

            root = (RectTransform)rootGo.transform;
            root.anchorMin = new Vector2(1f, 0.5f);
            root.anchorMax = new Vector2(1f, 0.5f);
            root.pivot = new Vector2(1f, 0.5f);
            root.anchoredPosition = new Vector2(-40f, -180f);
            root.sizeDelta = new Vector2(300f, 400f);
        }

        if (rowPrefab == null)
        {
            var rowGo = new GameObject("ToastRow", typeof(RectTransform));
            rowGo.transform.SetParent(root, false);

            var rect = (RectTransform)rowGo.transform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(300f, 56f);

            rowGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            var row = rowGo.AddComponent<ToastRow>();

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rowGo.transform, false);
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(10f, 0f);
            iconRect.sizeDelta = new Vector2(34f, 34f);

            var icon = iconGo.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            row.icon = icon;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(rowGo.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(52f, 4f);
            labelRect.offsetMax = new Vector2(-10f, -4f);

            var label = labelGo.GetComponent<Text>();
            label.font = font;
            label.fontSize = 18;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = Color.white;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            row.label = label;

            rowPrefab = row;
            rowGo.SetActive(false);
        }
    }

    private IEnumerator ShowRow(string content, Sprite icon, Color color)
    {
        int slot = _activeRows++;
        float y = -slot * RowSpacing;

        var row = Instantiate(rowPrefab, root, false);
        row.gameObject.SetActive(true);

        var rect = (RectTransform)row.transform;
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(300f, 56f);

        if (row.icon != null)
        {
            row.icon.sprite = icon;
            row.icon.enabled = icon != null;
            row.icon.gameObject.SetActive(icon != null);
        }

        if (row.label != null)
        {
            row.label.text = content;
            row.label.color = color;
            row.label.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        float elapsed = 0f;

        while (elapsed < LifeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / LifeTime);

            rect.anchoredPosition = new Vector2(0f, y + FloatDistance * t);

            float alpha = t < 0.6f ? 1f : Mathf.InverseLerp(1f, 0.6f, t);
            SetAlpha(row.gameObject, alpha);

            yield return null;
        }

        Destroy(row.gameObject);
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
