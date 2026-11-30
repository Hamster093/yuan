using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 角色主界面的入口：一个常驻小按钮 + 一个快捷键。
/// 面板被关掉后光标会重新锁住，所以除了按钮还留了快捷键，保证任何时候都能再打开。
/// </summary>
public sealed class HubLauncher : MonoBehaviour
{
    [SerializeField] private string panelId = "characterhub";

    [SerializeField] private Button button;

    [SerializeField, Tooltip("打开面板的快捷键")]
    private KeyCode hotkey = KeyCode.C;

    private void Awake()
    {
        if (button == null) button = GetComponent<Button>();
        if (button != null) button.onClick.AddListener(Open);
    }

    private void Update()
    {
        // 只有这一个按键检查；面板本身的交互全部走事件
        if (Input.GetKeyDown(hotkey)) Open();
    }

    public void Open()
    {
        if (UIManager.Instance == null) return;

        UIManager.Instance.Open(panelId);
    }
}
