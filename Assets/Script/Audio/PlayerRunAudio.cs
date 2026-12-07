using UnityEngine;

/// <summary>
/// 跑步脚步循环：直接读 Animator 混合树的 Speed 值，> 5 视为奔跑。
/// 自动挂在 Player 上；远端玩家不播。
/// </summary>
public sealed class PlayerRunAudio : MonoBehaviour
{
    private const float RunThreshold = 5f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private Player _player;
    private PlayerCombat _combat;
    private Animator _animator;
    private AudioSource _source;
    private AudioClip _clip;
    private bool _wasRunning;
    private float _nextLog;

    private void Awake()
    {
        _player = GetComponent<Player>();
        _combat = GetComponent<PlayerCombat>();
        _animator = _combat != null ? _combat.Animator : null;
        if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
        _clip = Resources.Load<AudioClip>("Audio/奔跑");

        if (_clip == null)
        {
            foreach (var candidate in Resources.LoadAll<AudioClip>("Audio"))
            {
                if (candidate != null && candidate.name.Contains("奔跑"))
                {
                    _clip = candidate;
                    break;
                }
            }
        }

        _source = gameObject.AddComponent<AudioSource>();
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.volume = 0f;

        if (_clip == null) Debug.LogWarning("[RUN] 没找到 Resources/Audio/奔跑.mp3");

        Debug.Log($"[RUN] init clip={(_clip != null ? _clip.name : "NULL")} "
                  + $"animator={(_animator != null ? _animator.name : "NULL")} "
                  + $"local={(_player == null || _player.IsLocallyControlled)}");
    }

    private void Update()
    {
        if (_clip == null) return;

        if (_player != null && !_player.IsLocallyControlled)
        {
            _source.Stop();
            _source.volume = 0f;
            return;
        }

        if (_animator == null)
        {
            if (_combat != null && _combat.Animator != null) _animator = _combat.Animator;
            else _animator = GetComponentInChildren<Animator>(true);
        }

        float speed = _player != null ? _player.PlanarSpeed : 0f;

        if (speed <= 0.01f && _animator != null)
        {
            speed = _animator.GetFloat(SpeedHash);
        }

        bool running = speed > RunThreshold;

        if (Time.unscaledTime >= _nextLog)
        {
            _nextLog = Time.unscaledTime + 3f;
            Debug.Log($"[RUN] speed={speed:0.00} running={running} "
                      + $"playing={_source.isPlaying} vol={_source.volume:0.00}");
        }

        if (running != _wasRunning)
        {
            _wasRunning = running;
            float speed = _animator.GetFloat(SpeedHash);
            Debug.Log($"[RUN] running={running} speed={speed:0.00} local={(_player == null || _player.IsLocallyControlled)}");
        }

        if (running && !_source.isPlaying)
        {
            _source.clip = _clip;
            _source.Play();
        }

        float target = running ? AudioTuning.Volume("run", 0.45f) : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.8f);

        if (!running && _source.isPlaying && _source.volume <= 0.001f)
        {
            _source.Stop();
        }
    }
}
