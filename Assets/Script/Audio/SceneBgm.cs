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

        if (Time.unscaledTime >= _nextListenerCheck)
        {
            _nextListenerCheck = Time.unscaledTime + 1f;
            EnsureAudioListener();
        }

        float target = _shouldPlay ? AudioTuning.Volume("bgm", 0.45f) : 0f;
        _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.5f);

        if (!_shouldPlay && _source.isPlaying && _source.volume <= 0.001f)
        {
            _source.Stop();
        }
    }

    private void EnsureAudioListener()
    {
        var mainCamera = FindMainCamera();

        if (mainCamera != null)
        {
            var mainListener = mainCamera.GetComponent<AudioListener>();

            if (mainListener == null) mainListener = mainCamera.gameObject.AddComponent<AudioListener>();

            mainListener.enabled = true;

            var listeners = FindObjectsOfType<AudioListener>(true);

            foreach (var listener in listeners)
            {
                if (listener != null && listener != mainListener) listener.enabled = false;
            }

            if (!_listenerAdded)
            {
                _listenerAdded = true;
                Debug.Log($"[Audio] AudioListener 已统一到主相机 {mainCamera.name}");

                // 之前无监听器时 BGM 已经在“空播”，补上监听器后重开一次
                if (_shouldPlay && _source != null)
                {
                    _source.Stop();
                    _source.Play();
                }
            }

            return;
        }

        // 没有主相机（比如纯 UI 场景）时保留第一个可用监听器
        AudioListener active = null;
        var fallbackListeners = FindObjectsOfType<AudioListener>(true);

        foreach (var listener in fallbackListeners)
        {
            if (listener == null || !listener.enabled || !listener.gameObject.activeInHierarchy) continue;

            if (active == null) active = listener;
            else listener.enabled = false;
        }

        if (active != null) return;

        var camera = FindFallbackCamera();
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

            if (camera.CompareTag("MainCamera")) return camera;

            if (best == null || camera.depth > best.depth) best = camera;
        }

        return best;
    }

    private static Camera FindFallbackCamera()
    {
        var cameras = FindObjectsOfType<Camera>(true);

        foreach (var camera in cameras)
        {
            if (camera != null && camera.gameObject.activeInHierarchy) return camera;
        }

        return null;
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
