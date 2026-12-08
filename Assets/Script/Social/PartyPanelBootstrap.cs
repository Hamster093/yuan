using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 在游戏场景自动创建队伍面板；F3 开关。
///
/// 注意：RuntimeInitializeOnLoadMethod(AfterSceneLoad) 只在启动后的第一个场景执行一次。
/// 打包版第一个场景是 LogInScenes，之后 Mirror 才切 GameScenes，
/// 所以必须订阅 sceneLoaded，每次进入游戏场景时再创建。
/// </summary>
public static class PartyPanelBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        EnsurePanel(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsurePanel(scene);
    }

    private static void EnsurePanel(Scene scene)
    {
        var existing = Object.FindObjectOfType<PartyPanel>();

        if (scene.name == "LogInScenes")
        {
            if (existing != null) existing.Close();
            return;
        }

        if (existing != null)
        {
            EnsureEventSystem();
            return;
        }

        var prefab = Resources.Load<GameObject>("UI/Social/PartyPanel");
        if (prefab == null)
        {
            Debug.LogWarning("[PARTY] 缺少 Resources/UI/Social/PartyPanel，先运行 Tools/社交/生成队伍界面预制体");
            return;
        }

        EnsureEventSystem();

        var canvasGo = new GameObject("[PartyCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Object.DontDestroyOnLoad(canvasGo);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        Object.Instantiate(prefab, canvasGo.transform, false);

        Debug.Log($"[PARTY] 已创建队伍面板（{scene.name}，F3 开关）");
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        new GameObject("[PartyEventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
    }
}
