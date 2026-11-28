using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成角色面板 / 装备面板两个预制体（布局参考明日方舟：终末地风格）。
/// 菜单：Tools/3D/重建角色与装备面板
/// 所有数值都是占位死数据，方便你在编辑器里改。
/// </summary>
public static class CharacterPanelBuilder
{
    const string Root = "Assets/UI";
    const string CharPath = Root + "/CharacterPanel.prefab";
    const string EquipPath = Root + "/EquipmentPanel.prefab";
    const string AvatarPath = Root + "/头像 千xiao.png";
    const string FontPath = Root + "/Fonts/SimHei.ttf";
    const string WhitePath = Root + "/Sprites/ui_white.png";
    const string CirclePath = Root + "/Sprites/ui_circle.png";

    // 配色（浅色 + 黄）
    static readonly Color Bg = new Color(0.93f, 0.93f, 0.94f, 0.99f);
    static readonly Color Ink = new Color(0.10f, 0.10f, 0.11f);
    static readonly Color Sub = new Color(0.36f, 0.36f, 0.38f);
    static readonly Color Yellow = new Color(0.95f, 0.82f, 0.05f);
    static readonly Color Slot = new Color(0.86f, 0.86f, 0.87f);
    static readonly Color SlotDark = new Color(0.78f, 0.78f, 0.80f);
    static readonly Color Line = new Color(0f, 0f, 0f, 0.12f);
    static readonly Color PanelWhite = new Color(0.97f, 0.97f, 0.97f, 0.95f);

    private static Font _font;
    private static Sprite _white;
    private static Sprite _circle;
    private static Sprite _avatar;

    [MenuItem("Tools/3D/重建角色与装备面板")]
    public static void BuildBoth()
    {
        EnsureAssets();
        BuildCharacter();
        BuildEquipment();
        BuildPlaceholder("GachaPanel", "寻访", "gacha");
        BuildPlaceholder("ShopPanel", "商店", "shop");
        Debug.Log("[UI] 角色 / 装备 / 寻访 / 商店面板已生成");
    }

    /// <summary>只生成寻访 / 商店占位面板，不动已调好的角色与装备面板。</summary>
    [MenuItem("Tools/3D/只生成占位面板")]
    public static void BuildPlaceholdersOnly()
    {
        EnsureAssets();
        BuildPlaceholder("GachaPanel", "寻访", "gacha");
        BuildPlaceholder("ShopPanel", "商店", "shop");
        Debug.Log("[UI] 寻访 / 商店占位面板已生成");
    }

    /// <summary>占位面板：标题 + 说明 + 关闭按钮。</summary>
    static void BuildPlaceholder(string prefabName, string title, string panelId)
    {
        var root = CreateCanvas(prefabName);
        var panel = root.AddComponent<SimplePanel>();
        var t = root.transform;

        CreateBackground(t, title);
        var closeButton = CreateCloseButton(t);

        var heading = CreateText(t, "Title", title, 64, TextAnchor.MiddleCenter, Ink);
        Place(heading.rectTransform, 0f, -360f, 1920f, 90f);

        var hint = CreateText(t, "Hint", "内容待补充", 26, TextAnchor.MiddleCenter, Sub);
        Place(hint.rectTransform, 0f, -460f, 1920f, 40f);

        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = panelId;
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/{prefabName}.prefab");
        Object.DestroyImmediate(root);
    }

    // ---------------------------------------------------------------- 角色面板

    static void BuildCharacter()
    {
        var root = CreateCanvas("CharacterPanel");
        var panel = root.AddComponent<CharacterPanel>();
        var t = root.transform;

        CreateBackground(t, "角色 / 总览");
        var closeButton = CreateCloseButton(t);

        CreateCharacterRail(t);
        CreateInfoBlock(t);
        CreateIllustration(t, 740f, "角色立绘占位");
        CreateRightColumn(t);

        var sideButtons = CreateSideButtons(t, activeIndex: 0);

        // 接线：侧边第三个按钮 → 装备页
        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = "character";
        so.FindProperty("equipmentTabButton").objectReferenceValue = sideButtons[2];
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, CharPath);
        Object.DestroyImmediate(root);
    }

    static void CreateInfoBlock(Transform t)
    {
        float x = 170f;

        // 名字
        var name = CreateText(t, "Name", "千咲", 52, TextAnchor.UpperLeft, Ink);
        Place(name.rectTransform, x, -130f, 420f, 60f);

        // 标签
        var tag1 = CreatePill(t, "Tag1", "太刀", x, -200f);
        CreatePill(t, "Tag2", "迅捷", x + 110f, -200f);

        // 分隔线
        var line = CreateImage(t, "Divider", Line, _white);
        Place(line.rectTransform, x, -252f, 430f, 2f);

        // 四项能力
        string[] labels = { "力量", "敏捷", "智识", "意志" };
        string[] values = { "82", "95", "41", "60" };

        for (int i = 0; i < 4; i++)
        {
            float px = x + i * 110f;

            var label = CreateText(t, $"Stat{i}Label", labels[i], 20, TextAnchor.UpperLeft, Sub);
            Place(label.rectTransform, px, -280f, 100f, 26f);

            var value = CreateText(t, $"Stat{i}Value", values[i], 38, TextAnchor.UpperLeft, Ink);
            Place(value.rectTransform, px, -310f, 100f, 46f);
        }

        // 三项数值
        var hp = CreateText(t, "Hp", "生命  1200", 22, TextAnchor.UpperLeft, Ink);
        Place(hp.rectTransform, x, -380f, 150f, 28f);

        var atk = CreateText(t, "Atk", "攻击  320", 22, TextAnchor.UpperLeft, Ink);
        Place(atk.rectTransform, x + 150f, -380f, 150f, 28f);

        var def = CreateText(t, "Def", "防御  80", 22, TextAnchor.UpperLeft, Ink);
        Place(def.rectTransform, x + 300f, -380f, 140f, 28f);

        // 技能
        var skillTitle = CreateText(t, "SkillTitle", "技能", 24, TextAnchor.UpperLeft, Sub);
        Place(skillTitle.rectTransform, x, -430f, 120f, 30f);

        for (int i = 0; i < 4; i++)
        {
            var icon = CreateImage(t, $"Skill{i + 1}", SlotDark, _circle);
            Place(icon.rectTransform, x + i * 96f, -470f, 76f, 76f);

            var level = CreateText(t, $"Skill{i + 1}Lv", "Lv.1", 16, TextAnchor.LowerRight, Sub);
            Place(level.rectTransform, x + i * 96f, -470f, 76f, 76f);
        }
    }

    static void CreateRightColumn(Transform t)
    {
        float x = 1360f;

        // 等级
        var level = CreateText(t, "Level", "1", 120, TextAnchor.UpperRight, Ink);
        Place(level.rectTransform, x + 200f, -60f, 220f, 130f);

        var levelLabel = CreateText(t, "LevelLabel", "LEVEL / 1", 22, TextAnchor.UpperRight, Sub);
        Place(levelLabel.rectTransform, x + 200f, -190f, 220f, 30f);

        // 精英化
        var elite = CreateText(t, "Elite", "精英化", 22, TextAnchor.UpperLeft, Sub);
        Place(elite.rectTransform, x, -240f, 120f, 30f);

        for (int i = 0; i < 4; i++)
        {
            var diamond = CreateImage(t, $"Elite{i + 1}", i == 0 ? Yellow : SlotDark, _white);
            Place(diamond.rectTransform, x + 110f + i * 30f, -238f, 18f, 18f);
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // 两个按钮
        CreateButton(t, "LevelUp", "等级提升  +", x, -290f, 190f, 50f, PanelWhite, Ink, 22);
        CreateButton(t, "Expand", "能力扩展  +", x + 205f, -290f, 190f, 50f, PanelWhite, Ink, 22);

        // 武器
        var weaponTitle = CreateText(t, "WeaponTitle", "武器", 22, TextAnchor.UpperLeft, Sub);
        Place(weaponTitle.rectTransform, x, -370f, 120f, 28f);

        var weaponSlot = CreateImage(t, "WeaponSlot", Slot, _white);
        Place(weaponSlot.rectTransform, x, -404f, 150f, 150f);

        var weaponLv = CreateText(t, "WeaponLv", "Lv.1", 20, TextAnchor.UpperLeft, Ink);
        Place(weaponLv.rectTransform, x + 8f, -410f, 100f, 26f);

        var weaponHint = CreateText(t, "WeaponHint", "武器占位", 18, TextAnchor.LowerCenter, Sub);
        Place(weaponHint.rectTransform, x, -530f, 150f, 24f);

        // 装备 5 格
        var equipTitle = CreateText(t, "EquipTitle", "装备", 22, TextAnchor.UpperLeft, Sub);
        Place(equipTitle.rectTransform, x + 170f, -370f, 120f, 28f);

        for (int i = 0; i < 5; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float px = x + 170f + col * 100f;
            float py = -404f - row * 100f;

            var slot = CreateImage(t, $"EquipSlot{i + 1}", Slot, _white);
            Place(slot.rectTransform, px, py, 90f, 90f);

            var label = CreateText(t, $"EquipLabel{i + 1}", (i + 1).ToString(), 18, TextAnchor.UpperLeft, Sub);
            Place(label.rectTransform, px + 6f, py - 4f, 60f, 24f);
        }
    }

    // ---------------------------------------------------------------- 装备面板

    static void BuildEquipment()
    {
        var root = CreateCanvas("EquipmentPanel");
        var panel = root.AddComponent<EquipmentPanel>();
        var t = root.transform;

        CreateBackground(t, "千咲 / 装备");
        var closeButton = CreateCloseButton(t);

        CreateCharacterRail(t);
        CreateIllustration(t, 330f, "角色剪影占位");

        // 五个槽位
        var slots = new Button[5];
        var labels = new Text[5];

        slots[0] = CreateSlot(t, "护甲", "Slot0", 860f, -120f, 300f, 280f, out labels[0]);
        slots[1] = CreateSlot(t, "配件·一", "Slot1", 1200f, -120f, 280f, 170f, out labels[1]);
        slots[2] = CreateSlot(t, "配件·二", "Slot2", 1200f, -310f, 280f, 170f, out labels[2]);
        slots[3] = CreateSlot(t, "护手", "Slot3", 860f, -430f, 300f, 220f, out labels[3]);
        slots[4] = CreateSlot(t, "战术物品", "Slot4", 1200f, -500f, 280f, 170f, out labels[4]);

        // 右侧详情
        float x = 1540f;

        var detailTitle = CreateText(t, "DetailTitle", "装备加成", 26, TextAnchor.UpperLeft, Ink);
        Place(detailTitle.rectTransform, x, -100f, 320f, 34f);

        var detailBody = CreateText(t, "DetailBody", "防御力  +140\n智识  +109\n意志  +309", 20, TextAnchor.UpperLeft, Sub);
        Place(detailBody.rectTransform, x, -146f, 320f, 120f);

        var groupTitle = CreateText(t, "GroupTitle", "套组效果", 22, TextAnchor.UpperLeft, Ink);
        Place(groupTitle.rectTransform, x, -290f, 320f, 30f);

        var groupBody = CreateText(t, "GroupBody", "无套组效果", 20, TextAnchor.UpperLeft, Sub);
        Place(groupBody.rectTransform, x, -326f, 320f, 60f);

        var itemTitle = CreateText(t, "ItemTitle", "战术物品", 22, TextAnchor.UpperLeft, Ink);
        Place(itemTitle.rectTransform, x, -410f, 320f, 30f);

        var itemBody = CreateText(t, "ItemBody",
            "使用后，每秒回复 5% 最大生命值，\n持续 6 秒。", 19, TextAnchor.UpperLeft, Sub);
        Place(itemBody.rectTransform, x, -446f, 320f, 90f);

        var craftButton = CreateButton(t, "Craft", "装备制造", x, -580f, 150f, 48f, PanelWhite, Ink, 20);
        var replaceButton = CreateButton(t, "Replace", "更换", x + 165f, -580f, 150f, 48f, Yellow, Ink, 20);

        var sideButtons = CreateSideButtons(t, activeIndex: 2);

        // 接线
        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = "equipment";
        so.FindProperty("characterTabButton").objectReferenceValue = sideButtons[0];
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.FindProperty("detailTitle").objectReferenceValue = detailTitle;
        so.FindProperty("detailBody").objectReferenceValue = detailBody;
        so.FindProperty("replaceButton").objectReferenceValue = replaceButton;

        var slotArray = so.FindProperty("slotButtons");
        slotArray.arraySize = 5;
        var labelArray = so.FindProperty("slotLabels");
        labelArray.arraySize = 5;

        for (int i = 0; i < 5; i++)
        {
            slotArray.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            labelArray.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, EquipPath);
        Object.DestroyImmediate(root);
    }

    static Button CreateSlot(Transform t, string title, string name, float x, float y,
        float width, float height, out Text stateLabel)
    {
        var bg = CreateImage(t, name, Slot, _white);
        Place(bg.rectTransform, x, y, width, height);

        var label = CreateText(t, name + "Title", title, 22, TextAnchor.UpperLeft, Ink);
        Place(label.rectTransform, x + 14f, y - 10f, 200f, 30f);

        var hint = CreateText(t, name + "Hint", "点击装备", 18, TextAnchor.LowerRight, Sub);
        Place(hint.rectTransform, x, y - height + 40f, width - 14f, 28f);

        stateLabel = CreateText(t, name + "State", "", 18, TextAnchor.LowerLeft, Yellow);
        Place(stateLabel.rectTransform, x + 14f, y - height + 40f, width - 28f, 28f);

        var button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        bg.raycastTarget = true;
        return button;
    }

    // ---------------------------------------------------------------- 公共部件

    static GameObject CreateCanvas(string name)
    {
        var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        return root;
    }

    static void CreateBackground(Transform t, string breadcrumb)
    {
        var bg = CreateImage(t, "Background", Bg, _white);
        Stretch(bg.rectTransform, 0f);

        var crumb = CreateText(t, "Breadcrumb", breadcrumb, 26, TextAnchor.UpperLeft, Sub);
        Place(crumb.rectTransform, 60f, -34f, 420f, 36f);
    }

    static Button CreateCloseButton(Transform t)
    {
        var button = CreateButton(t, "Close", "X", 1780f, -30f, 56f, 56f, PanelWhite, Ink, 26);
        return button;
    }

    static void CreateCharacterRail(Transform t)
    {
        for (int i = 0; i < 6; i++)
        {
            float y = -120f - i * 100f;

            var slot = CreateImage(t, $"Avatar{i + 1}", i == 0 ? Slot : SlotDark, i == 0 ? _avatar : _circle);
            Place(slot.rectTransform, 48f, y, 84f, 84f);

            if (i == 0)
            {
                // 当前选中标记
                var marker = CreateImage(t, "AvatarMarker", Yellow, _white);
                Place(marker.rectTransform, 36f, y - 6f, 4f, 96f);
            }
        }
    }

    static void CreateIllustration(Transform t, float x, string label)
    {
        var bg = CreateImage(t, "Illustration", new Color(0.88f, 0.88f, 0.89f), _white);
        Place(bg.rectTransform, x, -140f, 520f, 780f);

        var text = CreateText(t, "IllustrationHint", label, 24, TextAnchor.MiddleCenter, Sub);
        Stretch(text.rectTransform, 0f);
    }

    static Button[] CreateSideButtons(Transform t, int activeIndex)
    {
        string[] labels = { "角色", "背包", "装备", "设置" };
        var buttons = new Button[4];

        for (int i = 0; i < 4; i++)
        {
            bool active = i == activeIndex;
            var button = CreateButton(t, $"Side{i + 1}", labels[i], 1840f, -300f - i * 86f, 56f, 56f,
                active ? Yellow : PanelWhite, Ink, 16);

            buttons[i] = button;
        }

        return buttons;
    }

    static Button CreateButton(Transform parent, string name, string label, float x, float y,
        float width, float height, Color bgColor, Color textColor, int fontSize)
    {
        var image = CreateImage(parent, name, bgColor, _white);
        Place(image.rectTransform, x, y, width, height);

        var text = CreateText(image.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, textColor);
        Stretch(text.rectTransform, 2f);

        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        image.raycastTarget = true;
        return button;
    }

    static RectTransform CreatePill(Transform parent, string name, string label, float x, float y)
    {
        var bg = CreateImage(parent, name, PanelWhite, _white);
        Place(bg.rectTransform, x, y, 96f, 30f);

        var text = CreateText(bg.transform, "Label", label, 18, TextAnchor.MiddleCenter, Sub);
        Stretch(text.rectTransform, 0f);

        return bg.rectTransform;
    }

    static Image CreateImage(Transform parent, string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.type = Image.Type.Simple;

        return image;
    }

    static Text CreateText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.text = content;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    /// <summary>左上角锚定：x/y 为相对屏幕左上角的位置，y 传负数。</summary>
    static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    // ---------------------------------------------------------------- 资源

    static void EnsureAssets()
    {
        _font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        _white = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
        _circle = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
        _avatar = EnsureSprite(AvatarPath);
    }

    static Sprite EnsureSprite(string path)
    {
        if (!File.Exists(path)) return null;

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
            importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
