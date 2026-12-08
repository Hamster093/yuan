using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 守岸人武器专用的刀光拖尾。
/// 守岸人的剑没有手摆 TrailPoint，所以按武器 BoxCollider 自动生成
/// 从剑根到剑尖的采样点，再连成多段面片带。
/// </summary>
public sealed class ShorekeeperSwordTrail : MonoBehaviour
{
    [SerializeField, Tooltip("留空自动从父级找 PlayerCombat")]
    private PlayerCombat combat;

    [Header("Blade Points")]
    [SerializeField, Tooltip("手摆的采样点，顺序：剑根 → 剑尖。留空不会生成拖尾")]
    private Transform[] bladePoints = new Transform[0];

    [Header("Trail")]
    [SerializeField, Min(0.02f)] private float trailTime = 0.16f;

    [SerializeField, Tooltip("逐段拖尾时长（秒）；0 = 用全局 Trail Time")]
    private float[] segmentTrailTime = new float[7];

    [SerializeField, Min(4)] private int maxSamples = 40;

    [SerializeField] private AnimationCurve alphaOverAge =
        AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    [SerializeField] private Color color = new Color(0.55f, 0.8f, 1f, 1f);

    [SerializeField] private Color tailColor = new Color(0.15f, 0.35f, 0.85f, 1f);

    [SerializeField, Min(0f)] private float strength = 2.2f;

    [Header("Look")]
    [SerializeField, Tooltip("主贴图；留空用 Resources/VFX/SwordTrailDetail")]
    private Texture2D mainTexture;

    [SerializeField, Tooltip("噪声贴图；留空用 Resources/VFX/SwordTrailNoise")]
    private Texture2D noiseTexture;

    [SerializeField, Range(0.01f, 0.5f)] private float edgeSoftness = 0.18f;

    [SerializeField, Min(0f)] private float noiseScale = 1.5f;

    [SerializeField, Range(0f, 1f)] private float noiseStrength = 0.45f;

    [SerializeField, Min(0f)] private float scrollSpeed = 0.6f;

    [Header("Path Smoothing")]
    [SerializeField, Range(0f, 0.9f), Tooltip("沿时间方向平滑轨迹：0 = 原样，越大越平（可能略微收缩）")]
    private float pathSmoothing = 0.35f;

    [SerializeField, Range(0, 4), Tooltip("平滑迭代次数")]
    private int smoothingPasses = 2;

    [Header("Shape")]
    [SerializeField, Min(0f), Tooltip("主贴图沿拖尾方向流动的速度")]
    private float textureScroll = 0.25f;

    [SerializeField, Tooltip("拖尾宽度随年龄收缩：1 = 不变；尾巴收窄可减少圆锥感")]
    private AnimationCurve widthOverAge = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.45f);

    [Header("Head / Tail")]
    [SerializeField, Min(0f), Tooltip("刀头高光强度")]
    private float headBoost = 1.2f;

    [SerializeField, Range(0f, 1f), Tooltip("尾部噪声侵蚀强度")]
    private float tailErosion = 0.5f;

    [Header("Emit")]
    [SerializeField] private bool emitDuringAttacks = true;

    [SerializeField] private bool emitDuringSkills = true;

    [SerializeField, Range(0f, 1f)] private float emitStart = 0.08f;

    [SerializeField, Range(0f, 1f)] private float emitEnd = 0.8f;

    [SerializeField, Tooltip("每段攻击是否生成拖尾；替换成预制体刀光的段可以关掉")]
    private bool[] attackEnabled = { true, true, true, true, true, true, true };

    [SerializeField, Tooltip("每段攻击的发射窗口：x = 开始进度，y = 结束进度；y <= x 时用全局值")]
    private Vector2[] attackWindows = new Vector2[7];

    [SerializeField, Tooltip("每个技能的发射窗口：索引 0 = Skill1；y <= x 时用全局值")]
    private Vector2[] skillWindows = new Vector2[2];

    [SerializeField, Tooltip("冲刺攻击的发射窗口；y <= x 时用全局值")]
    private Vector2 dashAttackWindow = new Vector2(0.1f, 0.7f);

    [SerializeField, Tooltip("上挑攻击的发射窗口；y <= x 时用全局值")]
    private Vector2 upperAttackWindow = new Vector2(0.1f, 0.7f);

    [SerializeField] private bool debugLogs;

    private struct Sample
    {
        public float time;
        public Vector3[] points;
    }

    private readonly List<Sample> _samples = new List<Sample>();
    private Transform[] _points;
    private Mesh _mesh;
    private MeshFilter _filter;
    private MeshRenderer _renderer;
    private GameObject _trailObject;
    private Material _instance;
    private bool _wasEmitting;

    private void Awake()
    {
        if (combat == null) combat = GetComponentInParent<PlayerCombat>();

        if (bladePoints == null || bladePoints.Length < 2)
        {
            Debug.LogWarning("[ShorekeeperTrail] 请在预制体上给 bladePoints 拖入至少 2 个采样点（剑根 → 剑尖）", this);
            enabled = false;
            return;
        }

        _points = bladePoints;

        _trailObject = new GameObject("[ShorekeeperTrailMesh]");
        _filter = _trailObject.AddComponent<MeshFilter>();
        _renderer = _trailObject.AddComponent<MeshRenderer>();

        _mesh = new Mesh { name = "ShorekeeperTrailMesh" };
        _mesh.MarkDynamic();
        _filter.sharedMesh = _mesh;

        var shader = Shader.Find("Custom/ShorekeeperTrail");

        if (shader == null) shader = Shader.Find("Custom/SwordTrailRibbon");

        _instance = new Material(shader);
        _instance.SetColor("_Color", color);
        _instance.SetColor("_ColorEnd", tailColor);
        _instance.SetFloat("_Strength", strength);
        _instance.SetFloat("_EdgeSoftness", edgeSoftness);
        _instance.SetFloat("_NoiseScale", noiseScale);
        _instance.SetFloat("_NoiseStrength", noiseStrength);
        _instance.SetFloat("_ScrollSpeed", scrollSpeed);
        _instance.SetFloat("_TextureScroll", textureScroll);
        _instance.SetFloat("_HeadBoost", headBoost);
        _instance.SetFloat("_TailErosion", tailErosion);

        if (mainTexture != null)
        {
            _instance.SetTexture("_MainTex", mainTexture);
        }
        else
        {
            var detail = Resources.Load<Texture2D>("VFX/SwordTrailDetail");
            if (detail != null) _instance.SetTexture("_MainTex", detail);
        }

        if (noiseTexture != null)
        {
            _instance.SetTexture("_NoiseTex", noiseTexture);
        }
        else
        {
            var noise = Resources.Load<Texture2D>("VFX/SwordTrailNoise");
            if (noise != null) _instance.SetTexture("_NoiseTex", noise);
        }

        _renderer.sharedMaterial = _instance;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (_trailObject != null) Destroy(_trailObject);
        if (_instance != null) Destroy(_instance);
    }

    private void OnDisable()
    {
        // 拖尾 mesh 是世界空间里的独立物体，模型被 SetActive(false) 时
        // LateUpdate 不再跑，最后一片刀光会冻在原地；这里主动清掉。
        _samples.Clear();
        _wasEmitting = false;

        if (_renderer != null) _renderer.enabled = false;
        if (_mesh != null) _mesh.Clear();
    }

    private void LateUpdate()
    {
        if (combat == null)
        {
            combat = GetComponentInParent<PlayerCombat>();
            if (combat == null) return;
        }

        bool emitting = ShouldEmit();

        if (emitting != _wasEmitting)
        {
            if (emitting && debugLogs) Debug.Log("[ShorekeeperTrail] emit on");
            _wasEmitting = emitting;
        }

        float now = Time.time;

        if (emitting)
        {
            if (_samples.Count >= maxSamples) _samples.RemoveAt(0);

            var sample = new Sample
            {
                time = now,
                points = new Vector3[_points.Length],
            };

            for (int i = 0; i < _points.Length; i++)
            {
                sample.points[i] = _points[i] != null ? _points[i].position : transform.position;
            }

            _samples.Add(sample);
        }

        float activeTrailTime = ResolveTrailTime();

        while (_samples.Count > 0 && now - _samples[0].time > activeTrailTime)
        {
            _samples.RemoveAt(0);
        }

        if (_samples.Count < 2)
        {
            _renderer.enabled = false;
            return;
        }

        RebuildMesh(now, activeTrailTime);
        _renderer.enabled = true;
    }

    /// <summary>逐段拖尾时长：段上配了非 0 值就用它，否则用全局。</summary>
    private float ResolveTrailTime()
    {
        if (combat != null && combat.IsAttacking)
        {
            int segment = combat.CurrentSegment;

            if (segmentTrailTime != null
                && segment >= 0
                && segment < segmentTrailTime.Length
                && segmentTrailTime[segment] > 0f)
            {
                return segmentTrailTime[segment];
            }
        }

        return trailTime;
    }

    private void RebuildMesh(float now, float activeTrailTime)
    {
        int rows = _samples.Count;
        int cols = _points.Length;
        var vertices = new Vector3[rows * cols];
        var uvs = new Vector2[rows * cols];
        var colors = new Color[rows * cols];
        var triangles = new int[(rows - 1) * (cols - 1) * 6];

        for (int r = 0; r < rows; r++)
        {
            var sample = _samples[r];
            float age = Mathf.Clamp01((now - sample.time) / Mathf.Max(0.02f, activeTrailTime));
            float alpha = alphaOverAge != null ? alphaOverAge.Evaluate(age) : 1f - age;

            // 宽度沿年龄收缩：尾巴收窄，减少整圈扫出的圆锥感
            float width = widthOverAge != null ? Mathf.Max(0.05f, widthOverAge.Evaluate(age)) : 1f;
            Vector3 center = Vector3.zero;

            for (int c = 0; c < cols; c++) center += sample.points[c];

            center /= cols;

            for (int c = 0; c < cols; c++)
            {
                int index = r * cols + c;
                vertices[index] = center + (sample.points[c] - center) * width;
                uvs[index] = new Vector2(age, c / (float)(cols - 1));
                colors[index] = new Color(1f, 1f, 1f, alpha);
            }
        }

        int tri = 0;
        for (int r = 0; r < rows - 1; r++)
        {
            for (int c = 0; c < cols - 1; c++)
            {
                int a = r * cols + c;
                int b = a + 1;
                int d = (r + 1) * cols + c;
                int e = d + 1;

                triangles[tri++] = a;
                triangles[tri++] = d;
                triangles[tri++] = e;

                triangles[tri++] = a;
                triangles[tri++] = e;
                triangles[tri++] = b;
            }
        }

        // 沿时间方向做拉普拉斯平滑：保留最新/最旧两排，只压中间的高频抖动
        if (pathSmoothing > 0f && smoothingPasses > 0 && rows > 2)
        {
            var source = new Vector3[vertices.Length];

            for (int pass = 0; pass < smoothingPasses; pass++)
            {
                System.Array.Copy(vertices, source, vertices.Length);

                for (int r = 1; r < rows - 1; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int index = r * cols + c;
                        Vector3 average = (source[index - cols] + source[index + cols]) * 0.5f;
                        vertices[index] = Vector3.Lerp(source[index], average, pathSmoothing);
                    }
                }
            }
        }

        _mesh.Clear();
        _mesh.vertices = vertices;
        _mesh.uv = uvs;
        _mesh.colors = colors;
        _mesh.triangles = triangles;
        _mesh.RecalculateBounds();
    }

    private bool ShouldEmit()
    {
        if (combat == null) return false;

        if (combat.IsInDashAttack)
        {
            return emitDuringAttacks && InWindow(combat.CurrentStateProgress, dashAttackWindow);
        }

        if (combat.IsInUpperAttack)
        {
            return emitDuringAttacks && InWindow(combat.CurrentStateProgress, upperAttackWindow);
        }

        if (combat.CurrentSkill > 0)
        {
            if (!emitDuringSkills) return false;
            return InWindow(combat.CurrentStateProgress, combat.CurrentSkill - 1, skillWindows);
        }

        if (combat.IsAttacking)
        {
            if (!emitDuringAttacks) return false;

            int segment = combat.CurrentSegment;

            if (attackEnabled != null
                && segment >= 0
                && segment < attackEnabled.Length
                && !attackEnabled[segment])
            {
                return false;
            }

            return InWindow(combat.AttackProgress, segment, attackWindows);
        }

        return false;
    }

    private bool InWindow(float progress, Vector2 window)
    {
        if (window.y <= window.x) window = new Vector2(emitStart, emitEnd);
        return progress >= window.x && progress <= window.y;
    }

    private bool InWindow(float progress, int index, Vector2[] overrides)
    {
        Vector2 window = ResolveWindow(index, overrides);
        return progress >= window.x && progress <= window.y;
    }

    private Vector2 ResolveWindow(int index, Vector2[] overrides)
    {
        if (overrides != null && index >= 0 && index < overrides.Length)
        {
            var custom = overrides[index];
            if (custom.y > custom.x) return custom;
        }

        return new Vector2(emitStart, emitEnd);
    }
}
