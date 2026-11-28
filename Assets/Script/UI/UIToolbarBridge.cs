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
        Bind(characterButton, () => UIManager.Instance.Open("character"));
        Bind(equipmentButton, () => UIManager.Instance.Open("equipment"));
        Bind(gachaButton, () => UIManager.Instance.Open("gacha"));
        Bind(shopButton, () => UIManager.Instance.Open("shop"));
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

        SceneManager.LoadScene(dungeonSceneName);
    }
}
