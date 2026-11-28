using UnityEngine;

/// <summary>
/// UI 根节点：跨场景常驻，HUD 与所有面板都挂在它下面。
/// 注意：它必须是空物体（不带 Canvas），这样里面的面板仍然是各自独立的 Canvas 根。
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class UIRoot : MonoBehaviour
{
    public static UIRoot Instance { get; private set; }

    [SerializeField, Tooltip("跨场景保留整个 UI")]
    private bool persistAcrossScenes = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // 新场景里的 UI 根是重复的：销毁它，保留常驻那份
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (persistAcrossScenes) DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
