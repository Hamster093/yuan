using Mirror;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 自动把 Resources/UI/Social/FriendPanel 实例化到常驻 Canvas。
/// 如果场景里已经手动放了 FriendPanel（例如预览实例），就不重复创建。
/// 纯服务器不创建 UI。
/// </summary>
public static class FriendPanelBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (NetworkServer.active && !NetworkClient.active) return;
        if (Object.FindObjectOfType<FriendPanel>() != null) return;

        var prefab = Resources.Load<GameObject>("UI/Social/FriendPanel");
        if (prefab == null) return;

        var canvasGo = new GameObject("[FriendPanelCanvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Object.DontDestroyOnLoad(canvasGo);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        var instance = Object.Instantiate(prefab, canvasGo.transform, false);
        var panel = instance.GetComponent<FriendPanel>();

        if (panel != null) panel.previewMode = false;
    }
}
