using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 鼠标光标控制：默认锁定在游戏里（FPS 视角），
/// 按住 Alt 临时释放光标以操作 UI；打开全屏面板时也会自动释放。
///
/// 登录 / 大厅场景（LogInScenes）始终释放：
/// CursorManager 挂在常驻的 UIRoot 上，客户端从 GameScenes 断开回到
/// LogInScenes 后它仍然存在，不特殊处理就会一直锁光标，导致点不到
/// Mirror HUD 的 Server Only / Client 按钮。
/// </summary>
public sealed class CursorManager : MonoBehaviour
{
    private const string LobbyScene = "LogInScenes";

    [SerializeField, Tooltip("按住这个键临时释放光标")]
    private KeyCode freeCursorKey = KeyCode.LeftAlt;

    [SerializeField, Tooltip("有全屏面板打开时自动释放光标")]
    private bool autoFreeOnPanel = true;

    private bool _lastFree;

    private void Start()
    {
        Apply(IsLobbyScene(), force: true);
    }

    private void Update()
    {
        bool panelOpen = autoFreeOnPanel &&
                         UIManager.Instance != null &&
                         UIManager.Instance.HasFullscreenOpen;

        bool free = IsLobbyScene() || SocialUI.IsOpen || FriendPanel.IsOpen || PartyPanel.IsOpen
                    || SocialOverlay.AnyModalOpen
                    || Input.GetKey(freeCursorKey) || panelOpen || DialogueUI.IsOpen;

        // 每帧写入，保证是唯一的光标状态来源（其它脚本不再抢）
        Apply(free, force: free != _lastFree);
    }

    private static bool IsLobbyScene()
    {
        return SceneManager.GetActiveScene().name == LobbyScene;
    }

    private void OnDisable()
    {
        Apply(false, force: true);
    }

    private void Apply(bool free, bool force)
    {
        _lastFree = free;

        var mode = free ? CursorLockMode.None : CursorLockMode.Locked;

        if (force || Cursor.lockState != mode) Cursor.lockState = mode;
        if (force || Cursor.visible != free) Cursor.visible = free;
    }
}
