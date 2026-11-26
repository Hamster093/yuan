using UnityEngine;

/// <summary>
/// 扇形刀光：程序化生成一个环形扇面网格，在攻击瞬间闪一下再淡出。
/// 形状参数（内径/外径/角度）与 MeleeAttack 的判定完全一致，
/// 所以它既是特效，也是"这一刀打多远、打多宽"的可视化。
/// </summary>
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public sealed class SlashArc : MonoBehaviour
{
    [SerializeField, Min(0f)] private float innerRadius = 0.35f;

    [SerializeField, Min(3)] private int segments = 24;

    [SerializeField, Min(0.05f)] private float duration = 0.25f;

    [SerializeField] private Color color = new Color(0.75f, 0.9f, 1f, 1f);

    [SerializeField] private bool debugLogs = true;

    private Mesh _mesh;
    private MeshRenderer _renderer;
    private Material _material;
    private float _startedAt;
    private float _playDuration = 0.25f;
    private bool _playing;

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

    private void Awake()
    {
        _mesh = new Mesh { name = "SlashArcMesh" };
        GetComponent<MeshFilter>().mesh = _mesh;

        _renderer = GetComponent<MeshRenderer>();
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.enabled = false;

        if (Application.isPlaying)
        {
            _material = _renderer.material;
        }
    }

    /// <summary>播放一次，使用组件上配置的持续时长。</summary>
    public void Play(float radius, float angleDeg)
    {
        Play(radius, angleDeg, duration);
    }

    /// <summary>播放一次。radius 是外径，angleDeg 是扇形张角，playDuration 覆盖组件上的时长。</summary>
    public void Play(float radius, float angleDeg, float playDuration)
    {
        if (_renderer == null) return;

        _playDuration = Mathf.Max(0.02f, playDuration);
        BuildMesh(radius, angleDeg);

        _startedAt = Time.time;
        _playing = true;
        _renderer.enabled = true;

        ApplyAlpha(1f);

        if (debugLogs)
        {
            string shaderName = _material != null && _material.shader != null ? _material.shader.name : "null";
            Debug.Log($"[ARC] play r={radius} a={angleDeg} dur={_playDuration} shader={shaderName} bounds={_mesh.bounds.size}");
        }
    }

    private void Update()
    {
        if (!_playing) return;

        float t = (Time.time - _startedAt) / _playDuration;
        if (t >= 1f)
        {
            _playing = false;
            _renderer.enabled = false;
            return;
        }

        // 前 30% 保持全亮，之后线性淡出
        float alpha = t < 0.3f ? 1f : 1f - (t - 0.3f) / 0.7f;
        ApplyAlpha(alpha);
    }

    private void ApplyAlpha(float alpha)
    {
        if (_material == null) return;

        Color c = color;
        c.a *= alpha;
        _material.SetColor(TintColorId, c);
    }

    private void BuildMesh(float radius, float angleDeg)
    {
        radius = Mathf.Max(radius, innerRadius + 0.01f);

        int count = segments + 1;
        var vertices = new Vector3[count * 2];
        var uvs = new Vector2[count * 2];
        var triangles = new int[segments * 6];

        float half = angleDeg * 0.5f * Mathf.Deg2Rad;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)segments;
            float a = Mathf.Lerp(-half, half, t);

            // 本地空间：+Z 为正前方，XZ 平面
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            vertices[i * 2] = dir * innerRadius;
            vertices[i * 2 + 1] = dir * radius;

            uvs[i * 2] = new Vector2(t, 0f);
            uvs[i * 2 + 1] = new Vector2(t, 1f);
        }

        for (int i = 0; i < segments; i++)
        {
            int v = i * 2;
            int tri = i * 6;

            triangles[tri] = v;
            triangles[tri + 1] = v + 1;
            triangles[tri + 2] = v + 2;

            triangles[tri + 3] = v + 2;
            triangles[tri + 4] = v + 1;
            triangles[tri + 5] = v + 3;
        }

        _mesh.Clear();
        _mesh.vertices = vertices;
        _mesh.uv = uvs;
        _mesh.triangles = triangles;
        _mesh.RecalculateBounds();
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }
}
