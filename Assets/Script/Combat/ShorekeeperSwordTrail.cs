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

    [Header("Trail")]
    [SerializeField, Min(0.02f)] private float trailTime = 0.16f;

    [SerializeField, Min(4)] private int maxSamples = 40;

    [SerializeField] private AnimationCurve alphaOverAge =
        AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    [SerializeField] private Color color = new Color(0.55f, 0.8f, 1f, 1f);

    [SerializeField] private Color tailColor = new Color(0.15f, 0.35f, 0.85f, 1f);

    [SerializeField, Min(0f)] private float strength = 2.2f;

    [Header("Emit")]
    [SerializeField] private bool emitDuringAttacks = true;

    [SerializeField] private bool emitDuringSkills = true;

    [SerializeField, Range(0f, 1f)] private float emitStart = 0.08f;

    [SerializeField, Range(0f, 1f)] private float emitEnd = 0.8f;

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

        CollectPoints();

        if (_points == null || _points.Length < 2)
        {
            Debug.LogWarning("[ShorekeeperTrail] 没找到武器 BoxCollider，无法生成刀光采样点", this);
            enabled = false;
            return;
        }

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

        var detail = Resources.Load<Texture2D>("VFX/SwordTrailDetail");
        if (detail != null) _instance.SetTexture("_MainTex", detail);

        var noise = Resources.Load<Texture2D>("VFX/SwordTrailNoise");
        if (noise != null) _instance.SetTexture("_NoiseTex", noise);

        _renderer.sharedMaterial = _instance;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.enabled = false;
    }

    /// <summary>用武器碰撞盒生成本地 Y 轴方向上的 6 个采样点。</summary>
    private void CollectPoints()
    {
        var box = GetComponent<BoxCollider>();

        if (box == null) box = GetComponentInChildren<BoxCollider>();

        if (box == null) return;

        const int count = 6;
        var points = new List<Transform>(count);

        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            Vector3 local = box.center + Vector3.up * Mathf.Lerp(-box.size.y * 0.5f, box.size.y * 0.5f, t);
            Vector3 world = box.transform.TransformPoint(local);

            var point = new GameObject($"TrailPoint{i}");
            point.transform.SetParent(transform, true);
            point.transform.position = world;

            points.Add(point.transform);
        }

        _points = points.ToArray();
    }

    private void OnDestroy()
    {
        if (_trailObject != null) Destroy(_trailObject);
        if (_instance != null) Destroy(_instance);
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
        int cols = _points.Length;

        var vertices = new Vector3[rows * cols];
        var uvs = new Vector2[rows * cols];
        var colors = new Color[rows * cols];
        var triangles = new int[(rows - 1) * (cols - 1) * 6];

        for (int r = 0; r < rows; r++)
        {
            var sample = _samples[r];
            float age = Mathf.Clamp01((now - sample.time) / trailTime);
            float alpha = alphaOverAge != null ? alphaOverAge.Evaluate(age) : 1f - age;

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
            return emitDuringSkills
                   && InWindow(combat.CurrentStateProgress);
        }

        if (combat.IsAttacking)
        {
            return emitDuringAttacks
                   && InWindow(combat.AttackProgress);
        }

        return false;
    }

    private bool InWindow(float progress)
    {
        return progress >= emitStart && progress <= emitEnd;
    }
}
