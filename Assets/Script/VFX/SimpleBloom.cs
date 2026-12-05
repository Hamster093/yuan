using UnityEngine;

/// <summary>
/// 不依赖 Post Processing Stack 的轻量 Bloom（Built-in RP，OnRenderImage）。
/// 自动挂到主相机上，专门给刀光/发光特效补泛光。
/// 参数在运行时相机 Inspector 里可调。
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class SimpleBloom : MonoBehaviour
{
    [SerializeField, Tooltip("留空用 Shader.Find(Hidden/SimpleBloom)")]
    private Shader bloomShader;

    [SerializeField] private bool enable = true;

    [SerializeField, Range(0f, 4f), Tooltip("亮度阈值")]
    private float threshold = 0.9f;

    [SerializeField, Range(0f, 4f), Tooltip("泛光强度")]
    private float intensity = 0.8f;

    [SerializeField, Range(0f, 8f), Tooltip("模糊半径")]
    private float blurSize = 1.5f;

    [SerializeField, Range(1, 4)] private int iterations = 2;

    private Material _material;

    private static readonly int ThresholdId = Shader.PropertyToID("_Threshold");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int BlurSizeId = Shader.PropertyToID("_BlurSize");
    private static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var camera = Camera.main;

        if (camera != null && camera.GetComponent<SimpleBloom>() == null)
        {
            camera.gameObject.AddComponent<SimpleBloom>();
        }
    }

    private void Awake()
    {
        var shader = bloomShader != null ? bloomShader : Shader.Find("Hidden/SimpleBloom");

        if (shader != null)
        {
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!enable || _material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        int width = Mathf.Max(1, source.width / 2);
        int height = Mathf.Max(1, source.height / 2);
        var format = RenderTextureFormat.Default;

        if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
        {
            format = RenderTextureFormat.DefaultHDR;
        }

        var bright = RenderTexture.GetTemporary(width, height, 0, format);
        var ping = RenderTexture.GetTemporary(width, height, 0, format);
        var pong = RenderTexture.GetTemporary(width, height, 0, format);

        _material.SetFloat(ThresholdId, threshold);
        Graphics.Blit(source, bright, _material, 0);

        _material.SetFloat(BlurSizeId, blurSize);
        var from = bright;
        var to = ping;

        for (int i = 0; i < iterations; i++)
        {
            Graphics.Blit(from, to, _material, 1);

            var swap = from;
            from = to;
            to = swap;

            Graphics.Blit(from, to, _material, 2);

            swap = from;
            from = to;
            to = swap;
        }

        _material.SetTexture(BloomTexId, from);
        _material.SetFloat(IntensityId, intensity);
        Graphics.Blit(source, destination, _material, 3);

        RenderTexture.ReleaseTemporary(bright);
        RenderTexture.ReleaseTemporary(ping);
        RenderTexture.ReleaseTemporary(pong);
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }
}
