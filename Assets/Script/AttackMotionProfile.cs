using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 攻击位移配置：每段攻击由若干个「位移阶段」串起来。
/// 比如第一段往前冲 1.2 m（0.2 s），紧接着后摇再回退 0.4 m（0.15 s）。
/// 阶段按顺序播放，总时长 = 各阶段时长之和。
/// 用 Tools/3C/攻击位移 窗口调整。
/// </summary>
[CreateAssetMenu(menuName = "3C/Attack Motion Profile", fileName = "AttackMotion")]
public sealed class AttackMotionProfile : ScriptableObject
{
    [Serializable]
    public sealed class Phase
    {
        [Tooltip("本阶段开始前的等待时间（秒）。第一段通常填 0，后续阶段用来制造间隔")]
        public float startDelay;

        [Tooltip("沿角色前方的位移（米），负数表示后退")]
        public float distance = 1.2f;

        [Tooltip("横向位移（米）：正数往右，负数往左")]
        public float lateralDistance;

        [Tooltip("本阶段持续时间（秒）")]
        public float duration = 0.25f;

        [Tooltip("速度倍率曲线：横轴是进度 0~1，纵轴是倍率")]
        public AnimationCurve speedCurve = AnimationCurve.Constant(0f, 1f, 1f);

        public float TotalDistance => new Vector2(lateralDistance, distance).magnitude;
    }

    [Serializable]
    public sealed class Segment
    {
        [Tooltip("按顺序播放的位移阶段")]
        public List<Phase> phases = new List<Phase>();
    }

    [SerializeField] private Segment[] segments = new Segment[5];

    public int Count => segments?.Length ?? 0;

    public Segment Get(int index)
    {
        if (segments == null || index < 0 || index >= segments.Length) return null;
        return segments[index];
    }

    public void EnsureSize(int count)
    {
        bool valid = segments != null && segments.Length == count;
        if (valid)
        {
            foreach (var segment in segments)
            {
                if (segment == null) { valid = false; break; }
            }
        }

        if (!valid)
        {
            var resized = new Segment[count];
            for (int i = 0; i < count; i++)
            {
                resized[i] = segments != null && i < segments.Length && segments[i] != null
                    ? segments[i]
                    : new Segment();
            }
            segments = resized;
        }

        foreach (var segment in segments)
        {
            if (segment.phases == null) segment.phases = new List<Phase>();
            if (segment.phases.Count == 0) segment.phases.Add(new Phase());
        }
    }
}
