using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 副本结算面板：清场后每个客户端独立弹出，显示金币奖励。
/// 确认后服务器等待所有在线玩家确认，再统一切回主城。
/// </summary>
public sealed class DungeonSettlementUI : MonoBehaviour
{
    public static DungeonSettlementUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance._open;

    private Font _font;
    private GameObject _root;
    private Text _rewardText;
    private bool _open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Object.FindObjectOfType<DungeonSettlementUI>() != null) return;

        var go = new GameObject("[DungeonSettlementUI]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<DungeonSettlementUI>();
    }

    private void Awake()
    {
        Instance = this;

        _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        EnsureEventSystem();
        Build();

        SocialClient.DungeonCleared += Show;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SocialClient.DungeonCleared -= Show;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Hide();
    }

    private void Show(int gold)
    {
        _open = true;
        if (_root != null) _root.SetActive(true);
        if (_rewardText != null) _rewardText.text = $"获得金币  {gold}";

        if (SocialClient.IsInParty) QuestEvents.DungeonClear();
    }

    private void Hide()
    {
        _open = false;
        if (_root != null) _root.SetActive(false);
    }

    private void Confirm()
    {
        SocialClient.ConfirmDungeonSettlement();
        Hide();
        FloatingToast.Show("已确认，等待队友退出副本...");
    }

    private void Build()
    {
        var canvasGo = new GameObject("SettlementCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1700;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        var overlay = NewRect("Overlay", canvas.transform, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(overlay);
        AddImage(overlay, new Color(0f, 0f, 0f, 0.62f), true);

        var panel = NewRect("Panel", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 270f));
        AddImage(panel, new Color(0.04f, 0.06f, 0.1f, 0.98f), true);

        var title = NewRect("Title", panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(400f, 36f));
        AddText(title, "副本完成", 26, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.65f, 1f));

        var reward = NewRect("Reward", panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(24f, 10f), new Vector2(430f, 48f));
        _rewardText = AddText(reward, "获得金币  10086", 22, TextAnchor.MiddleLeft, new Color(1f, 0.83f, 0.3f, 1f));

        var button = NewRect("Confirm", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 48f));
        AddImage(button, new Color(0.2f, 0.5f, 0.34f, 1f), true);

        var btn = button.gameObject.AddComponent<Button>();
        btn.targetGraphic = button.GetComponent<Image>();
        btn.onClick.AddListener(Confirm);

        var label = NewRect("Label", button, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(label);
        AddText(label, "确认并离开", 18, TextAnchor.MiddleCenter, Color.white);

        _root = canvasGo;
        _root.SetActive(false);
    }

    private RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Image AddImage(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private Text AddText(RectTransform rect, string content, int size, TextAnchor alignment, Color color)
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

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (FindObjectOfType<EventSystem>() != null) return;

        var go = new GameObject("[SettlementEventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        go.transform.SetParent(transform, false);
    }
}
