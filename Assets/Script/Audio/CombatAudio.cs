using UnityEngine;

/// <summary>
/// 战斗音效：挥砍风声 + 统一命中音。
/// 命中优先使用 Resources/Audio/击中肉体；没有时才回退 Combat/Hit_Flesh。
/// 无金属命中、无暴击特殊音。
/// </summary>
public static class CombatAudio
{
    private const string ResourcePath = "Audio/Combat";

    private static AudioClip[] _swing;
    private static AudioClip[] _flesh;

    private static bool _loaded;
    private static AudioSource _swingSource;
    private static float _nextHitAt;
    private static float _nextSwingAt;

    /// <summary>攻击段起手：播挥砍风声。段越靠后音调略低一点。</summary>
    public static void PlaySwing(Vector3 position, int segment)
    {
        EnsureLoaded();

        if (Time.unscaledTime < _nextSwingAt) return;

        _nextSwingAt = Time.unscaledTime + 0.05f;

        var clip = Pick(_swing);

        if (clip == null) return;

        float volume = AudioTuning.Volume("swing", 0.8f);
        float delay = AudioTuning.Delay("swing");
        float pitch = Random.Range(0.94f, 1.05f)
                      * Mathf.Lerp(1.04f, 0.9f, Mathf.Clamp01(segment / 6f));

        if (delay > 0f)
        {
            GameAudio.PlayAtDelayed(clip, position, volume, pitch, delay);
            return;
        }

        EnsureSwingSource();
        _swingSource.pitch = pitch;
        _swingSource.PlayOneShot(clip, volume);
    }

    /// <summary>命中：统一使用击中肉体音效；无金属/暴击特殊音。</summary>
    public static void PlayHit(Vector3 position, bool crit, bool metal, int segment)
    {
        EnsureLoaded();

        if (Time.unscaledTime < _nextHitAt) return;

        _nextHitAt = Time.unscaledTime + 0.03f;

        var baseClip = Pick(_flesh);

        if (baseClip != null)
        {
            GameAudio.PlayAtDelayed(
                baseClip,
                position,
                AudioTuning.Volume("hit", 0.9f),
                Random.Range(0.95f, 1.05f),
                AudioTuning.Delay("hit"));
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;

        _loaded = true;

        var clips = Resources.LoadAll<AudioClip>(ResourcePath);

        _swing = Filter(clips, "Swing");
        _flesh = Filter(clips, "Hit_Flesh");

        // 用户提供的正式命中音，优先于程序合成占位
        var fleshClip = Resources.Load<AudioClip>("Audio/击中肉体");

        if (fleshClip != null) _flesh = new[] { fleshClip };
    }

    private static AudioClip[] Filter(AudioClip[] clips, string keyword)
    {
        if (clips == null || clips.Length == 0) return null;

        int count = 0;

        foreach (var clip in clips)
        {
            if (clip != null && clip.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) count++;
        }

        if (count == 0) return null;

        var result = new AudioClip[count];
        int index = 0;

        foreach (var clip in clips)
        {
            if (clip != null && clip.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                result[index++] = clip;
            }
        }

        return result;
    }

    private static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;

        return clips[Random.Range(0, clips.Length)];
    }

    private static void EnsureSwingSource()
    {
        if (_swingSource != null) return;

        var go = new GameObject("[CombatAudio]");
        Object.DontDestroyOnLoad(go);

        _swingSource = go.AddComponent<AudioSource>();
        _swingSource.playOnAwake = false;
        _swingSource.spatialBlend = 0f;
        _swingSource.volume = 0.8f;
    }

    private static void PlayAt(AudioClip clip, Vector3 position, float pitch, float volume)
    {
        if (clip == null) return;

        var go = new GameObject($"[HitAudio] {clip.name}");
        go.transform.position = position;

        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.pitch = pitch;
        source.volume = volume;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 25f;
        source.dopplerLevel = 0f;
        source.Play();

        Object.Destroy(go, clip.length / Mathf.Max(0.1f, Mathf.Abs(pitch)) + 0.2f);
    }
}
