using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 刀身拖尾：每帧记录刀刃上多个采样点的世界坐标，连成一条面片带。
/// 和 TrailRenderer 的区别：那是单点朝向摄像机的条带，这是真正的多段面片，
/// 任何视角都能看到完整刀身宽度。
/// </summary>
public sealed class SwordTrailRibbon : MonoBehaviour
{
    [Header("References")]
    [SerializeField, Tooltip("从刀根到刀尖的采样点，顺序必须正确")]
    private Transform[] bladePoints = new Transform[0];

    [SerializeField, Tooltip("留空则自动从父级找 PlayerCombat")]
    private PlayerCombat combat;

    [SerializeField, Tooltip("加法材质，留空用内置的 Custom/SwordTrailRibbon")]
    private Material material;

    [Header("Trail")]
    [SerializeField, Min(0.02f)] private float trailTime = 0.15f;

    [SerializeField, Min(4)] private int maxSamples = 40;

    [SerializeField] private AnimationCurve alphaOverAge =
        AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    [SerializeField] private Color color = Color.white;

    [Header("Emit")]
    [SerializeField] private bool emitDuringAttacks = true;

    [SerializeField] private bool emitDuringSkills = true;

    [SerializeField, Tooltip("0 = 所有技能，1 = 只 Skill1，2 = 只 Skill2")]
    private int skillFilter;

    [SerializeField, Range(0f, 1f)] private float emitStart = 0.1f;

    [SerializeField, Range(0f, 1f)] private float emitEnd = 0.8f;

    [Header("Per-Segment Window")]
    [SerializeField, Tooltip("每段攻击的发射窗口：x = 开始，y = 结束。留空或 (0,0) 用上面的全局值")]
    private Vector2[] attackWindows = new Vector2[3];

    [SerializeField, Tooltip("每个技能的发射窗口：索引 0 = Skill1。留空或 (0,0) 用全局值")]
    private Vector2[] skillWindows = new Vector2[2];

    [SerializeField] private bool debugLogs;

    private struct Sample
    {
        public float time;
        public Vector3[] points;
    }

    private readonly List<Sample> _samples = new List<Sample>();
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
            CollectPoints();
        }

        if (bladePoints == null || bladePoints.Length < 2)
        {
            Debug.LogWarning("[SwordTrail] 至少需要 2 个采样点（刀根 + 刀尖），组件已禁用", this);
            enabled = false;
            return;
        }

        // 面片在世界空间里生成，所以单独建一个不跟随父级的物体
        _trailObject = new GameObject("[SwordTrailMesh]");
        _filter = _trailObject.AddComponent<MeshFilter>();
        _renderer = _trailObject.AddComponent<MeshRenderer>();

        _mesh = new Mesh { name = "SwordTrailMesh" };
        _mesh.MarkDynamic();
        _filter.sharedMesh = _mesh;

        var shader = Shader.Find("Custom/SwordTrailRibbon");
        _instance = material != null ? new Material(material) : new Material(shader);
        _instance.SetColor("_Color", color);

        // 主贴图换成软边 + 丝状条纹的版本；没有就沿用材质上的
        var detail = Resources.Load<Texture2D>("VFX/SwordTrailDetail");

        if (detail != null) _instance.SetTexture("_MainTex", detail);

        // 噪声纹理放在 Resources 里，避免依赖具体的材质引用
        var noise = Resources.Load<Texture2D>("VFX/SwordTrailNoise");

        if (noise != null) _instance.SetTexture("_NoiseTex", noise);

        _renderer.sharedMaterial = _instance;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.enabled = false;
    }

    private void CollectPoints()
    {
        var found = new List<Transform>();

        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child == transform) continue;
            if (child.name.StartsWith("TrailPoint")) found.Add(child);
        }

        found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        bladePoints = found.ToArray();
    }

    private void OnDestroy()
    {
        if (_trailObject != null) Destroy(_trailObject);
        if (_instance != null) Destroy(_instance);
    }

    private void LateUpdate()
    {
        bool emitting = ShouldEmit();

        if (emitting != _wasEmitting)
        {
            if (emitting && debugLogs) Debug.Log("[SwordTrail] emit on");
            _wasEmitting = emitting;
        }

        float now = Time.time;

        if (emitting)
        {
            if (_samples.Count >= maxSamples) _samples.RemoveAt(0);

            var sample = new Sample
            {
                time = now,
                points = new Vector3[bladePoints.Length],
            };

            for (int i = 0; i < bladePoints.Length; i++)
            {
                sample.points[i] = bladePoints[i] != null
                    ? bladePoints[i].position
                    : transform.position;
            }

            _samples.Add(sample);
        }

        // 移除过期样本
        while (_samples.Count > 0 && now - _samples[0].time > trailTime)
        {
            _samples.RemoveAt(0);
        }

        if (_samples.Count < 2)
        {
            _renderer.enabled = false;
            return;
        }

        RebuildMesh(now);
        _renderer.enabled = true;
    }

    private void RebuildMesh(float now)
    {
        int rows = _samples.Count;
        int cols = bladePoints.Length;

        var vertices = new Vector3[rows * cols];
        var uvs = new Vector2[rows * cols];
        var colors = new Color[rows * cols];
        var triangles = new int[(rows - 1) * (cols - 1) * 6];

        for (int r = 0; r < rows; r++)
        {
            var sample = _samples[r];
            float age = Mathf.Clamp01((now - sample.time) / trailTime);
            float alpha = alphaOverAge.Evaluate(age);

            for (int c = 0; c < cols; c++)
            {
                int index = r * cols + c;
                vertices[index] = sample.points[c];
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

        if (combat.CurrentSkill > 0)
        {
            if (!emitDuringSkills) return false;
            if (skillFilter != 0 && skillFilter != combat.CurrentSkill) return false;
            return InWindow(combat.CurrentStateProgress, combat.CurrentSkill - 1, skillWindows);
        }

        if (combat.IsAttacking)
        {
            if (!emitDuringAttacks) return false;
            return InWindow(combat.AttackProgress, combat.CurrentSegment, attackWindows);
        }

        return false;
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
