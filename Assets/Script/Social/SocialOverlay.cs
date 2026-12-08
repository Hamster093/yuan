using System.Collections.Generic;
using System.Text;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 常驻社交 HUD + 设置面板 + 组队邀请/准备确认弹窗。
/// 运行时 UGUI，不依赖预制体；启动后常驻，登录场景隐藏。
/// </summary>
public sealed class SocialOverlay : MonoBehaviour
{
    public static SocialOverlay Instance { get; private set; }

    public static bool IsSettingsOpen => Instance != null && Instance._settingsOpen;
    public static bool IsPopupOpen => Instance != null && Instance._popupOpen;
    public static bool AnyModalOpen => IsSettingsOpen || IsPopupOpen || DungeonSettlementUI.IsOpen;

    private const string VolumeKey = "audio.master";

    private enum PopupMode
    {
        None,
        Invite,
        Ready,
    }

    private Font _font;

    private GameObject _hudRoot;

    private Text _partyTitle;
    private Text _partyBody;
    private Text _friendTitle;
    private Text _friendBody;
    private Button _boundFriendButton;
    private Button _boundTeamButton;
    private Button _boundSettingsButton;
    private Image _friendBadge;
    private Image _teamBadge;

    private GameObject _settingsRoot;
    private Slider _volumeSlider;
    private Text _volumeValue;
    private Button _exitDungeonButton;
    private Text _exitDungeonLabel;
    private bool _settingsOpen;

    private GameObject _popupRoot;
    private Text _popupTitle;
    private Text _popupMessage;
    private Button _popupPrimary;
    private Button _popupSecondary;
    private Text _popupPrimaryLabel;
    private Text _popupSecondaryLabel;
    private bool _popupOpen;

    private PopupMode _mode;
    private int _inviteFromId;

    private float _nextHudRefresh;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        EnsureEventSystem();
        BuildSettings();
        BuildPopup();

        LoadVolume();

        SocialClient.PartyInviteReceived += OnPartyInvite;
        SocialClient.PartyReadyChanged += OnPartyReady;
        SceneManager.sceneLoaded += OnSceneLoaded;

        ApplyScene(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        SocialClient.PartyInviteReceived -= OnPartyInvite;
        SocialClient.PartyReadyChanged -= OnPartyReady;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyScene(scene);
    }

    private void ApplyScene(Scene scene)
    {
        bool gameScene = scene.name != "LogInScenes"
                         && !(NetworkServer.active && !NetworkClient.active);

        if (!gameScene)
        {
            CloseSettings();
            ClosePopup();
            return;
        }

        BindCombatHudButtons();
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == "LogInScenes") return;

        if (Input.GetKeyDown(KeyCode.F10))
        {
            if (_popupOpen) return;

            if (_settingsOpen) CloseSettings();
            else OpenSettings();
        }

        if (_popupOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            OnSecondaryClicked();
            return;
        }

        if (_settingsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseSettings();
            return;
        }

        if (Time.unscaledTime >= _nextHudRefresh)
        {
            _nextHudRefresh = Time.unscaledTime + 0.5f;
            BindCombatHudButtons();
            UpdateBadges();
            RefreshSettingsState();
        }
    }

    // ---------------------------------------------------------------- 常驻 HUD

    private void BuildHud()
    {
        var canvas = CreateCanvas("HudCanvas", 950);
        _hudRoot = canvas.gameObject;

        var root = NewRect("HudRoot", canvas.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(root);

        BuildHudPanel(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -110f), new Vector2(240f, 184f),
            "队伍", out _partyTitle, out _partyBody, out var partyButton);

        partyButton.onClick.AddListener(OpenPartyPanel);

        BuildHudPanel(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -110f), new Vector2(260f, 184f),
            "好友", out _friendTitle, out _friendBody, out var friendButton);

        friendButton.onClick.AddListener(OpenFriendPanel);

        var settings = CreateButton(root, "SettingsButton",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-20f, 20f), new Vector2(96f, 36f),
            "设置", new Color(0.12f, 0.16f, 0.22f, 0.95f), 15, out _);

        settings.onClick.AddListener(OpenSettings);
    }

    private void BuildHudPanel(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 position, Vector2 size, string title, out Text titleText, out Text bodyText, out Button openButton)
    {
        var panel = NewRect(title + "Panel", parent, anchorMin, anchorMax, pivot, position, size);
        AddImage(panel, new Color(0.03f, 0.05f, 0.08f, 0.72f), false);

        var titleRect = NewRect("Title", panel, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(-24f, 26f));
        titleText = AddText(titleRect, title, 16, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.66f, 1f));

        var bodyRect = NewRect("Body", panel, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bodyRect.offsetMin = new Vector2(12f, 42f);
        bodyRect.offsetMax = new Vector2(-12f, -40f);
        bodyText = AddText(bodyRect, string.Empty, 14, TextAnchor.UpperLeft, new Color(0.9f, 0.93f, 1f, 1f));
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Truncate;

        openButton = CreateButton(panel, "Open", new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(12f, 8f), new Vector2(88f, 28f),
            "展开", new Color(0.16f, 0.32f, 0.5f, 0.95f), 13, out _);
    }

    private void RefreshHud()
    {
        if (_partyTitle == null || _friendTitle == null) return;

        if (_boundFriendButton == null) BindTopBarFriendButton();

        int partyCount = SocialClient.PartyMembers.Count;

        _partyTitle.text = partyCount > 0 ? $"队伍 {partyCount}/4" : "队伍";

        var party = new StringBuilder();

        if (partyCount == 0)
        {
            party.Append("未组队\nF3 打开队伍");
        }
        else
        {
            foreach (var member in SocialClient.PartyMembers)
            {
                bool leader = member.id == SocialClient.PartyLeaderId;
                bool self = member.id == SocialClient.LocalPlayerId;

                party.Append(leader ? "队长 " : "队员 ")
                     .Append(member.name)
                     .Append(self ? "（你）" : string.Empty)
                     .Append('\n');
            }
        }

        _partyBody.text = party.ToString();

        var online = new HashSet<int>();
        foreach (var player in SocialClient.Players) online.Add(player.id);

        int onlineFriends = 0;
        var friends = new StringBuilder();

        foreach (var friend in SocialClient.Friends)
        {
            if (!online.Contains(friend.id)) continue;

            onlineFriends++;

            if (onlineFriends > 6) continue;

            friends.Append("● ").Append(friend.name).Append("  #").Append(friend.id).Append('\n');
        }

        _friendTitle.text = $"好友 在线{onlineFriends}/{SocialClient.Friends.Count}";

        if (onlineFriends == 0) friends.Append("暂无在线好友\nF2 打开好友");
        else if (onlineFriends > 6) friends.Append("…");

        _friendBody.text = friends.ToString();
    }

    private void OpenFriendPanel()
    {
        FriendPanel.ToggleFromHud();
    }

    private void OpenPartyPanel()
    {
        var panel = FindObjectOfType<PartyPanel>();
        if (panel != null) panel.Toggle();
    }

    private void BindCombatHudButtons()
    {
        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button == null) continue;

            switch (button.name)
            {
                case "BtnTeam":
                    if (_boundTeamButton == button) break;
                    _boundTeamButton = button;
                    _teamBadge = EnsureBadge(button.transform);
                    button.onClick.RemoveListener(OpenPartyPanel);
                    button.onClick.AddListener(OpenPartyPanel);
                    break;

                case "BtnFriend":
                    if (_boundFriendButton == button) break;
                    _boundFriendButton = button;
                    _friendBadge = EnsureBadge(button.transform);
                    button.onClick.RemoveListener(OpenFriendPanel);
                    button.onClick.AddListener(OpenFriendPanel);
                    break;

                case "BtnSettings":
                case "Settings":
                    if (_boundSettingsButton == button) break;
                    _boundSettingsButton = button;
                    button.onClick.RemoveListener(OpenSettings);
                    button.onClick.AddListener(OpenSettings);
                    break;
            }
        }
    }

    private void UpdateBadges()
    {
        int unread = 0;
        foreach (var pair in SocialClient.UnreadPrivate) unread += pair.Value;

        bool friendAlert = SocialClient.Pending.Count > 0 || unread > 0;
        bool teamAlert = SocialClient.PartyInvites.Count > 0;

        if (_friendBadge != null) _friendBadge.gameObject.SetActive(friendAlert);
        if (_teamBadge != null) _teamBadge.gameObject.SetActive(teamAlert);
    }

    private Image EnsureBadge(Transform parent)
    {
        var existing = parent.Find("RedDot");
        if (existing != null) return existing.GetComponent<Image>();

        var go = new GameObject("RedDot", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-2f, -2f);
        rect.sizeDelta = new Vector2(12f, 12f);

        var image = go.GetComponent<Image>();
        image.color = new Color(1f, 0.2f, 0.2f, 1f);
        image.raycastTarget = false;
        go.SetActive(false);

        return image;
    }

    private void BindTopBarFriendButton()
    {
        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button == null || button.name != "BtnFriend") continue;

            button.onClick.RemoveListener(OpenFriendPanel);
            button.onClick.AddListener(OpenFriendPanel);
            _boundFriendButton = button;
            return;
        }
    }

    // ---------------------------------------------------------------- 设置

    private void BuildSettings()
    {
        var canvas = CreateCanvas("ModalCanvas", 1500);
        _settingsRoot = canvas.gameObject;

        var overlay = NewRect("SettingsOverlay", canvas.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(overlay);
        AddImage(overlay, new Color(0f, 0f, 0f, 0.55f), true);

        var panel = NewRect("SettingsPanel", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 300f));
        AddImage(panel, new Color(0.04f, 0.06f, 0.1f, 0.98f), true);

        var title = NewRect("Title", panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(300f, 32f));
        AddText(title, "设置", 24, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.7f, 1f));

        var close = CreateButton(panel, "Close", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(34f, 34f),
            "×", new Color(0.18f, 0.2f, 0.25f, 1f), 20, out _);
        close.onClick.AddListener(CloseSettings);

        var volumeLabel = NewRect("VolumeLabel", panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(24f, -78f), new Vector2(160f, 24f));
        AddText(volumeLabel, "主音量", 16, TextAnchor.MiddleLeft, new Color(0.85f, 0.9f, 1f, 1f));

        _volumeValue = NewRect("VolumeValue", panel, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(-24f, -78f), new Vector2(80f, 24f)).gameObject.AddComponent<Text>();
        _volumeValue.font = _font;
        _volumeValue.fontSize = 16;
        _volumeValue.alignment = TextAnchor.MiddleRight;
        _volumeValue.color = new Color(1f, 0.9f, 0.6f, 1f);
        _volumeValue.raycastTarget = false;

        _volumeSlider = BuildSlider(panel, new Vector2(24f, -116f), new Vector2(372f, 24f));
        _volumeSlider.onValueChanged.AddListener(OnVolumeChanged);

        _exitDungeonButton = CreateButton(panel, "ExitDungeon", new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(24f, 30f), new Vector2(372f, 44f),
            "退出副本", new Color(0.42f, 0.16f, 0.16f, 1f), 17, out _exitDungeonLabel);
        _exitDungeonButton.onClick.AddListener(ExitDungeon);

        var hint = NewRect("Hint", panel, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(24f, 82f), new Vector2(372f, 22f));
        AddText(hint, "F10 关闭　Esc 关闭", 13, TextAnchor.MiddleLeft, new Color(0.55f, 0.6f, 0.7f, 1f));

        _settingsRoot.SetActive(false);
    }

    private Slider BuildSlider(RectTransform parent, Vector2 position, Vector2 size)
    {
        var root = NewRect("Volume", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), position, size);

        var slider = root.gameObject.AddComponent<Slider>();

        var background = NewRect("Background", root, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
        background.anchorMin = new Vector2(0f, 0.5f);
        background.anchorMax = new Vector2(1f, 0.5f);
        background.sizeDelta = new Vector2(0f, 8f);
        AddImage(background, new Color(0.12f, 0.15f, 0.2f, 1f), true);

        var fillArea = NewRect("Fill Area", root, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 8f));
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(8f, -4f);
        fillArea.offsetMax = new Vector2(-8f, 4f);

        var fill = NewRect("Fill", fillArea, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(fill);
        AddImage(fill, new Color(0.3f, 0.55f, 0.9f, 1f), true);

        var handleArea = NewRect("Handle Slide Area", root, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.offsetMin = new Vector2(8f, -10f);
        handleArea.offsetMax = new Vector2(-8f, 10f);

        var handle = NewRect("Handle", handleArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
        var handleImage = AddImage(handle, Color.white, true);

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;

        return slider;
    }

    private void LoadVolume()
    {
        float volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
        AudioListener.volume = volume;

        if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(volume);
        if (_volumeValue != null) _volumeValue.text = Mathf.RoundToInt(volume * 100f) + "%";
    }

    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
        PlayerPrefs.Save();

        if (_volumeValue != null) _volumeValue.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void OpenSettings()
    {
        _settingsOpen = true;
        if (_settingsRoot != null) _settingsRoot.SetActive(true);
        if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(AudioListener.volume);
        RefreshSettingsState();
    }

    private void CloseSettings()
    {
        _settingsOpen = false;
        if (_settingsRoot != null) _settingsRoot.SetActive(false);
    }

    private void RefreshSettingsState()
    {
        if (_exitDungeonButton == null) return;

        bool inDungeon = SceneManager.GetActiveScene().name == "BossArena";
        _exitDungeonButton.gameObject.SetActive(inDungeon);

        if (!inDungeon) return;

        bool canExit = SocialClient.CanStartDungeon;
        _exitDungeonButton.interactable = canExit;
        if (_exitDungeonLabel != null)
        {
            _exitDungeonLabel.text = canExit ? "退出副本" : "只有队长可退出";
        }
    }

    private void ExitDungeon()
    {
        if (SceneManager.GetActiveScene().name != "BossArena") return;

        if (!SocialClient.CanStartDungeon)
        {
            SocialClient.ShowSystem("只有队长可以退出副本");
            return;
        }

        CloseSettings();

        var identity = NetworkClient.localPlayer;
        var player = identity != null ? identity.GetComponent<Player>() : null;

        if (player != null && player.isLocalPlayer)
        {
            player.RequestScene("GameScenes");
            return;
        }

        SceneManager.LoadScene("GameScenes");
    }

    // ---------------------------------------------------------------- 邀请/准备弹窗

    private void BuildPopup()
    {
        var canvas = CreateCanvas("PopupCanvas", 1600);
        _popupRoot = canvas.gameObject;

        var overlay = NewRect("PopupOverlay", canvas.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(overlay);
        AddImage(overlay, new Color(0f, 0f, 0f, 0.55f), true);

        var panel = NewRect("PopupPanel", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 230f));
        AddImage(panel, new Color(0.04f, 0.06f, 0.1f, 0.98f), true);

        var title = NewRect("Title", panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(400f, 32f));
        _popupTitle = AddText(title, "组队邀请", 22, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.7f, 1f));

        var message = NewRect("Message", panel, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(-44f, 70f));
        _popupMessage = AddText(message, string.Empty, 16, TextAnchor.UpperLeft, new Color(0.9f, 0.94f, 1f, 1f));
        _popupMessage.horizontalOverflow = HorizontalWrapMode.Wrap;

        _popupPrimary = CreateButton(panel, "Primary", new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(22f, 22f), new Vector2(200f, 44f),
            "接受", new Color(0.2f, 0.5f, 0.34f, 1f), 17, out _popupPrimaryLabel);
        _popupPrimary.onClick.AddListener(OnPrimaryClicked);

        _popupSecondary = CreateButton(panel, "Secondary", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(-22f, 22f), new Vector2(200f, 44f),
            "拒绝", new Color(0.4f, 0.16f, 0.16f, 1f), 17, out _popupSecondaryLabel);
        _popupSecondary.onClick.AddListener(OnSecondaryClicked);

        _popupRoot.SetActive(false);
    }

    private void OnPartyInvite(SocialPlayerInfo invite)
    {
        if (_popupOpen) return;

        _mode = PopupMode.Invite;
        _inviteFromId = invite.id;

        if (_popupTitle != null) _popupTitle.text = "组队邀请";
        if (_popupMessage != null) _popupMessage.text = $"{invite.name} 邀请你加入队伍";
        if (_popupPrimaryLabel != null) _popupPrimaryLabel.text = "接受";
        if (_popupSecondaryLabel != null) _popupSecondaryLabel.text = "拒绝";

        OpenPopup();
    }

    private void OnPartyReady()
    {
        if (!SocialClient.PartyReadyActive)
        {
            if (_mode == PopupMode.Ready) ClosePopup();
            return;
        }

        // 队长自己不需要准备弹窗
        if (SocialClient.PartyLeaderId == SocialClient.LocalPlayerId) return;

        _mode = PopupMode.Ready;

        if (_popupTitle != null) _popupTitle.text = "准备进入副本";
        if (_popupMessage != null)
        {
            _popupMessage.text = $"{SocialClient.PartyReadyLeaderName} 发起准备确认，是否准备进入副本？";
        }

        if (_popupPrimaryLabel != null) _popupPrimaryLabel.text = "准备";
        if (_popupSecondaryLabel != null) _popupSecondaryLabel.text = "取消";

        OpenPopup();
    }

    private void OpenPopup()
    {
        _popupOpen = true;
        if (_popupRoot != null) _popupRoot.SetActive(true);
    }

    private void ClosePopup()
    {
        _popupOpen = false;
        if (_popupRoot != null) _popupRoot.SetActive(false);
        _mode = PopupMode.None;
    }

    private void OnPrimaryClicked()
    {
        if (_mode == PopupMode.Invite)
        {
            SocialClient.AcceptPartyInvite(_inviteFromId);
            ClosePopup();
        }
        else if (_mode == PopupMode.Ready)
        {
            SocialClient.SendPartyReady(true);
            ClosePopup();
        }
    }

    private void OnSecondaryClicked()
    {
        if (_mode == PopupMode.Invite)
        {
            SocialClient.RejectPartyInvite(_inviteFromId);
            ClosePopup();
        }
        else if (_mode == PopupMode.Ready)
        {
            SocialClient.SendPartyReady(false);
            ClosePopup();
        }
        else
        {
            ClosePopup();
        }
    }

    // ---------------------------------------------------------------- UGUI 工具

    private Canvas CreateCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        return canvas;
    }

    private RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Image AddImage(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private Text AddText(RectTransform rect, string content, int size, TextAnchor alignment, Color color)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.text = content;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size, string label, Color color, int fontSize, out Text labelText)
    {
        var rect = NewRect(name, parent, anchorMin, anchorMax, pivot, position, size);
        var image = AddImage(rect, color, true);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var labelRect = NewRect("Label", rect, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(labelRect);
        labelText = AddText(labelRect, label, fontSize, TextAnchor.MiddleCenter, Color.white);

        return button;
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (FindObjectOfType<EventSystem>() != null) return;

        var go = new GameObject("[SocialOverlayEventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        go.transform.SetParent(transform, false);
    }
}
