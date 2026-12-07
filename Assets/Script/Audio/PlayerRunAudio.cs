using UnityEngine;

/// <summary>
/// 跑步脚步循环：直接读 Animator 混合树的 Speed 值，> 5 视为奔跑。
/// 自动挂在 Player 上；远端玩家不播。
/// </summary>
public sealed class PlayerRunAudio : MonoBehaviour
{
    private const float RunThreshold = 5f;
    private const float TargetVolume = 0.45f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private Player _player;
    private Animator _animator;
    private AudioSource _source;
    private AudioClip _clip;

    private void Awake()
    {
        _player = GetComponent<Player>();
        _animator = GetComponentInChildren<Animator>(true);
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

        if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
        if (_animator == null) return;

        bool running = _animator.GetFloat(SpeedHash) > RunThreshold;

        if (running && !_source.isPlaying)
        {
            _source.clip = _clip;
            _source.Play();
        }

        float target = running ? TargetVolume : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.8f);

        if (!running && _source.isPlaying && _source.volume <= 0.001f)
        {
            _source.Stop();
        }
    }
}
