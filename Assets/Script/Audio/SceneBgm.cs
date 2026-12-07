using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 场景 BGM：只有主城 GameScenes 播放“布狼牙天下第一”，其他场景静音。
/// 常驻对象，切场景自动切换，带简单淡入淡出。
/// </summary>
public sealed class SceneBgm : MonoBehaviour
{
    private const string MainCityScene = "GameScenes";
    private const float TargetVolume = 0.45f;

    private AudioSource _source;
    private AudioClip _mainCityClip;
    private bool _shouldPlay;
    private bool _warnedMissing;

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
        _shouldPlay = scene.name == MainCityScene && _mainCityClip != null;

        if (_shouldPlay && !_source.isPlaying)
        {
            _source.clip = _mainCityClip;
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
        float target = _shouldPlay ? TargetVolume : 0f;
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
