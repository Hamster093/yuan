using UnityEngine;

/// <summary>
/// 顿帧（hitstop）：命中瞬间把时间缩放到很低，持续很短的时间，再恢复。
/// 用不受 timeScale 影响的方式计时，所以自己不会被冻住。
/// </summary>
public static class HitStop
{
    private const string RunnerName = "[HitStopRunner]";

    private static HitStopRunner _runner;

    /// <summary>触发一次顿帧。duration 是真实时间（秒），scale 是缩放后的时间倍率。</summary>
    public static void Play(float duration = 0.05f, float scale = 0.05f)
    {
        if (duration <= 0f) return;

        if (_runner == null)
        {
            var go = new GameObject(RunnerName);
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<HitStopRunner>();
        }

        _runner.Begin(duration, scale);
    }

    private sealed class HitStopRunner : MonoBehaviour
    {
        private float _endTime;
        private float _baseScale = 1f;
        private bool _active;

        public void Begin(float duration, float scale)
        {
            // 已经在顿帧中：只延长，不叠加
            if (!_active)
            {
                _baseScale = Time.timeScale;
                _active = true;
            }

            _endTime = Mathf.Max(_endTime, Time.unscaledTime + duration);
            Time.timeScale = Mathf.Clamp(scale, 0.01f, 1f);
        }

        private void Update()
        {
            if (!_active) return;
            if (Time.unscaledTime < _endTime) return;

            Time.timeScale = _baseScale;
            _active = false;
        }

        private void OnDisable()
        {
            if (_active) Time.timeScale = _baseScale;
            _active = false;
        }
    }
}
