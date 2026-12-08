using UnityEngine;

/// <summary>创建常驻社交 HUD / 设置 / 邀请准备弹窗。</summary>
public static class SocialOverlayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Object.FindObjectOfType<SocialOverlay>() != null) return;

        var go = new GameObject("[SocialOverlay]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<SocialOverlay>();
    }
}
