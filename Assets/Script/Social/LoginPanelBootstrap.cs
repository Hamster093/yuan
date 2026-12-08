using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 只在 LogInScenes 自动创建登录面板；未登录时禁用 Mirror HUD。
/// 登录成功后 LoginPanel 会恢复 HUD，玩家照常点 Host/Client/ServerOnly。
/// </summary>
public static class LoginPanelBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (SceneManager.GetActiveScene().name != "LogInScenes") return;
        if (Object.FindObjectOfType<LoginPanel>() != null) return;

        // 已经登录（比如从 GameScenes 断开回到大厅）就不再弹登录
        if (AccountSession.IsLoggedIn)
        {
            SetHudEnabled(true);
            return;
        }

        var prefab = Resources.Load<GameObject>("UI/Login/LoginPanel");
        if (prefab == null)
        {
            Debug.LogWarning("[LOGIN] 缺少 Resources/UI/Login/LoginPanel，先放行 Mirror HUD");
            SetHudEnabled(true);
            return;
        }

        EnsureEventSystem();

        var canvasGo = new GameObject("[LoginCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        Object.Instantiate(prefab, canvasGo.transform, false);
    }

    private static void SetHudEnabled(bool enabled)
    {
        var hud = Object.FindObjectOfType<NetworkManagerHUD>();
        if (hud != null) hud.enabled = enabled;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        new GameObject("[LoginEventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
    }
}
