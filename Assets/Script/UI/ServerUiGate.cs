using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// 纯服务器（StartServer，没有本地 Player）时关闭整个玩家 UI。
///
/// 关闭范围：
///   - UIRoot（HUD、背包/任务/商店等面板、CursorManager、EventSystem）
///   - 不在 UIRoot 下的根 Canvas（小地图、任务方向箭头等）
///   - 场景里单独摆的 EventSystem
///   - 纯逻辑 UI：QuestTracker / QuestDirectionHUD
///
/// 目的：
///   - 服务器窗口只保留观察相机画面，不显示血条/技能/任务/小地图；
///   - 避免 UI 在服务器上找不到 Player 刷空引用；
///   - 光标不再被锁，方便点 Mirror HUD 的 Stop Server。
///
/// 客户端 / Host 完全不受影响。Mirror 的 NetworkManagerHUD 是 IMGUI，不会被关。
/// </summary>
public sealed class ServerUiGate : MonoBehaviour
{
    private static ServerUiGate _instance;

    private Coroutine _applyRoutine;

    /// <summary>纯服务器：有服务端、没有本地客户端。</summary>
    public static bool IsServerOnly => NetworkServer.active && !NetworkClient.active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("[ServerUiGate]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ServerUiGate>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsServerOnly) return;

        Apply();

        if (_applyRoutine != null) StopCoroutine(_applyRoutine);
        if (isActiveAndEnabled) _applyRoutine = StartCoroutine(ApplyDelayed());
    }

    /// <summary>
    /// 运行时创建的 UI 会晚于 sceneLoaded 出现，
    /// 所以下一帧再收一次，1 秒后再兜一次，避免漏网。
    /// </summary>
    private IEnumerator ApplyDelayed()
    {
        yield return null;
        Apply();

        yield return new WaitForSecondsRealtime(1f);
        Apply();

        _applyRoutine = null;
    }

    private static void Apply()
    {
        if (!IsServerOnly) return;

        // HUD、面板、EventSystem、CursorManager 通常都挂在 UIRoot 下
        if (UIRoot.Instance != null)
        {
            UIRoot.Instance.gameObject.SetActive(false);
        }

        // 不在 UIRoot 下的独立根 Canvas：小地图、任务方向等
        foreach (var canvas in Object.FindObjectsOfType<Canvas>(true))
        {
            if (canvas == null) continue;
            if (canvas.rootCanvas != canvas) continue;   // 子 Canvas 跟着根一起关

            canvas.gameObject.SetActive(false);
        }

        // 场景里单独摆的 EventSystem
        foreach (var eventSystem in Object.FindObjectsOfType<EventSystem>(true))
        {
            if (eventSystem != null) eventSystem.gameObject.SetActive(false);
        }

        // 不依赖 Canvas 的纯逻辑 UI
        foreach (var tracker in Object.FindObjectsOfType<QuestTracker>(true))
        {
            if (tracker != null) tracker.enabled = false;
        }

        foreach (var direction in Object.FindObjectsOfType<QuestDirectionHUD>(true))
        {
            if (direction != null) direction.enabled = false;
        }

        // 服务器不需要锁光标；OnDisable 会把它释放
        foreach (var cursor in Object.FindObjectsOfType<CursorManager>(true))
        {
            if (cursor != null) cursor.enabled = false;
        }
    }
}
