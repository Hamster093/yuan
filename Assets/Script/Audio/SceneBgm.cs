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
    private float _nextListenerCheck;
    private bool _listenerAdded;
    private bool _hadListener;
    private float _startedAt;
    private float _nextBgmLog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("[SceneBgm]");
        DontDestroyOnLoad(go);
        go.AddComponent<SceneBgm>();
    }

    private void Awake()
    {
        _startedAt = Time.unscaledTime;

        _source = gameObject.AddComponent<AudioSource>();
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.volume = 0f;
        _source.ignoreListenerPause = true;

        _mainCityClip = LoadMainCityClip();

        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene());
        EnsureAudioListener();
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
        _shouldPlay = scene.name == MainCityScene;

        Debug.Log($"[BGM] scene={scene.name} shouldPlay={_shouldPlay} "
                  + $"clip={(_mainCityClip != null ? _mainCityClip.name : "NULL")} "
                  + $"length={(_mainCityClip != null ? _mainCityClip.length : 0f):0.0}");

        if (_shouldPlay && _mainCityClip != null)
        {
            if (_source.clip != _mainCityClip) _source.clip = _mainCityClip;

            _source.volume = AudioTuning.Volume("bgm", 0.8f);

            if (!_source.isPlaying) _source.Play();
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

        if (Time.unscaledTime >= _nextListenerCheck)
        {
            _nextListenerCheck = Time.unscaledTime + 1f;
            EnsureAudioListener();

            // 音频导入有延迟时，clip 可能第一帧还没准备好，持续重试
            if (_shouldPlay && (_mainCityClip == null || _source.clip == null))
            {
                _mainCityClip = LoadMainCityClip();

                if (_mainCityClip != null)
                {
                    _source.clip = _mainCityClip;
                    _source.volume = AudioTuning.Volume("bgm", 0.8f);
                    _source.Play();
                    Debug.Log($"[BGM] 延迟加载成功：{_mainCityClip.name} {_mainCityClip.length:0.0}s");
                }
            }
            else if (_shouldPlay && _mainCityClip != null && _source.clip == null)
            {
                _source.clip = _mainCityClip;
                _source.Play();
            }
        }

        float target = _shouldPlay ? AudioTuning.Volume("bgm", 0.8f) : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.5f);

        if (_shouldPlay && Time.unscaledTime >= _nextBgmLog)
        {
            _nextBgmLog = Time.unscaledTime + 3f;
            Debug.Log($"[BGM] playing={_source.isPlaying} vol={_source.volume:0.00} "
                      + $"clip={(_source.clip != null ? _source.clip.name : "NULL")} "
                      + $"time={_source.time:0.0}/{(_source.clip != null ? _source.clip.length : 0f):0.0} "
                      + $"listenerVol={AudioListener.volume:0.00} pause={AudioListener.pause}");
        }

        if (!_shouldPlay && _source.isPlaying && _source.volume <= 0.001f)
        {
            _source.Stop();
        }
    }

    private void EnsureAudioListener()
    {
        AudioListener keep = null;
        int bestScore = int.MinValue;
        var listeners = FindObjectsOfType<AudioListener>(true);

        foreach (var listener in listeners)
        {
            if (listener == null || !listener.enabled || !listener.gameObject.activeInHierarchy) continue;

            int score = ScoreListener(listener);

            if (score > bestScore)
            {
                bestScore = score;
                keep = listener;
            }
        }

        if (keep != null)
        {
            foreach (var listener in listeners)
            {
                if (listener != null && listener != keep && listener.enabled) listener.enabled = false;
            }

            if (!_hadListener)
            {
                _hadListener = true;
                _listenerAdded = true;
                Debug.Log($"[Audio] AudioListener 使用 {Describe(keep)}");

                if (_shouldPlay && _source != null)
                {
                    _source.Stop();
                    _source.Play();
                }
            }

            return;
        }

        _hadListener = false;

        // 先等主相机/Player 生成，避免开局把监听器挂到 PreviewCamera
        if (Time.unscaledTime - _startedAt < 1.5f) return;

        var camera = FindBestCameraForListener();
        if (camera == null) return;

        var audioListener = camera.GetComponent<AudioListener>();

        if (audioListener == null) audioListener = camera.gameObject.AddComponent<AudioListener>();

        audioListener.enabled = true;

        if (!_listenerAdded)
        {
            _listenerAdded = true;
            Debug.Log($"[Audio] 场景里没有 AudioListener，已挂到相机 {camera.name}");
        }
    }

    private static int ScoreListener(AudioListener listener)
    {
        var camera = listener.GetComponent<Camera>();

        if (camera == null) camera = listener.GetComponentInParent<Camera>();

        return ScoreCamera(camera);
    }

    private static Camera FindBestCameraForListener()
    {
        Camera best = null;
        int bestScore = int.MinValue;
        var cameras = FindObjectsOfType<Camera>(true);

        foreach (var camera in cameras)
        {
            if (camera == null || !camera.gameObject.activeInHierarchy) continue;

            int score = ScoreCamera(camera);

            if (score > bestScore)
            {
                bestScore = score;
                best = camera;
            }
        }

        return best;
    }

    private static int ScoreCamera(Camera camera)
    {
        if (camera == null) return int.MinValue;

        string name = camera.name.ToLowerInvariant();
        int score = 0;

        if (camera.CompareTag("MainCamera")) score += 100;
        if (name.Contains("main")) score += 80;
        if (camera.targetTexture == null) score += 30;

        if (name.Contains("preview") || name.Contains("minimap") || name.Contains("ui") || name.Contains("sceneview"))
        {
            score -= 100;
        }

        score += Mathf.RoundToInt(camera.depth);
        return score;
    }

    private static string Describe(AudioListener listener)
    {
        var camera = listener.GetComponent<Camera>();

        if (camera == null) camera = listener.GetComponentInParent<Camera>();

        return camera != null ? $"相机 {camera.name}" : listener.name;
    }

    private static AudioClip LoadMainCityClip()
    {
        // WAV 是重新编码的干净版本，优先用它，绕开 MP3 封面流导致的 0 长度
        var wav = Resources.Load<AudioClip>("Audio/MainCityBgm");

        if (wav != null && wav.length > 0.1f) return wav;

        var direct = Resources.Load<AudioClip>("Audio/布狼牙天下第一 - 無限大の小部屋");

        if (direct != null && direct.length > 0.1f) return direct;

        var all = Resources.LoadAll<AudioClip>("Audio");

        foreach (var clip in all)
        {
            if (clip != null && clip.name.Contains("布狼牙") && clip.length > 0.1f) return clip;
        }

        return null;
    }
}
