using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 把 HUD 顶部工具栏的按钮接到各个 UI 入口。
/// 新增入口时只要在这里加一个字段和对应的打开逻辑。
/// </summary>
public sealed class UIToolbarBridge : MonoBehaviour
{
    [SerializeField] private Button characterButton;
    [SerializeField] private Button equipmentButton;
    [SerializeField] private Button gachaButton;
    [SerializeField] private Button shopButton;
    [SerializeField] private Button dungeonButton;

    [SerializeField, Tooltip("点击副本按钮要加载的场景")]
    private string dungeonSceneName = "BossArena";

    private void Awake()
    {
        // 用泛型 Open：按 id 找不到时会退到"场景里找实例 / 实例化预制体"，
        // 不会因为面板实例未激活（Awake 没跑、没注册）而静默失败。
        Bind(characterButton, () => UIManager.Open<CharacterPanel>());
        Bind(equipmentButton, () => UIManager.Open<EquipmentPanel>());
        Bind(gachaButton, () => UIManager.Open<GachaPanel>());
        Bind(shopButton, () => UIManager.Open<ShopPanel>());
        Bind(dungeonButton, EnterDungeon);
    }

    private static void Bind(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private void EnterDungeon()
    {
        if (string.IsNullOrEmpty(dungeonSceneName)) return;

        // 已经在副本里就不重复加载
        if (SceneManager.GetActiveScene().name == dungeonSceneName) return;

        if (!SocialClient.CanStartDungeon)
        {
            SocialClient.ShowSystem("只有队长可以带队伍进副本");
            return;
        }

        // 联机：走 Player Command，服务器会根据队伍决定直接切还是先做准备确认
        if (NetworkClient.active || NetworkServer.active)
        {
            var identity = NetworkClient.localPlayer;
            var player = identity != null ? identity.GetComponent<Player>() : null;

            if (player != null && player.isLocalPlayer)
            {
                player.RequestScene(dungeonSceneName);
                return;
            }

            if (NetworkServer.active)
            {
                NetworkManager.singleton.ServerChangeScene(dungeonSceneName);
            }

            return;
        }

        // 单机回退
        SceneManager.LoadScene(dungeonSceneName);
    }
}
