using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 运行时生成的 HUD：玩家血条、技能冷却、敌人血条（屏幕正上方）、伤害飘字。
/// 全部用代码构建，不依赖 prefab，方便随时改布局。
/// </summary>
public sealed class Hud : MonoBehaviour
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerCombat combat;

    [Header("布局")]
    [SerializeField] private Color playerBarColor = new Color(0.85f, 0.25f, 0.25f);
    [SerializeField] private Color enemyBarColor = new Color(0.9f, 0.45f, 0.15f);

    private Font _font;
    private Sprite _white;

    private RectTransform _playerFill;
    private Text _playerText;

    private RectTransform _skill1Fill;
    private RectTransform _skill2Fill;
    private Text _skill1Text;
    private Text _skill2Text;

    private CanvasGroup _enemyGroup;
    private RectTransform _enemyFill;
    private Text _enemyName;

    private Text _promptText;

    private readonly List<PopupItem> _popups = new List<PopupItem>();
    private readonly List<DamagePopup.Entry> _incoming = new List<DamagePopup.Entry>();
    private Transform _popupRoot;

    private sealed class PopupItem
    {
        public Text text;
        public float spawnTime;
        public Vector3 world;
    }

    private void Awake()
    {
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        _white = CreateWhiteSprite();

        if (playerHealth == null) playerHealth = FindObjectOfType<PlayerHealth>();
        if (combat == null) combat = FindObjectOfType<PlayerCombat>();

        BuildCanvas();
    }

    private static Sprite CreateWhiteSprite()
    {
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
            texture.SetPixel(x, y, Color.white);

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- 构建

    private void BuildCanvas()
    {
        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = canvasGo.transform;

        BuildPlayerBar(root);
        BuildSkills(root);
        BuildEnemyBar(root);
        BuildPrompt(root);

        var popupRoot = new GameObject("Popups");
        popupRoot.transform.SetParent(root, false);
        var popupRect = popupRoot.AddComponent<RectTransform>();
        popupRect.anchorMin = Vector2.zero;
        popupRect.anchorMax = Vector2.one;
        popupRect.offsetMin = Vector2.zero;
        popupRect.offsetMax = Vector2.zero;
        _popupRoot = popupRoot.transform;
    }

    private void BuildPlayerBar(Transform root)
    {
        var background = CreatePanel(root, "PlayerBar", new Vector2(0f, 0f), new Vector2(520f, 26f),
            new Vector2(320f, 90f), new Color(0f, 0f, 0f, 0.55f));

        _playerFill = CreateFill(background, "Fill", playerBarColor);

        _playerText = CreateText(background, "Text", "100 / 100", 18, TextAnchor.MiddleCenter);
    }

    private void BuildSkills(Transform root)
    {
        _skill1Fill = CreateSkillIcon(root, "Skill1", new Vector2(-120f, 0f), "1", out _skill1Text);
        _skill2Fill = CreateSkillIcon(root, "Skill2", new Vector2(120f, 0f), "2", out _skill2Text);
    }

    private RectTransform CreateSkillIcon(Transform root, string name, Vector2 offset, string key, out Text cdText)
    {
        var container = CreatePanel(root, name, new Vector2(0.5f, 0f), new Vector2(84f, 84f),
            new Vector2(offset.x, 170f), new Color(0f, 0f, 0f, 0.55f));

        // 冷却遮罩：从下往上填满表示剩余冷却
        var fill = CreateFill(container, "Cooldown", new Color(0f, 0f, 0f, 0.75f));
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        var label = CreateText(container, "Key", key, 32, TextAnchor.MiddleCenter);
        label.color = new Color(1f, 1f, 1f, 0.85f);

        cdText = CreateText(container, "Cd", "", 22, TextAnchor.MiddleCenter);
        cdText.color = new Color(1f, 0.95f, 0.6f);

        return fill;
    }

    private void BuildPrompt(Transform root)
    {
        _promptText = CreateText(root, "Prompt", "", 30, TextAnchor.MiddleCenter);
        _promptText.color = new Color(1f, 0.95f, 0.75f);

        var rect = _promptText.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 250f);
        rect.sizeDelta = new Vector2(600f, 50f);

        _promptText.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        InteractionPrompt.Changed += OnPromptChanged;
    }

    private void OnDisable()
    {
        InteractionPrompt.Changed -= OnPromptChanged;
    }

    private void OnPromptChanged(string text)
    {
        if (_promptText == null) return;

        bool show = !string.IsNullOrEmpty(text);
        _promptText.gameObject.SetActive(show);
        if (show) _promptText.text = text;
    }

    private void BuildEnemyBar(Transform root)
    {
        var holder = new GameObject("EnemyBar");
        holder.transform.SetParent(root, false);

        var rect = holder.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -48f);
        rect.sizeDelta = new Vector2(680f, 52f);

        _enemyGroup = holder.AddComponent<CanvasGroup>();
        _enemyGroup.alpha = 0f;

        _enemyName = CreateText(holder.transform, "Name", "ENEMY", 18, TextAnchor.MiddleCenter);
        var nameRect = _enemyName.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.pivot = new Vector2(0.5f, 1f);
        nameRect.sizeDelta = new Vector2(0f, 24f);

        var background = CreatePanel(holder.transform, "Bar", new Vector2(0.5f, 0f), new Vector2(680f, 20f),
            new Vector2(0f, 4f), new Color(0f, 0f, 0f, 0.6f));

        _enemyFill = CreateFill(background, "Fill", enemyBarColor);
    }

    private RectTransform CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 size,
        Vector2 position, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = go.GetComponent<Image>();
        image.sprite = _white;
        image.color = color;
        image.raycastTarget = false;

        return rect;
    }

    private RectTransform CreateFill(RectTransform background, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(background, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.sprite = _white;
        image.color = color;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.raycastTarget = false;

        return rect;
    }

    private Text CreateText(Transform parent, string name, string content, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var text = go.GetComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.alignment = anchor;
        text.text = content;
        text.color = Color.white;
        text.raycastTarget = false;

        return text;
    }

    // ---------------------------------------------------------------- 更新

    private void Update()
    {
        UpdatePlayerBar();
        UpdateSkills();
        UpdateEnemyBar();
        UpdatePopups();
    }

    private void UpdatePlayerBar()
    {
        if (playerHealth == null || _playerFill == null) return;

        float ratio = playerHealth.Max > 0f ? playerHealth.Current / playerHealth.Max : 0f;
        SetFill(_playerFill, ratio);

        if (_playerText != null)
        {
            _playerText.text = $"{Mathf.CeilToInt(playerHealth.Current)} / {Mathf.CeilToInt(playerHealth.Max)}";
        }
    }

    private void UpdateSkills()
    {
        if (combat == null) return;

        UpdateSkillFill(_skill1Fill, _skill1Text, combat.Skill1Remaining, combat.Skill1Cooldown);
        UpdateSkillFill(_skill2Fill, _skill2Text, combat.Skill2Remaining, combat.Skill2Cooldown);
    }

    private void UpdateSkillFill(RectTransform fill, Text text, float remaining, float total)
    {
        if (fill == null) return;

        float ratio = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;

        var image = fill.GetComponent<Image>();
        if (image != null) image.fillAmount = ratio;

        if (text != null)
        {
            text.text = remaining > 0.05f ? remaining.ToString("0.0") : "";
        }
    }

    private void UpdateEnemyBar()
    {
        if (_enemyGroup == null) return;

        var enemy = FindNearestEnemy();
        if (enemy == null)
        {
            _enemyGroup.alpha = Mathf.MoveTowards(_enemyGroup.alpha, 0f, Time.deltaTime * 4f);
            return;
        }

        _enemyGroup.alpha = Mathf.MoveTowards(_enemyGroup.alpha, 1f, Time.deltaTime * 6f);

        float ratio = enemy.Max > 0f ? enemy.Current / enemy.Max : 0f;
        SetFill(_enemyFill, ratio);
    }

    private EnemyHealth FindNearestEnemy()
    {
        EnemyHealth nearest = null;
        float best = 25f;
        Vector3 origin = playerHealth != null ? playerHealth.transform.position : Vector3.zero;

        foreach (var enemy in FindObjectsOfType<EnemyHealth>())
        {
            if (enemy.IsDead) continue;

            float distance = Vector3.Distance(origin, enemy.transform.position);
            if (distance >= best) continue;

            best = distance;
            nearest = enemy;
        }

        return nearest;
    }

    private static void SetFill(RectTransform fill, float ratio)
    {
        if (fill == null) return;

        var image = fill.GetComponent<Image>();
        if (image == null) return;

        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.fillAmount = Mathf.Clamp01(ratio);
    }

    // ---------------------------------------------------------------- 飘字

    private void UpdatePopups()
    {
        if (DamagePopup.Drain(_incoming) > 0)
        {
            foreach (var entry in _incoming)
            {
                CreatePopup(entry);
            }

            _incoming.Clear();
        }

        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var popup = _popups[i];
            float age = Time.time - popup.spawnTime;

            if (age > 1f || popup.text == null)
            {
                if (popup.text != null) Destroy(popup.text.gameObject);
                _popups.RemoveAt(i);
                continue;
            }

            Vector3 world = popup.world + Vector3.up * (age * 1.2f);
            Vector3 screen = Camera.main != null ? Camera.main.WorldToScreenPoint(world) : world;

            popup.text.rectTransform.position = screen;
            popup.text.color = new Color(1f, 0.9f, 0.4f, 1f - age);
            popup.text.fontSize = Mathf.RoundToInt(Mathf.Lerp(40f, 26f, age));
        }
    }

    private void CreatePopup(DamagePopup.Entry entry)
    {
        var text = CreateText(_popupRoot, "Damage", entry.amount.ToString(), 40, TextAnchor.MiddleCenter);

        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.sizeDelta = new Vector2(200f, 60f);

        text.color = entry.critical ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.9f, 0.4f);

        _popups.Add(new PopupItem
        {
            text = text,
            spawnTime = Time.time,
            world = entry.worldPosition,
        });
    }
}
