using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 抽卡演出：
///   1. 全屏播放抽卡视频（最后一帧是白色）
///   2. 白色淡入盖住视频，接 UI
///   3. 剪影从 1.3 倍缓动到 1 倍
///   4. 停 1 秒后替换成彩色立绘
///   5. 点「确认」淡出，回到抽卡界面
///
/// 素材放在 Resources：
///   Video/GachaIntro.mp4
///   UI/Gacha/silhouette.png
///   UI/Gacha/color.png
///
/// 自动创建，不需要挂场景。
/// </summary>
public sealed class GachaCinematic : MonoBehaviour
{
    private const string VideoPath = "Video/GachaIntro";
    private const string SilhouettePath = "UI/Gacha/silhouette";
    private const string ColorPath = "UI/Gacha/color";

    private const float RevealDuration = 0.45f;
    private const float HoldBeforeColor = 1f;

    public static bool IsPlaying { get; private set; }

    private static GachaCinematic _instance;

    private CanvasGroup _group;
    private RawImage _videoSurface;
    private VideoPlayer _videoPlayer;
    private RenderTexture _renderTexture;
    private Image _whiteFlash;
    private Image _portrait;
    private Button _confirm;
    private Text _confirmLabel;

    private Action _onDone;
    private bool _confirmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<GachaCinematic>() != null) return;

        var go = new GameObject("[GachaCinematic]");
        DontDestroyOnLoad(go);
        go.AddComponent<GachaCinematic>();
    }

    private static GachaCinematic Ensure()
    {
        if (_instance != null) return _instance;

        var existing = FindObjectOfType<GachaCinematic>();

        if (existing != null)
        {
            _instance = existing;
            return _instance;
        }

        var go = new GameObject("[GachaCinematic]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GachaCinematic>();

        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        Build();
        HideAll();
    }

    /// <summary>播一次抽卡演出；确认后回调。</summary>
    public static void Play(Action onDone)
    {
        var cinematic = Ensure();

        if (cinematic == null) return;

        cinematic.StartCoroutine(cinematic.Run(onDone));
    }

    private IEnumerator Run(Action onDone)
    {
        _onDone = onDone;
        _confirmed = false;
        IsPlaying = true;

        _group.alpha = 1f;
        _group.blocksRaycasts = true;

        // 1) 视频
        var clip = Resources.Load<VideoClip>(VideoPath);

        if (clip != null && _videoSurface != null)
        {
            PrepareVideo(clip);
            yield return PlayVideo();
        }

        // 2) 白屏过渡
        yield return FadeWhite(0f, 1f, 0.18f);

        _videoSurface.gameObject.SetActive(false);

        // 3) 剪影 1.3 → 1.0
        var silhouette = LoadSprite(SilhouettePath);
        var color = LoadSprite(ColorPath);

        if (_portrait != null && silhouette != null)
        {
            _portrait.sprite = silhouette;
            _portrait.gameObject.SetActive(true);

            float t = 0f;

            while (t < RevealDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / RevealDuration));

                _portrait.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, k);
                _portrait.color = new Color(1f, 1f, 1f, k);

                yield return null;
            }

            _portrait.rectTransform.localScale = Vector3.one;
            _portrait.color = Color.white;
        }

        // 白幕淡出，露出剪影
        yield return FadeWhite(1f, 0f, 0.25f);

        // 4) 等一秒换成彩色
        yield return new WaitForSecondsRealtime(HoldBeforeColor);

        if (_portrait != null && color != null)
        {
            _portrait.sprite = color;
            _portrait.rectTransform.localScale = Vector3.one * 1.02f;

            float t = 0f;

            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                _portrait.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1f, Mathf.Clamp01(t / 0.2f));

                yield return null;
            }
        }

        // 5) 确认
        if (_confirm != null)
        {
            _confirm.gameObject.SetActive(true);
            _confirmLabel.text = "确认";
        }

        float wait = 0f;

        while (!_confirmed)
        {
            wait += Time.unscaledDeltaTime;

            // 0.3 秒后任意点击也算确认，防止按钮因层级/射线问题点不到
            if (wait > 0.3f && Input.GetMouseButtonDown(0)) _confirmed = true;

            yield return null;
        }

        yield return FadeBlackout(1f, 0f, 0.2f);

        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        HideAll();

        IsPlaying = false;

        var callback = _onDone;
        _onDone = null;

        callback?.Invoke();
    }

    // ---------------------------------------------------------------- 视频

    private void PrepareVideo(VideoClip clip)
    {
        if (_renderTexture == null)
        {
            _renderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            _renderTexture.Create();
        }

        _videoSurface.texture = _renderTexture;
        _videoSurface.gameObject.SetActive(true);

        _videoPlayer.clip = clip;
        _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        _videoPlayer.targetTexture = _renderTexture;
        _videoPlayer.isLooping = false;
        _videoPlayer.playOnAwake = false;
        _videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
        _videoPlayer.SetDirectAudioVolume(0, 0.8f);
        _videoPlayer.Prepare();
    }

    private IEnumerator PlayVideo()
    {
        float waited = 0f;

        while (!_videoPlayer.isPrepared && waited < 5f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        _videoPlayer.Play();

        float timeout = (float)_videoPlayer.clip.length + 2f;
        float elapsed = 0f;

        while (elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;

            // 点一下可以跳过
            if (Input.GetMouseButtonDown(0)) break;

            if (_videoPlayer.isPlaying && _videoPlayer.frame >= (long)_videoPlayer.frameCount - 1) break;

            yield return null;
        }

        _videoPlayer.Stop();
    }

    // ---------------------------------------------------------------- 过渡

    private IEnumerator FadeWhite(float from, float to, float duration)
    {
        if (_whiteFlash == null) yield break;

        _whiteFlash.gameObject.SetActive(true);

        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);

            _whiteFlash.color = new Color(1f, 1f, 1f, Mathf.Lerp(from, to, k));

            yield return null;
        }

        _whiteFlash.color = new Color(1f, 1f, 1f, to);
    }

    private IEnumerator FadeBlackout(float from, float to, float duration)
    {
        if (_whiteFlash == null) yield break;

        _whiteFlash.gameObject.SetActive(true);

        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);

            _whiteFlash.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k));

            yield return null;
        }
    }

    // ---------------------------------------------------------------- 搭建

    /// <summary>优先按 Sprite 读；如果图片没设成 Sprite，就用 Texture2D 现场建一个。</summary>
    private static Sprite LoadSprite(string path)
    {
        var sprite = Resources.Load<Sprite>(path);

        if (sprite != null) return sprite;

        var texture = Resources.Load<Texture2D>(path);

        if (texture == null) return null;

        Debug.LogWarning($"[GACHA] {path} 不是 Sprite，已用 Texture 现场创建（建议把导入类型改成 Sprite）");

        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }
    private void Build()
    {
        // 没有 EventSystem 时按钮点不到，顺手补一个
        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            var eventSystem = new GameObject("[EventSystem]", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));
            DontDestroyOnLoad(eventSystem);
        }

        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = new GameObject("Root", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        root.transform.SetParent(canvasGo.transform, false);

        var rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        root.GetComponent<Image>().color = Color.black;
        _group = root.GetComponent<CanvasGroup>();

        // 视频面
        var videoGo = new GameObject("Video", typeof(RectTransform), typeof(RawImage));
        videoGo.transform.SetParent(root.transform, false);

        var videoRect = (RectTransform)videoGo.transform;
        videoRect.anchorMin = Vector2.zero;
        videoRect.anchorMax = Vector2.one;
        videoRect.offsetMin = Vector2.zero;
        videoRect.offsetMax = Vector2.zero;

        _videoSurface = videoGo.GetComponent<RawImage>();
        _videoSurface.raycastTarget = false;

        _videoPlayer = videoGo.AddComponent<VideoPlayer>();

        // 白幕
        var whiteGo = new GameObject("White", typeof(RectTransform), typeof(Image));
        whiteGo.transform.SetParent(root.transform, false);

        var whiteRect = (RectTransform)whiteGo.transform;
        whiteRect.anchorMin = Vector2.zero;
        whiteRect.anchorMax = Vector2.one;
        whiteRect.offsetMin = Vector2.zero;
        whiteRect.offsetMax = Vector2.zero;

        _whiteFlash = whiteGo.GetComponent<Image>();
        _whiteFlash.color = new Color(1f, 1f, 1f, 0f);
        _whiteFlash.raycastTarget = false;

        // 立绘
        var portraitGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        portraitGo.transform.SetParent(root.transform, false);

        var portraitRect = (RectTransform)portraitGo.transform;
        portraitRect.anchorMin = new Vector2(0.5f, 0.5f);
        portraitRect.anchorMax = new Vector2(0.5f, 0.5f);
        portraitRect.pivot = new Vector2(0.5f, 0.5f);
        portraitRect.sizeDelta = new Vector2(720f, 900f);

        _portrait = portraitGo.GetComponent<Image>();
        _portrait.preserveAspect = true;
        _portrait.raycastTarget = false;

        // 确认按钮
        var buttonGo = new GameObject("Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(root.transform, false);

        var buttonRect = (RectTransform)buttonGo.transform;
        buttonRect.anchorMin = new Vector2(0.5f, 0f);
        buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.anchoredPosition = new Vector2(0f, 120f);
        buttonRect.sizeDelta = new Vector2(260f, 84f);

        var buttonImage = buttonGo.GetComponent<Image>();
        buttonImage.color = new Color(0.95f, 0.82f, 0.2f, 1f);

        _confirm = buttonGo.GetComponent<Button>();
        _confirm.targetGraphic = buttonImage;
        _confirm.onClick.AddListener(() => _confirmed = true);

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(buttonGo.transform, false);

        var labelRect = (RectTransform)labelGo.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        _confirmLabel = labelGo.GetComponent<Text>();
        _confirmLabel.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 24);
        _confirmLabel.fontSize = 24;
        _confirmLabel.alignment = TextAnchor.MiddleCenter;
        _confirmLabel.color = new Color(0.15f, 0.12f, 0.05f);
        _confirmLabel.text = "确认";
    }

    private void HideAll()
    {
        if (_videoSurface != null) _videoSurface.gameObject.SetActive(false);
        if (_whiteFlash != null) _whiteFlash.gameObject.SetActive(false);
        if (_portrait != null) _portrait.gameObject.SetActive(false);
        if (_confirm != null) _confirm.gameObject.SetActive(false);

        if (_group != null)
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
        }
    }
}
