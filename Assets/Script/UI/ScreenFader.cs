using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 全屏黑幕：传送时盖住镜头切换，结束顺便把鼠标锁回游戏。
///
/// 自建 Canvas（sortingOrder 999），不依赖任何预制体。
/// 对外只有：ScreenFader.PlayTeleport(anchor)。
/// </summary>
public sealed class ScreenFader : MonoBehaviour
{
    private static ScreenFader _instance;

    [SerializeField] private float fadeOut = 0.18f;
    [SerializeField] private float hold = 0.22f;
    [SerializeField] private float fadeIn = 0.25f;

    private CanvasGroup _group;
    private Text _label;
    private Coroutine _routine;

    /// <summary>取一个实例；场景里没有就现建一个常驻的。</summary>
    public static ScreenFader Ensure()
    {
        if (_instance != null) return _instance;

        var go = new GameObject("[ScreenFader]");
        DontDestroyOnLoad(go);

        _instance = go.AddComponent<ScreenFader>();
        _instance.Build();

        return _instance;
    }

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var groupGo = new GameObject("Fade", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        groupGo.transform.SetParent(canvasGo.transform, false);

        var rect = (RectTransform)groupGo.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = groupGo.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = true;

        _group = groupGo.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(groupGo.transform, false);

        var labelRect = (RectTransform)labelGo.transform;
        labelRect.anchorMin = new Vector2(0.5f, 0f);
        labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 64f);
        labelRect.sizeDelta = new Vector2(400f, 60f);

        _label = labelGo.GetComponent<Text>();
        _label.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 28);
        _label.fontSize = 28;
        _label.alignment = TextAnchor.MiddleCenter;
        _label.color = new Color(1f, 1f, 1f, 0.9f);
        _label.text = "传送中…";
        _label.raycastTarget = false;
    }

    /// <summary>传送：黑幕 → 移动玩家 → 相机吸附 → 淡出 → 锁鼠标。</summary>
    public void PlayTeleport(TeleportAnchor anchor, Action onDone = null)
    {
        if (anchor == null) return;

        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(Run(anchor, onDone));
    }

    /// <summary>角色切换过渡：淡入黑 → 执行切换 → 短暂停留 → 淡出。</summary>
    public void PlaySwitch(Action onSwap)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(SwitchRun(onSwap));
    }

    private IEnumerator SwitchRun(Action onSwap)
    {
        _group.blocksRaycasts = true;

        yield return Fade(0f, 1f, fadeOut);

        onSwap?.Invoke();

        yield return new WaitForSecondsRealtime(hold * 0.5f);

        yield return Fade(1f, 0f, fadeIn);

        _group.blocksRaycasts = false;
        RestoreCursor();

        _routine = null;
    }
    private IEnumerator Run(TeleportAnchor anchor, Action onDone)
    {
        _group.blocksRaycasts = true;

        yield return Fade(0f, 1f, fadeOut);

        AnchorRegistry.TeleportTo(anchor);
        SnapCamera();

        yield return new WaitForSecondsRealtime(hold);

        yield return Fade(1f, 0f, fadeIn);

        _group.blocksRaycasts = false;
        RestoreCursor();

        onDone?.Invoke();
        _routine = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0.001f)
        {
            _group.alpha = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _group.alpha = to;
    }

    /// <summary>相机直接吸到目标，别在传送后慢慢追过去。</summary>
    private static void SnapCamera()
    {
        var camera = UnityEngine.Object.FindObjectOfType<PlayerCamera>();
        if (camera != null) camera.SnapToTarget();
    }

    /// <summary>传送结束后强制锁回游戏（之前出现过失灵）。</summary>
    private static void RestoreCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
