using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 打击特效：在指定攻击段的指定进度，于某个挂点播放一次性特效。
/// 挂点可以按名字在角色层级里查找（例如手部空物体 quanVFX），
/// 也可以直接拖 Transform，避免 prefab 里引用不到场景物体的问题。
/// </summary>
public sealed class HitVfx : MonoBehaviour
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("第几段攻击，0 = 第一段")]
        public int segment;

        [Range(0f, 1f), Tooltip("这一段播到多少进度时触发")]
        public float time = 0.31f;

        [Tooltip("特效预制体")]
        public GameObject prefab;

        [Tooltip("挂点。留空则按 Anchor Name 在角色层级里查找")]
        public Transform anchor;

        [Tooltip("按名字查找挂点（会在自己和所有子物体里找）")]
        public string anchorName = "quanVFX";

        [Tooltip("特效挂到挂点下面（跟随手部）还是留在世界空间")]
        public bool followAnchor = true;

        [Min(0f), Tooltip("多少秒后销毁。0 = 交给特效自己管")]
        public float lifetime = 1f;
    }

    [SerializeField] private PlayerCombat combat;

    [SerializeField] private List<Entry> entries = new List<Entry>();

    [SerializeField] private bool debugLogs;

    private readonly Dictionary<int, Transform> _anchors = new Dictionary<int, Transform>();
    private int _lastSegment = -1;
    private readonly HashSet<int> _fired = new HashSet<int>();

    private void Awake()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
    }

    private void Update()
    {
        if (combat == null || !combat.IsAttacking)
        {
            _lastSegment = -1;
            _fired.Clear();
            return;
        }

        int segment = combat.CurrentSegment;

        if (segment != _lastSegment)
        {
            _lastSegment = segment;
            _fired.Clear();
        }

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry == null || entry.prefab == null) continue;
            if (entry.segment != segment) continue;
            if (_fired.Contains(i)) continue;
            if (combat.AttackProgress < entry.time) continue;

            _fired.Add(i);
            Play(entry, i);
        }
    }

    private bool _warnedMissing;

    private void Play(Entry entry, int index)
    {
        var anchor = ResolveAnchor(entry);
        if (anchor == null)
        {
            // 挂点缺失时只提示一次（默认不刷屏；需要排查时打开 Debug Logs）
            if (!_warnedMissing)
            {
                _warnedMissing = true;

                if (debugLogs)
                {
                    Debug.LogWarning($"[HITVFX] 找不到挂点「{entry.anchorName}」，已跳过该条特效（只提示一次）");
                }
            }

            return;
        }

        Transform parent = entry.followAnchor ? anchor : null;
        GameObject instance = Instantiate(entry.prefab, parent, false);

        if (!entry.followAnchor)
        {
            instance.transform.position = anchor.position;
            instance.transform.rotation = anchor.rotation;
        }
        else
        {
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
        }

        if (entry.lifetime > 0f) Destroy(instance, entry.lifetime);

        if (debugLogs) Debug.Log($"[HITVFX] 第 {entry.segment + 1} 段 播放 {entry.prefab.name}");
    }

    private Transform ResolveAnchor(Entry entry)
    {
        if (entry.anchor != null) return entry.anchor;

        int key = entry.anchorName.GetHashCode();
        if (_anchors.TryGetValue(key, out var cached) && cached != null) return cached;

        Transform found = null;

        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name != entry.anchorName) continue;
            found = t;
            break;
        }

        if (found != null) _anchors[key] = found;
        return found;
    }
}
