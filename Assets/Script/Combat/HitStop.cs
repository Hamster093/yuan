using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 顿帧（hitstop / hitlag）：命中瞬间让动作"停住"几帧，再恢复。
///
/// 两种模式：
///   Play(duration, scale)  — 全局时间缩放，冻结场景里的一切（旧方案，MeleeAttack 在用）
///   Freeze(duration, animators) — 只冻结指定 Animator（攻击者 + 受击者），
///                                  相机震动、粒子、UI、其它敌人照常走（新方案，武器命中用）
///
/// 计时全部用 Time.unscaledTime，自己不会被冻住。
/// </summary>
public static class HitStop
{
    private const string RunnerName = "[HitStopRunner]";

    private static HitStopRunner _runner;

    /// <summary>触发一次全局顿帧。duration 是真实时间（秒），scale 是时间倍率。</summary>
    public static void Play(float duration = 0.05f, float scale = 0.05f)
    {
        if (duration <= 0f) return;

        EnsureRunner();
        _runner.PlayGlobal(duration, scale);
    }

    /// <summary>
    /// 只冻结这些 Animator。duration 是真实时间（秒）。
    /// 重复冻结同一个 Animator 会延长到时，不会叠加或提前恢复。
    /// </summary>
    public static void Freeze(float duration, params Animator[] animators)
    {
        if (duration <= 0f || animators == null || animators.Length == 0) return;

        EnsureRunner();
        _runner.Freeze(duration, animators);
    }

    private static void EnsureRunner()
    {
        if (_runner != null) return;

        var go = new GameObject(RunnerName);
        Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<HitStopRunner>();
    }

    private sealed class HitStopRunner : MonoBehaviour
    {
        // ── 全局时间缩放 ──
        private float _endTime;
        private float _baseScale = 1f;
        private bool _globalActive;

        // ── 逐 Animator 冻结 ──
        private readonly Dictionary<Animator, float> _freezeUntil = new Dictionary<Animator, float>();
        private readonly Dictionary<Animator, float> _savedSpeeds = new Dictionary<Animator, float>();
        private readonly List<Animator> _release = new List<Animator>();

        public void PlayGlobal(float duration, float scale)
        {
            // 已经在顿帧中：只延长，不叠加
            if (!_globalActive)
            {
                _baseScale = Time.timeScale;
                _globalActive = true;
            }

            _endTime = Mathf.Max(_endTime, Time.unscaledTime + duration);
            Time.timeScale = Mathf.Clamp(scale, 0.01f, 1f);
        }

        public void Freeze(float duration, Animator[] animators)
        {
            float until = Time.unscaledTime + duration;

            foreach (var animator in animators)
            {
                if (animator == null) continue;

                if (!_freezeUntil.TryGetValue(animator, out float current))
                {
                    _savedSpeeds[animator] = animator.speed;
                }

                _freezeUntil[animator] = Mathf.Max(current, until);
                animator.speed = 0f;
            }
        }

        private void Update()
        {
            UpdateGlobal();
            UpdateFreezes();
        }

        private void UpdateGlobal()
        {
            if (!_globalActive) return;
            if (Time.unscaledTime < _endTime) return;

            Time.timeScale = _baseScale;
            _globalActive = false;
        }

        private void UpdateFreezes()
        {
            if (_freezeUntil.Count == 0) return;

            float now = Time.unscaledTime;
            _release.Clear();

            foreach (var pair in _freezeUntil)
            {
                var animator = pair.Key;

                if (animator == null)
                {
                    _release.Add(animator);
                    continue;
                }

                if (now < pair.Value)
                {
                    animator.speed = 0f;
                    continue;
                }

                animator.speed = _savedSpeeds.TryGetValue(animator, out float speed) ? speed : 1f;
                _release.Add(animator);
            }

            foreach (var animator in _release)
            {
                _freezeUntil.Remove(animator);
                _savedSpeeds.Remove(animator);
            }
        }

        private void OnDisable()
        {
            if (_globalActive) Time.timeScale = _baseScale;
            _globalActive = false;

            foreach (var pair in _savedSpeeds)
            {
                if (pair.Key != null) pair.Key.speed = pair.Value;
            }

            _freezeUntil.Clear();
            _savedSpeeds.Clear();
        }
    }
}
