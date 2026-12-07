using UnityEngine;

/// <summary>
/// 跑步脚步：读 Player.PlanarSpeed，> 5 且在地面时循环播放。
/// 跳跃/离地立即淡出，避免在空中继续播跑步声。
/// </summary>
public sealed class PlayerRunAudio : MonoBehaviour
{
    private const float RunThreshold = 5f;

    private Player _player;
    private AudioSource _source;
    private AudioClip _clip;

    private void Awake()
    {
        _player = GetComponent<Player>();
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
        if (_clip == null || _player == null) return;

        if (!_player.IsLocallyControlled)
        {
            _source.Stop();
            _source.volume = 0f;
            return;
        }

        bool running = _player.IsGrounded && _player.PlanarSpeed > RunThreshold;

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
