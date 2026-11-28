using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成战斗 HUD 预制体（布局参考鸣潮/原神那类动作手游）。
/// 菜单：Tools/3D/重建战斗 HUD（会覆盖 Assets/UI/CombatHud.prefab）
/// </summary>
public static class CombatHudBuilder
{
    const string RootFolder = "Assets/UI";
    const string SpriteFolder = RootFolder + "/Sprites";
    const string FontFolder = RootFolder + "/Fonts";
    const string PrefabPath = RootFolder + "/CombatHud.prefab";

    const string WhitePath = SpriteFolder + "/ui_white.png";
    const string CirclePath = SpriteFolder + "/ui_circle.png";
    const string RingPath = SpriteFolder + "/ui_ring.png";
    const string FontPath = FontFolder + "/SimHei.ttf";

    // 1920x1080 下的配色
    static readonly Color PanelDark = new Color(0.06f, 0.07f, 0.09f, 0.72f);
    static readonly Color PanelLine = new Color(1f, 1f, 1f, 0.12f);
    static readonly Color TextMain = new Color(0.96f, 0.95f, 0.92f);
    static readonly Color TextDim = new Color(0.72f, 0.73f, 0.75f);
    static readonly Color BossRed = new Color(0.85f, 0.25f, 0.22f);
    static readonly Color BossStagger = new Color(0.95f, 0.8f, 0.35f);
    static readonly Color HpGreen = new Color(0.45f, 0.85f, 0.45f);
    static readonly Color ShieldBlue = new Color(0.45f, 0.75f, 1f);
    static readonly Color SkillReady = new Color(0.9f, 0.9f, 0.95f);

    private static Font _font;
    private static Sprite _white;
    private static Sprite _circle;
    private static Sprite _ring;

    [MenuItem("Tools/3D/重建战斗 HUD")]
    public static void Build()
    {
        EnsureAssets();

        _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        _white = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
        _circle = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
        _ring = AssetDatabase.LoadAssetAtPath<Sprite>(RingPath);

        var root = new GameObject("CombatHud", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var hud = root.AddComponent<CombatHud>();

            BuildBossBar(root.transform, hud);
            BuildQuest(root.transform, hud);
            BuildSquad(root.transform, hud);
            BuildPlayerStatus(root.transform, hud);
            BuildSkills(root.transform, hud);
            BuildTopBar(root.transform, hud);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[HUD] 战斗 HUD 预制体已生成: " + PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ---------------------------------------------------------------- 各区域

    static void BuildBossBar(Transform parent, CombatHud hud)
    {
        var bar = CreateRect(parent, "BossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -28f), new Vector2(760f, 70f));
        bar.pivot = new Vector2(0.5f, 1f);

        var name = CreateText(bar, "Name", "白墨界卫  Lv.80", 26, TextAnchor.MiddleCenter);
        Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(0f, 32f));

        var hpBg = CreateImage(bar, "HpBg", PanelDark, _white);
        Anchor(hpBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), new Vector2(0f, 14f));

        var hpFill = CreateImage(hpBg.transform, "HpFill", BossRed, _white);
        Stretch(hpFill.rectTransform, 1f);
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpFill.fillAmount = 0.78f;

        var staggerBg = CreateImage(bar, "StaggerBg", PanelDark, _white);
        Anchor(staggerBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(0f, 5f));

        var staggerFill = CreateImage(staggerBg.transform, "StaggerFill", BossStagger, _white);
        Stretch(staggerFill.rectTransform, 1f);
        staggerFill.type = Image.Type.Filled;
        staggerFill.fillMethod = Image.FillMethod.Horizontal;
        staggerFill.fillAmount = 0.45f;

        hud.bossNameText = name;
        hud.bossHpFill = hpFill;
        hud.bossStaggerFill = staggerFill;
    }

    static void BuildQuest(Transform parent, CombatHud hud)
    {
        var panel = CreateImage(parent, "QuestPanel", PanelDark, _white);
        Anchor(panel.rectTransform, new Vector2(0f, 0.62f), new Vector2(0f, 0.62f),
            new Vector2(36f, 0f), new Vector2(430f, 104f));
        panel.rectTransform.pivot = new Vector2(0f, 1f);

        var accent = CreateImage(panel.transform, "Accent", new Color(0.95f, 0.78f, 0.35f, 0.9f), _white);
        Anchor(accent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(3f, 0f));

        var title = CreateText(panel.transform, "Title", "危境影显 · 白墨界卫", 22, TextAnchor.MiddleLeft);
        Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -10f), new Vector2(-24f, 28f));

        var line = CreateImage(panel.transform, "Line", PanelLine, _white);
        Anchor(line.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -42f), new Vector2(-24f, 1f));

        var progress = CreateText(panel.transform, "Progress", "击退白墨界卫        0 / 1", 20, TextAnchor.MiddleLeft);
        Anchor(progress.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -52f), new Vector2(-24f, 26f));
        progress.color = TextDim;

        hud.questTitleText = title;
        hud.questProgressText = progress;
    }

    static void BuildSquad(Transform parent, CombatHud hud)
    {
        var bar = CreateRect(parent, "SquadBar", Vector2.zero, Vector2.zero,
            new Vector2(36f, 36f), new Vector2(520f, 118f));

        hud.squadHpFills = new Image[4];

        for (int i = 0; i < 4; i++)
        {
            float x = i * 128f;

            var slot = CreateRect(bar, $"Slot{i + 1}", Vector2.zero, Vector2.zero,
                new Vector2(x, 0f), new Vector2(112f, 112f));

            // 头像底
            var avatar = CreateImage(slot, "Avatar", new Color(0.18f, 0.2f, 0.24f, 0.95f), i % 2 == 0 ? _circle : _white);
            Anchor(avatar.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 18f), new Vector2(0f, -18f));

            // 元素点
            var element = CreateImage(slot, "Element", new Color(1f, 0.72f, 0.3f), _circle);
            Anchor(element.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(6f, 20f), new Vector2(16f, 16f));

            // 血条
            var hpBg = CreateImage(slot, "HpBg", new Color(0f, 0f, 0f, 0.7f), _white);
            Anchor(hpBg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 8f), new Vector2(0f, 8f));

            var hpFill = CreateImage(hpBg.transform, "HpFill", HpGreen, _white);
            Stretch(hpFill.rectTransform, 1f);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = 1f - i * 0.15f;

            // 编号
            var index = CreateText(slot, "Index", (i + 1).ToString(), 18, TextAnchor.UpperLeft);
            Anchor(index.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(8f, -6f), new Vector2(24f, 24f));
            index.color = TextMain;

            hud.squadHpFills[i] = hpFill;
        }
    }

    static void BuildPlayerStatus(Transform parent, CombatHud hud)
    {
        var group = CreateRect(parent, "PlayerStatus", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 46f), new Vector2(480f, 52f));
        group.pivot = new Vector2(0.5f, 0f);

        var text = CreateText(group, "HpText", "32647 / 482", 20, TextAnchor.MiddleCenter);
        Anchor(text.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -18f), new Vector2(0f, 24f));
        text.color = TextMain;

        var hpBg = CreateImage(group, "HpBg", new Color(0f, 0f, 0f, 0.75f), _white);
        Anchor(hpBg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, 16f), new Vector2(0f, 14f));

        var hpFill = CreateImage(hpBg.transform, "HpFill", HpGreen, _white);
        Stretch(hpFill.rectTransform, 1f);
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpFill.fillAmount = 0.86f;

        var shieldBg = CreateImage(group, "ShieldBg", new Color(0f, 0f, 0f, 0.6f), _white);
        Anchor(shieldBg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, 6f), new Vector2(0f, 6f));

        var shieldFill = CreateImage(shieldBg.transform, "ShieldFill", ShieldBlue, _white);
        Stretch(shieldFill.rectTransform, 1f);
        shieldFill.type = Image.Type.Filled;
        shieldFill.fillMethod = Image.FillMethod.Horizontal;
        shieldFill.fillAmount = 0.3f;

        hud.playerHpFill = hpFill;
        hud.playerShieldFill = shieldFill;
        hud.playerHpText = text;
    }

    static void BuildSkills(Transform parent, CombatHud hud)
    {
        var bar = CreateRect(parent, "SkillBar", new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-52f, 54f), new Vector2(240f, 120f));
        bar.pivot = new Vector2(1f, 0f);

        hud.skill1Fill = BuildSkillSlot(bar, "Skill1", 34f, "1", "Skill1", out var cd1, out _);
        hud.skill1CdText = cd1;

        hud.skill2Fill = BuildSkillSlot(bar, "Skill2", 148f, "2", "Skill2", out var cd2, out _);
        hud.skill2CdText = cd2;
    }

    static Image BuildSkillSlot(RectTransform parent, string name, float x, string key, string label,
        out Text cdText, out Text labelText)
    {
        var slot = CreateRect(parent, name, Vector2.zero, Vector2.zero,
            new Vector2(x, 0f), new Vector2(96f, 96f));

        var bg = CreateImage(slot, "Bg", new Color(0.1f, 0.11f, 0.14f, 0.85f), _circle);
        Stretch(bg.rectTransform, 1f);

        var ring = CreateImage(slot, "Ring", new Color(1f, 1f, 1f, 0.35f), _ring);
        Stretch(ring.rectTransform, 1f);

        // 冷却遮罩：从下往上填
        var cdFill = CreateImage(slot, "CdFill", new Color(0f, 0f, 0f, 0.65f), _circle);
        Stretch(cdFill.rectTransform, 1f);
        cdFill.type = Image.Type.Filled;
        cdFill.fillMethod = Image.FillMethod.Vertical;
        cdFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        cdFill.fillAmount = 0f;

        cdText = CreateText(slot, "CdText", "", 24, TextAnchor.MiddleCenter);
        Stretch(cdText.rectTransform, 0f);
        cdText.color = SkillReady;

        labelText = CreateText(slot, "Key", key, 18, TextAnchor.LowerRight);
        Anchor(labelText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-8f, 4f), new Vector2(20f, 20f));
        labelText.color = TextDim;

        var nameText = CreateText(slot, "Name", label, 16, TextAnchor.UpperCenter);
        Anchor(nameText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, -18f), new Vector2(0f, 18f));
        nameText.color = TextDim;

        return cdFill;
    }

    static void BuildTopBar(Transform parent, CombatHud hud)
    {
        var bar = CreateRect(parent, "TopBar", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-28f, -24f), new Vector2(320f, 56f));
        bar.pivot = new Vector2(1f, 1f);

        hud.characterButton = BuildToolButton(bar, "BtnCharacter", 0f, "角色");
        hud.inventoryButton = BuildToolButton(bar, "BtnInventory", 108f, "背包");
    }

    static Button BuildToolButton(RectTransform parent, string name, float x, string label)
    {
        var button = CreateImage(parent, name, PanelDark, _white);
        Anchor(button.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-x, 0f), new Vector2(96f, 48f));

        var text = CreateText(button.transform, "Label", label, 22, TextAnchor.MiddleCenter);
        Stretch(text.rectTransform, 0f);
        text.color = TextMain;

        var component = button.gameObject.AddComponent<Button>();
        component.targetGraphic = button;
        button.raycastTarget = true;
        return component;
    }

    // ---------------------------------------------------------------- 工具

    static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        return rect;
    }

    static Image CreateImage(Transform parent, string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    static Text CreateText(Transform parent, string name, string content, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = TextMain;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        return text;
    }

    /// <summary>把子物体铺满父级并留出 padding。</summary>
    static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    /// <summary>按锚点 + 偏移设置矩形。</summary>
    static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    // ---------------------------------------------------------------- 资源

    static void EnsureAssets()
    {
        EnsureFolder("Assets", "UI");
        EnsureFolder(RootFolder, "Sprites");
        EnsureFolder(RootFolder, "Fonts");

        EnsureTexture(WhitePath, 8, 0);
        EnsureTexture(CirclePath, 128, 1);
        EnsureTexture(RingPath, 128, 2);
        EnsureFont();
    }

    static void EnsureFolder(string parent, string name)
    {
        if (AssetDatabase.IsValidFolder($"{parent}/{name}")) return;
        AssetDatabase.CreateFolder(parent, name);
    }

    /// <summary>shape: 0 = 纯白方块, 1 = 实心圆, 2 = 圆环。</summary>
    static void EnsureTexture(string path, int size, int shape)
    {
        if (File.Exists(path)) return;

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (shape == 0)
                {
                    texture.SetPixel(x, y, Color.white);
                    continue;
                }

                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha;
                if (shape == 1)
                {
                    alpha = Mathf.Clamp01((1f - distance) * 24f);
                }
                else
                {
                    float ring = Mathf.Abs(distance - 0.88f);
                    alpha = Mathf.Clamp01((0.12f - ring) * 24f);
                }

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    /// <summary>项目里没有中文字体时，从系统复制一份（仅本地开发用，不进版本库）。</summary>
    static void EnsureFont()
    {
        if (File.Exists(FontPath)) return;

        const string systemFont = "C:/Windows/Fonts/simhei.ttf";
        if (!File.Exists(systemFont))
        {
            Debug.LogWarning("[HUD] 找不到中文字体，中文会显示成方块");
            return;
        }

        File.Copy(systemFont, FontPath);
        AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceUpdate);
        Debug.Log("[HUD] 已从系统复制中文字体（仅本地开发，注意授权）");
    }
}
