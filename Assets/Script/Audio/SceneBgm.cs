using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 场景 BGM：只有主城 GameScenes 播放“布狼牙天下第一”，其他场景静音。
/// 常驻对象，切场景自动切换，带简单淡入淡出。
/// </summary>
public sealed class SceneBgm : MonoBehaviour
{
    private const string MainCityScene = "GameScenes";

    private AudioSource _source;
    private AudioClip _mainCityClip;
    private bool _shouldPlay;
    private bool _warnedMissing;
    private string _lastSceneName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("[SceneBgm]");
        DontDestroyOnLoad(go);
        go.AddComponent<SceneBgm>();
    }

    private void Awake()
    {
        _source = gameObject.AddComponent<AudioSource>();
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.volume = 0f;
        _source.ignoreListenerPause = true;

        _mainCityClip = LoadMainCityClip();

        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply(scene);
    }

    private void Apply(Scene scene)
    {
        _lastSceneName = scene.name;
        _shouldPlay = scene.name == MainCityScene && _mainCityClip != null;

        Debug.Log($"[BGM] scene={scene.name} shouldPlay={_shouldPlay} "
                  + $"clip={(_mainCityClip != null ? _mainCityClip.name : "NULL")}");

        if (_shouldPlay && !_source.isPlaying)
        {
            _source.clip = _mainCityClip;
            _source.volume = AudioTuning.Volume("bgm", 0.45f);
            _source.Play();
        }

        if (scene.name == MainCityScene && _mainCityClip == null && !_warnedMissing)
        {
            _warnedMissing = true;
            Debug.LogWarning("[BGM] 没找到主城 BGM：Assets/Resources/Audio/布狼牙天下第一 - 無限大の小部屋.mp3");
        }
    }

    private void Update()
    {
        // sceneLoaded 偶发漏事件时用当前场景兜底
        var active = SceneManager.GetActiveScene();

        if (active.name != _lastSceneName)
        {
            Apply(active);
        }

        float target = _shouldPlay ? AudioTuning.Volume("bgm", 0.45f) : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.5f);

        if (!_shouldPlay && _source.isPlaying && _source.volume <= 0.001f)
        {
            _source.Stop();
        }
    }

    private static AudioClip LoadMainCityClip()
    {
        var direct = Resources.Load<AudioClip>("Audio/布狼牙天下第一 - 無限大の小部屋");
        if (direct != null) return direct;

        var all = Resources.LoadAll<AudioClip>("Audio");

        foreach (var clip in all)
        {
            if (clip != null && clip.name.Contains("布狼牙")) return clip;
        }

        return null;
    }
}
