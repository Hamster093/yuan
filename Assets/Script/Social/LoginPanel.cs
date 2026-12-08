using Mirror;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LogInScenes 的本地账号登录面板（方案 B）。
/// 登录/注册成功前禁用 Mirror 的 NetworkManagerHUD，避免未登录就点 Host/Client。
/// </summary>
public sealed class LoginPanel : MonoBehaviour
{
    public GameObject window;
    public Button loginTab;
    public Button registerTab;
    public GameObject loginPage;
    public GameObject registerPage;

    public InputField loginUsername;
    public InputField loginPassword;
    public Button loginButton;

    public InputField registerUsername;
    public InputField registerPassword;
    public InputField registerNickname;
    public Button registerButton;

    public Text statusText;

    private NetworkManagerHUD _hud;

    private void Awake()
    {
        _hud = Object.FindObjectOfType<NetworkManagerHUD>();
        if (_hud != null) _hud.enabled = false;

        Wire();
        ShowLogin();

        var last = AccountStore.GetLastAccount();
        if (last != null && loginUsername != null) loginUsername.text = last.username;

        if (AccountSession.IsLoggedIn) Finish();
        else SetStatus(string.Empty);
    }

    private void OnDestroy()
    {
        if (_hud != null) _hud.enabled = true;
    }

    private void Wire()
    {
        if (loginTab != null) loginTab.onClick.AddListener(ShowLogin);
        if (registerTab != null) registerTab.onClick.AddListener(ShowRegister);
        if (loginButton != null) loginButton.onClick.AddListener(OnLoginClicked);
        if (registerButton != null) registerButton.onClick.AddListener(OnRegisterClicked);
    }

    private void ShowLogin()
    {
        if (loginPage != null) loginPage.SetActive(true);
        if (registerPage != null) registerPage.SetActive(false);

        SetTabColor(loginTab, true);
        SetTabColor(registerTab, false);
    }

    private void ShowRegister()
    {
        if (loginPage != null) loginPage.SetActive(false);
        if (registerPage != null) registerPage.SetActive(true);

        SetTabColor(loginTab, false);
        SetTabColor(registerTab, true);
    }

    private static void SetTabColor(Button button, bool selected)
    {
        if (button == null || button.targetGraphic == null) return;

        button.targetGraphic.color = selected
            ? new Color(0.2f, 0.45f, 0.8f, 1f)
            : new Color(0.12f, 0.14f, 0.18f, 1f);
    }

    private void OnLoginClicked()
    {
        string username = loginUsername != null ? loginUsername.text : string.Empty;
        string password = loginPassword != null ? loginPassword.text : string.Empty;

        if (!AccountStore.TryLogin(username, password, out var account, out string error))
        {
            SetStatus(error);
            return;
        }

        AccountSession.Set(account);
        Finish();
    }

    private void OnRegisterClicked()
    {
        string username = registerUsername != null ? registerUsername.text : string.Empty;
        string password = registerPassword != null ? registerPassword.text : string.Empty;
        string nickname = registerNickname != null ? registerNickname.text : string.Empty;

        if (!AccountStore.TryRegister(username, password, nickname, out var account, out string error))
        {
            SetStatus(error);
            return;
        }

        AccountSession.Set(account);
        Finish();
    }

    private void Finish()
    {
        if (window != null) window.SetActive(false);
        if (_hud != null) _hud.enabled = true;
    }

    private void SetStatus(string text)
    {
        if (statusText != null) statusText.text = text ?? string.Empty;
    }
}
