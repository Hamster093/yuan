using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 简单交互音：UI 点击、开宝箱、采集/播种、技能/受击/死亡。
/// 音量与延迟从 AudioTuning（Tools/音频/音效调参）读取。
/// </summary>
public static class GameAudio
{
    private static AudioSource _source;
    private static AudioClip _uiClick;
    private static AudioClip _chest;
    private static AudioClip _gather;
    private static AudioClip _skill1;
    private static AudioClip _exertion;
    private static AudioClip _exertion2;
    private static AudioClip _hurt;
    private static AudioClip _death;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("[GameAudio]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<UiClickWatcher>();
        go.AddComponent<AudioScheduler>();
    }

    public static void PlayUiClick()
    {
        EnsureLoaded();
        Play2D(_uiClick, AudioTuning.Volume("ui", 0.55f), AudioTuning.Delay("ui"));
    }

    public static void PlayChest()
    {
        EnsureLoaded();
        Play2D(_chest, AudioTuning.Volume("chest", 0.7f), AudioTuning.Delay("chest"));
    }

    public static void PlayGatherPlant()
    {
        EnsureLoaded();
        Play2D(_gather, AudioTuning.Volume("gather", 0.6f), AudioTuning.Delay("gather"));
    }

    public static void PlaySkill1()
    {
        EnsureLoaded();
        Play2D(_skill1, AudioTuning.Volume("skill1", 0.8f), AudioTuning.Delay("skill1"));
    }

    public static void PlayExertion()
    {
        EnsureLoaded();

        // 通用发力不要每次必响：50% 不播；播的时候在两个发力音里随机
        if (Random.value >= 0.5f) return;

        var clip = Random.value < 0.5f ? _exertion : _exertion2;

        if (clip == null) clip = _exertion;

        Play2D(clip, AudioTuning.Volume("exertion", 0.7f), AudioTuning.Delay("exertion"));
    }

    public static void PlayHurt()
    {
        EnsureLoaded();
        Play2D(_hurt, AudioTuning.Volume("hurt", 0.8f), AudioTuning.Delay("hurt"));
    }

    public static void PlayDeath()
    {
        EnsureLoaded();
        Play2D(_death, AudioTuning.Volume("death", 0.9f), AudioTuning.Delay("death"));
    }

    /// <summary>战斗命中用：3D 定位，支持延迟触发。</summary>
    public static void PlayAtDelayed(AudioClip clip, Vector3 position, float volume, float pitch, float delay)
    {
        if (clip == null) return;

        if (delay > 0f && AudioScheduler.Instance != null)
        {
            AudioScheduler.Instance.PlayAt(clip, position, volume, pitch, delay);
            return;
        }

        AudioScheduler.PlayAtNow(clip, position, volume, pitch);
    }

    private static void EnsureLoaded()
    {
        if (_source != null) return;

        var go = new GameObject("[GameAudioSource]");
        Object.DontDestroyOnLoad(go);

        _source = go.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;

        _uiClick = Load("Audio/UI点击咔哒", "点击");
        _chest = Load("Audio/开宝箱", "宝箱");
        _gather = Load("Audio/采集and播种", "采集");
        _skill1 = Load("Audio/技能1", "技能1");
        _exertion = Load("Audio/通用发力", "通用发力");
        _exertion2 = Load("Audio/通用发力2", "通用发力2");
        _hurt = Load("Audio/受击", "受击");
        _death = Load("Audio/死亡", "死亡");
    }

    private static AudioClip Load(string path, string keyword)
    {
        var direct = Resources.Load<AudioClip>(path);
        if (direct != null) return direct;

        var all = Resources.LoadAll<AudioClip>("Audio");

        foreach (var clip in all)
        {
            if (clip != null && clip.name.Contains(keyword)) return clip;
        }

        return null;
    }

    private static void Play2D(AudioClip clip, float volume, float delay)
    {
        if (clip == null) return;

        if (delay > 0f && AudioScheduler.Instance != null)
        {
            AudioScheduler.Instance.Play2D(clip, volume, delay);
            return;
        }

        _source.pitch = Random.Range(0.97f, 1.03f);
        _source.PlayOneShot(clip, volume);
    }

    private sealed class UiClickWatcher : MonoBehaviour
    {
        private void Update()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current == null) return;
            if (!EventSystem.current.IsPointerOverGameObject()) return;

            PlayUiClick();
        }
    }

    private sealed class AudioScheduler : MonoBehaviour
    {
        public static AudioScheduler Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        public void Play2D(AudioClip clip, float volume, float delay)
        {
            StartCoroutine(Play2DRoutine(clip, volume, delay));
        }

        public void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch, float delay)
        {
            StartCoroutine(PlayAtRoutine(clip, position, volume, pitch, delay));
        }

        private IEnumerator Play2DRoutine(AudioClip clip, float volume, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);

            var source = new GameObject("[DelayedAudio]").AddComponent<AudioSource>();
            Object.DontDestroyOnLoad(source.gameObject);
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = 0f;
            source.Play();
            Object.Destroy(source.gameObject, clip.length + 0.2f);
        }

        private IEnumerator PlayAtRoutine(AudioClip clip, Vector3 position, float volume, float pitch, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);

            PlayAtNow(clip, position, volume, pitch);
        }

        public static void PlayAtNow(AudioClip clip, Vector3 position, float volume, float pitch)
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
}
