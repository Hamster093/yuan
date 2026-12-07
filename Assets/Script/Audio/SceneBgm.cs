using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 主城 BGM：只有 GameScenes 播放；其他场景静音。
/// 监听器策略：优先等 Player/主相机自带的 AudioListener，稳定后再开始播放，
/// 避免开局先挂到 PreviewCamera、随后又切到主相机导致音乐中断。
/// </summary>
public sealed class SceneBgm : MonoBehaviour
{
    private const string MainCityScene = "GameScenes";
    private const float ListenerWaitSeconds = 3f;

    private AudioSource _source;
    private AudioClip _clip;
    private AudioListener _listener;

    private bool _shouldPlay;
    private string _lastSceneName;
    private float _startedAt;
    private float _nextCheck;
    private bool _warnedClip;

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
        _source.ignoreListenerPause = true;

        _clip = LoadMainCityClip();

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
        _shouldPlay = scene.name == MainCityScene;

        if (_shouldPlay && _clip == null) _clip = LoadMainCityClip();
    }

    private void Update()
    {
        var active = SceneManager.GetActiveScene();

        if (active.name != _lastSceneName)
        {
            Apply(active);
        }

        if (Time.unscaledTime >= _nextCheck)
        {
            _nextCheck = Time.unscaledTime + 1f;

            if (_clip == null) _clip = LoadMainCityClip();
            EnsureListener();
        }

        bool canPlay = _shouldPlay && _clip != null && _listener != null;

        if (canPlay)
        {
            if (_source.clip != _clip) _source.clip = _clip;
            if (!_source.isPlaying) _source.Play();

            _source.volume = Mathf.MoveTowards(
                _source.volume,
                AudioTuning.Volume("bgm", 0.8f),
                Time.unscaledDeltaTime * 0.8f);
        }
        else
        {
            _source.volume = Mathf.MoveTowards(_source.volume, 0f, Time.unscaledDeltaTime * 0.8f);

            if (_source.isPlaying && _source.volume <= 0.001f) _source.Stop();
        }

        if (_shouldPlay && _clip == null && !_warnedClip)
        {
            _warnedClip = true;
            Debug.LogWarning("[BGM] 没找到主城 BGM：Resources/Audio/MainCityBgm.wav");
        }
    }

    private void EnsureListener()
    {
        // 已经有一个有效的监听器就不再换，避免音乐中途重启
        if (_listener != null && _listener.enabled && _listener.gameObject.activeInHierarchy)
        {
            DisableOtherListeners(_listener);
            return;
        }

        _listener = null;

        // 优先使用场景里已经激活的监听器（通常是 Player 主相机）
        var activeListeners = FindObjectsOfType<AudioListener>(true);
        AudioListener best = null;

        foreach (var candidate in activeListeners)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy) continue;

            if (best == null || Score(candidate) > Score(best)) best = candidate;
        }

        if (best != null)
        {
            _listener = best;
            DisableOtherListeners(best);
            return;
        }

        // 开局等 Player 相机生成，不要先挂 PreviewCamera
        if (Time.unscaledTime - _startedAt < ListenerWaitSeconds) return;

        var camera = FindMainCamera();
        if (camera == null) return;

        var listener = camera.GetComponent<AudioListener>();

        if (listener == null) listener = camera.gameObject.AddComponent<AudioListener>();

        listener.enabled = true;
        _listener = listener;
        DisableOtherListeners(listener);
    }

    private static void DisableOtherListeners(AudioListener keep)
    {
        var listeners = FindObjectsOfType<AudioListener>(true);

        foreach (var listener in listeners)
        {
            if (listener != null && listener != keep && listener.enabled) listener.enabled = false;
        }
    }

    private static int Score(AudioListener listener)
    {
        var camera = listener.GetComponent<Camera>();

        if (camera == null) camera = listener.GetComponentInParent<Camera>();
        if (camera == null) return 0;

        string name = camera.name.ToLowerInvariant();
        int score = 0;

        if (camera.CompareTag("MainCamera")) score += 100;
        if (name.Contains("main")) score += 80;
        if (camera.targetTexture == null) score += 30;

        if (name.Contains("preview") || name.Contains("minimap") || name.Contains("ui") || name.Contains("sceneview"))
        {
            score -= 100;
        }

        return score + Mathf.RoundToInt(camera.depth);
    }

    private static Camera FindMainCamera()
    {
        var main = Camera.main;

        if (main != null && !IsPreviewCamera(main)) return main;

        Camera best = null;
        var cameras = FindObjectsOfType<Camera>(true);

        foreach (var camera in cameras)
        {
            if (camera == null || !camera.gameObject.activeInHierarchy) continue;
            if (IsPreviewCamera(camera)) continue;

            if (camera.CompareTag("MainCamera") || camera.name.ToLowerInvariant().Contains("main")) return camera;

            if (best == null || camera.depth > best.depth) best = camera;
        }

        return best;
    }

    private static bool IsPreviewCamera(Camera camera)
    {
        if (camera == null) return true;
        if (camera.targetTexture != null) return true;

        string name = camera.name.ToLowerInvariant();
        return name.Contains("preview") || name.Contains("minimap") || name.Contains("ui") || name.Contains("sceneview");
    }

    private static AudioClip LoadMainCityClip()
    {
        var wav = Resources.Load<AudioClip>("Audio/MainCityBgm");
        if (wav != null && wav.length > 0.1f) return wav;

        var direct = Resources.Load<AudioClip>("Audio/布狼牙天下第一 - 無限大の小部屋");
        if (direct != null && direct.length > 0.1f) return direct;

        foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
        {
            if (clip != null && clip.name.Contains("布狼牙") && clip.length > 0.1f) return clip;
        }

        return null;
    }
}
