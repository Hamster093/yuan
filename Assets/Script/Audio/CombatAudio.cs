using UnityEngine;

/// <summary>
/// 战斗音效：挥砍风声 + 命中分层（肉体/重击/金属/暴击）。
/// 直接从 Resources/Audio/Combat 读，按文件名前缀归类，不需要在 prefab 上挂引用。
///
///   Swing_*.wav        挥砍风声
///   Hit_Flesh_*.wav    普通命中
///   Hit_Heavy_*.wav    重击（靠后的段）
///   Hit_Metal_*.wav    金属命中
///   Hit_Crit_*.wav     暴击叠加层
///
/// 没有对应文件就静默跳过，方便先放占位素材。
/// </summary>
public static class CombatAudio
{
    private const string ResourcePath = "Audio/Combat";

    private static AudioClip[] _swing;
    private static AudioClip[] _flesh;
    private static AudioClip[] _heavy;
    private static AudioClip[] _metal;
    private static AudioClip[] _crit;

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

        EnsureSwingSource();

        _swingSource.pitch = Random.Range(0.94f, 1.05f)
                             * Mathf.Lerp(1.04f, 0.9f, Mathf.Clamp01(segment / 6f));
        _swingSource.PlayOneShot(clip, 0.8f);
    }

    /// <summary>命中：基础层 + 暴击层。metal 由受击碰撞体名判断。</summary>
    public static void PlayHit(Vector3 position, bool crit, bool metal, int segment)
    {
        EnsureLoaded();

        if (Time.unscaledTime < _nextHitAt) return;

        _nextHitAt = Time.unscaledTime + 0.03f;

        var baseClip = metal ? Pick(_metal) : Pick(_flesh);

        // 靠后的段用重击音，没有重击素材就退回普通命中
        if (!metal && segment >= 3)
        {
            baseClip = Pick(_heavy) ?? baseClip;
        }

        if (baseClip != null)
        {
            PlayAt(baseClip, position, Random.Range(0.95f, 1.05f), 0.9f);
        }

        if (crit)
        {
            var critClip = Pick(_crit);

            if (critClip != null)
            {
                PlayAt(critClip, position, Random.Range(0.98f, 1.03f), 0.9f);
            }
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;

        _loaded = true;

        var clips = Resources.LoadAll<AudioClip>(ResourcePath);

        _swing = Filter(clips, "Swing");
        _flesh = Filter(clips, "Hit_Flesh");
        _heavy = Filter(clips, "Hit_Heavy");
        _metal = Filter(clips, "Hit_Metal");
        _crit = Filter(clips, "Crit");

        // 用户提供的正式命中音，优先于程序合成占位
        var fleshClip = Resources.Load<AudioClip>("Audio/击中肉体");

        if (fleshClip != null)
        {
            _flesh = new[] { fleshClip };
            _heavy = _flesh;
        }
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
