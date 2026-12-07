using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 纯服务器（StartServer，没有本地玩家）时自动创建一台观察相机。
/// 客户端/Host 不会创建；服务器窗口静音。
/// </summary>
public sealed class ServerObserver : MonoBehaviour
{
    private static ServerObserver _instance;

    private Camera _camera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("[ServerObserver]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ServerObserver>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        TryCreate(SceneManager.GetActiveScene());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate(scene);
    }

    private void TryCreate(Scene scene)
    {
        if (_camera != null) return;
        if (!NetworkServer.active || NetworkClient.active) return;

        if (scene.name != "GameScenes" && scene.name != "BossArena") return;

        var go = new GameObject("[ServerSpectator]");
        DontDestroyOnLoad(go);

        _camera = go.AddComponent<Camera>();
        _camera.depth = 100f;
        _camera.clearFlags = CameraClearFlags.Skybox;
        _camera.nearClipPlane = 0.1f;
        _camera.farClipPlane = 500f;
        _camera.fieldOfView = 60f;

        go.transform.position = new Vector3(0f, 8f, -12f);
        go.transform.rotation = Quaternion.Euler(20f, 0f, 0f);

        go.AddComponent<SpectatorCamera>();

        // 服务器窗口不需要声音；保留 Listener 避免 Unity 警告
        go.AddComponent<AudioListener>();
        AudioListener.volume = 0f;

        Debug.Log($"[SERVER] 观察相机已创建：{scene.name}");
    }
}
