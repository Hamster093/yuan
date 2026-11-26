using UnityEngine;

/// <summary>
/// 通用特效生命周期：按曲线淡出 + 可选缩放。
/// 两种用法：
/// 1. 临时实例（默认）：播完销毁自己
/// 2. 预先摆在场景里的实例：勾 Hide On Finish，播完隐藏，下次调用 Play() 复用
/// </summary>
public sealed class VfxFade : MonoBehaviour
{
    [SerializeField, Min(0.02f)] private float lifetime = 0.35f;

    [SerializeField, Tooltip("整体缩放随时间变化的曲线（1 = 原大小）")]
    private AnimationCurve scaleOverLife = AnimationCurve.Constant(0f, 1f, 1f);

    [SerializeField, Tooltip("透明度随时间变化的曲线")]
    private AnimationCurve alphaOverLife = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    [SerializeField] private Renderer targetRenderer;

    [SerializeField, Tooltip("勾上：播完隐藏而不是销毁，适合提前摆在场景里的复用实例")]
    private bool hideOnFinish;

    [SerializeField, Tooltip("实例化出来就自动播放。预摆放的复用实例要关掉，由调用方 Play()")]
    private bool playOnAwake = true;

    private Material _material;
    private float _elapsed;
    private Vector3 _baseScale = Vector3.one;

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    /// <summary>当前是否正在播放。</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>播完是隐藏还是销毁。</summary>
    public bool HideOnFinish => hideOnFinish;

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
        if (targetRenderer != null) _material = targetRenderer.material;

        _baseScale = transform.localScale;

        if (hideOnFinish)
        {
            SetVisible(false);
        }
        else if (playOnAwake)
        {
            // 运行时实例化的特效：不用等别人调用，直接开播
            Play();
        }
    }

    /// <summary>从头播放一次。预摆放的实例也用它。</summary>
    public void Play()
    {
        _elapsed = 0f;
        IsPlaying = true;

        transform.localScale = _baseScale;
        SetVisible(true);
        ApplyAlpha(alphaOverLife.Evaluate(0f));
    }

    private void Update()
    {
        if (!IsPlaying) return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / lifetime);

        transform.localScale = _baseScale * scaleOverLife.Evaluate(t);
        ApplyAlpha(alphaOverLife.Evaluate(t));

        if (t < 1f) return;

        IsPlaying = false;

        if (hideOnFinish)
        {
            SetVisible(false);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void SetVisible(bool visible)
    {
        if (targetRenderer != null) targetRenderer.enabled = visible;
    }

    private void ApplyAlpha(float alpha)
    {
        if (_material == null) return;

        Color c = _material.GetColor(ColorId);
        c.a = alpha;
        _material.SetColor(ColorId, c);
    }
}
