using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 简单交互音：UI 点击、开宝箱、采集/播种。
/// 文件直接放 Assets/Resources/Audio，按名字加载。
/// UI 点击用全局鼠标检测，避免漏掉运行时生成的按钮。
/// </summary>
public static class GameAudio
{
    private static AudioSource _source;
    private static AudioClip _uiClick;
    private static AudioClip _chest;
    private static AudioClip _gather;
    private static AudioClip _skill1;
    private static AudioClip _exertion;
    private static AudioClip _hurt;
    private static AudioClip _death;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("[GameAudio]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<UiClickWatcher>();
    }

    public static void PlayUiClick()
    {
        EnsureLoaded();
        Play2D(_uiClick, 0.55f);
    }

    public static void PlayChest()
    {
        EnsureLoaded();
        Play2D(_chest, 0.7f);
    }

    public static void PlayGatherPlant()
    {
        EnsureLoaded();
        Play2D(_gather, 0.6f);
    }

    public static void PlaySkill1()
    {
        EnsureLoaded();
        Play2D(_skill1, 0.8f);
    }

    public static void PlayExertion()
    {
        EnsureLoaded();
        Play2D(_exertion, 0.7f);
    }

    public static void PlayHurt()
    {
        EnsureLoaded();
        Play2D(_hurt, 0.8f);
    }

    public static void PlayDeath()
    {
        EnsureLoaded();
        Play2D(_death, 0.9f);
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
        _exertion = Load("Audio/通用发力", "发力");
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

    private static void Play2D(AudioClip clip, float volume)
    {
        if (clip == null) return;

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
}
