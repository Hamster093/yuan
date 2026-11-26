using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 按「攻击段」播放刀光。
/// 两种模式，同一段只能选一种：
/// 1. Anchor：直接引用场景里预先摆好的物体，只激活并重播——位置完全由你在场景里调
/// 2. Prefab：运行时实例化，适合同一套特效复用到多段
/// 每段可以单独设置出现时机和存活时长。
/// </summary>
public sealed class AttackVfx : MonoBehaviour
{
    [Serializable]
    public sealed class SegmentVfx
    {
        [Tooltip("场景里预先摆好的刀光物体（推荐）。有它就用它，位置以场景为准")]
        public Transform anchor;

        [Tooltip("没有 anchor 时才会用：运行时实例化的预制体")]
        public GameObject prefab;

        [Tooltip("仅 prefab 模式生效：相对角色的本地位置")]
        public Vector3 localPosition = Vector3.zero;

        [Tooltip("仅 prefab 模式生效：相对角色的本地欧拉角")]
        public Vector3 localEulerAngles = Vector3.zero;

        [Tooltip("仅 prefab 模式生效")]
        public Vector3 localScale = Vector3.one;

        [Range(0f, 1f), Tooltip("攻击片段播到这个进度时出现")]
        public float time = 0.22f;

        [Min(0f), Tooltip("仅 prefab 模式生效：多少秒后销毁。0 = 交给预制体自己管理")]
        public float lifetime = 1.2f;
    }

    [SerializeField, Tooltip("留空自动从本物体查找")]
    private PlayerCombat combat;

    [SerializeField, Tooltip("按攻击段索引配置，第 1 段 = 0。可以加行来扩到更多段")]
    private List<SegmentVfx> segments = new List<SegmentVfx>();

    [SerializeField, Tooltip("实例化后是否挂到角色下面（仅 prefab 模式）")]
    private bool parentToCharacter = true;

    [SerializeField] private bool debugLogs;

    private int _lastSegment = -1;
    private bool _fired;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();

        // 预摆放的实例默认先藏起来，等真正出招时再显示
        foreach (var segment in segments)
        {
            if ( segment?.anchor == null) continue;

            var fade = segment.anchor.GetComponentInChildren<VfxFade>(true);
            if (fade != null && fade.HideOnFinish) continue;

            segment.anchor.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (combat == null) return;

        if (!combat.IsAttacking)
        {
            _lastSegment = -1;
            return;
        }

        int segment = combat.CurrentSegment;

        if (segment != _lastSegment)
        {
            _lastSegment = segment;
            _fired = false;
        }

        if (_fired) return;
        if (segment < 0 || segment >= segments.Count) return;

        var config = segments[segment];
        if (config == null) return;
        if (combat.AttackProgress < config.time) return;

        if (config.anchor != null)
        {
            _fired = true;
            PlayAnchor(config.anchor);
        }
        else if (config.prefab != null)
        {
            _fired = true;
            SpawnPrefab(config);
        }
    }

    private void PlayAnchor(Transform anchor)
    {
        anchor.gameObject.SetActive(true);

        var fade = anchor.GetComponentInChildren<VfxFade>(true);
        if (fade != null)
        {
            fade.Play();
        }

        if (debugLogs) Debug.Log($"[VFX] 第 {_lastSegment + 1} 段播放 anchor: {anchor.name}");
    }

    private void SpawnPrefab(SegmentVfx config)
    {
        Transform parent = parentToCharacter ? transform : null;
        GameObject instance = Instantiate(config.prefab, parent, false);

        var t = instance.transform;
        if (config.localPosition != Vector3.zero) t.localPosition = config.localPosition;
        if (config.localEulerAngles != Vector3.zero) t.localEulerAngles = config.localEulerAngles;
        if (config.localScale != Vector3.one) t.localScale = config.localScale;

        if (config.lifetime > 0f) Destroy(instance, config.lifetime);

        if (debugLogs) Debug.Log($"[VFX] 第 {_lastSegment + 1} 段播放 prefab: {config.prefab.name}");
    }
}
