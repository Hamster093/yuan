using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 小地图生成器：在**当前场景**里建好整套东西并接线，跑在主线程、可见可撤销。
/// 之所以做成菜单而不是 InitializeOnLoad 一次性脚本：这套东西要往场景里加对象，
/// 抢跑时机不对会加进错误的场景，而且改完要能看到结果。
///
/// 生成内容：
///   UIRoot/MinimapCanvas（自带 Canvas，和别的面板一样是独立 Canvas 根）
///     └ MinimapPanel（220×220，右上角）
///         ├ Mask（ui_circle 圆形遮罩 + 深色底）
///         │   ├ Map（RawImage ← RenderTexture）
///         │   └ Blips（敌人图标父节点）
///         │       └ PlayerIcon（箭头）
///         └ Frame（ui_ring 描边）
///   MinimapCamera（正交俯视，渲染到 RenderTexture）
/// </summary>
public static class MinimapSetupMenu
{
    const string SpriteDir = "Assets/UI/Sprites";
    const string MinimapDir = "Assets/UI/Minimap";
    const string RtPath = MinimapDir + "/MinimapRT.renderTexture";
    const string ArrowPath = MinimapDir + "/arrow.png";

    const string RootName = "Minimap";
    const string CanvasName = "MinimapCanvas";
    const string PanelName = "MinimapPanel";
    const string CameraName = "MinimapCamera";

    const int PanelSize = 220;
    const int TextureSize = 256;
    const float ViewRadius = 25f;
    const float CameraHeight = 80f;

    [MenuItem("Tools/UI/生成小地图", false, 20)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("小地图", "Play 模式下的改动不会保存，请先退出 Play。", "好");
            return;
        }

        var circle = LoadSprite("ui_circle");
        var ring = LoadSprite("ui_ring");
        if (circle == null)
        {
            Debug.LogError($"[MINIMAP] 找不到圆形贴图，先确认 {SpriteDir}/ui_circle.png 存在且导入类型是 Sprite");
            return;
        }

        EnsureFolder(MinimapDir);

        var scene = SceneManager.GetActiveScene();
        var root = Object.FindObjectOfType<UIRoot>();

        RemoveExisting();

        // ---- 根空对象：小地图的所有场景物体都挂在它下面，方便整体开关/挪动/删除 ----
        var rootGo = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "生成小地图");
        if (root != null) rootGo.transform.SetParent(root.transform, false);

        // ---- Canvas（每个面板独立的 Canvas 根，和现有 UI 架构一致）----
        var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "生成小地图");
        canvasGo.transform.SetParent(rootGo.transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // ---- 面板 ----
        var panel = CreateRect(PanelName, canvasGo.transform);
        panel.anchorMin = Vector2.one;
        panel.anchorMax = Vector2.one;
        panel.pivot = Vector2.one;
        panel.sizeDelta = new Vector2(PanelSize, PanelSize);
        panel.anchoredPosition = new Vector2(-24f, -24f);

        // ---- 圆形遮罩 + 底 ----
        var maskGo = new GameObject("Mask", typeof(RectTransform), typeof(Image));
        maskGo.transform.SetParent(panel, false);
        Stretch((RectTransform)maskGo.transform);

        var maskImage = maskGo.GetComponent<Image>();
        maskImage.sprite = circle;
        maskImage.color = new Color(0.04f, 0.05f, 0.07f, 0.9f);
        maskImage.raycastTarget = false;

        var mask = maskGo.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        // ---- RenderTexture ----
        var renderTexture = LoadOrCreateRenderTexture();

        // ---- 地图画面 ----
        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
        mapGo.transform.SetParent(maskGo.transform, false);
        Stretch((RectTransform)mapGo.transform);

        var rawImage = mapGo.GetComponent<RawImage>();
        rawImage.texture = renderTexture;
        rawImage.raycastTarget = false;

        // ---- 敌人图标父节点 ----
        var blips = CreateRect("Blips", maskGo.transform);
        Stretch(blips);

        // ---- 玩家图标 ----
        var playerIcon = CreateRect("PlayerIcon", blips);
        playerIcon.anchorMin = new Vector2(0.5f, 0.5f);
        playerIcon.anchorMax = new Vector2(0.5f, 0.5f);
        playerIcon.pivot = new Vector2(0.5f, 0.5f);
        playerIcon.sizeDelta = new Vector2(18f, 18f);
        playerIcon.anchoredPosition = Vector2.zero;

        var arrow = LoadOrCreateArrow();
        var playerImage = playerIcon.gameObject.AddComponent<Image>();
        playerImage.sprite = arrow != null ? arrow : circle;
        playerImage.color = new Color(0.95f, 0.98f, 1f, 1f);
        playerImage.raycastTarget = false;

        // ---- 描边（放在遮罩外面，会被裁掉的是圆内内容）----
        if (ring != null)
        {
            var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(panel, false);
            Stretch((RectTransform)frameGo.transform);

            var frameImage = frameGo.GetComponent<Image>();
            frameImage.sprite = ring;
            frameImage.color = new Color(1f, 1f, 1f, 0.35f);
            frameImage.raycastTarget = false;
        }

        // ---- 相机 ----
        var cameraGo = new GameObject(CameraName);
        Undo.RegisterCreatedObjectUndo(cameraGo, "生成小地图");
        cameraGo.transform.SetParent(rootGo.transform, false);

        var camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = ViewRadius;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = CameraHeight * 2f + 50f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 1f);
        camera.targetTexture = renderTexture;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.depth = -5;

        int uiLayer = LayerMask.NameToLayer("UI");
        camera.cullingMask = uiLayer >= 0 ? ~(1 << uiLayer) : ~0;

        // ---- 挂脚本并接线 ----
        var minimap = panel.gameObject.AddComponent<Minimap>();
        var so = new SerializedObject(minimap);
        so.FindProperty("minimapCamera").objectReferenceValue = camera;
        so.FindProperty("mapImage").objectReferenceValue = rawImage;
        so.FindProperty("blipRoot").objectReferenceValue = blips;
        so.FindProperty("playerIcon").objectReferenceValue = playerIcon;
        so.FindProperty("enemyBlipSprite").objectReferenceValue = circle;
        so.FindProperty("viewRadius").floatValue = ViewRadius;
        so.FindProperty("cameraHeight").floatValue = CameraHeight;
        so.FindProperty("textureSize").intValue = TextureSize;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = rootGo;

        Debug.Log($"[MINIMAP] 已生成根节点 {RootName}（下含 {CanvasName} + {CameraName}），面板 {PanelSize}px，视野半径 {ViewRadius}m。别忘保存场景。");
    }

    [MenuItem("Tools/UI/移除小地图", false, 21)]
    public static void Remove()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("小地图", "Play 模式下不能改场景，请先退出 Play。", "好");
            return;
        }

        RemoveExisting();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[MINIMAP] 已移除小地图");
    }

    // ---------------------------------------------------------------- 内部

    /// <summary>
    /// 删掉上一次生成的小地图。先删根节点，再兜底删可能散落在外面的 Canvas / 相机
    /// （早期版本没有根节点，是直接挂在 UIRoot 下的）。
    /// </summary>
    private static void RemoveExisting()
    {
        foreach (var name in new[] { RootName, CanvasName, CameraName })
        {
            var go = GameObject.Find(name);
            while (go != null)
            {
                Object.DestroyImmediate(go);
                go = GameObject.Find(name);
            }
        }
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private static Sprite LoadSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{fileName}.png");
    }

    private static RenderTexture LoadOrCreateRenderTexture()
    {
        var existing = AssetDatabase.LoadAssetAtPath<RenderTexture>(RtPath);
        if (existing != null) return existing;

        var rt = new RenderTexture(TextureSize, TextureSize, 16, RenderTextureFormat.ARGB32)
        {
            name = "MinimapRT",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
        };

        AssetDatabase.CreateAsset(rt, RtPath);
        AssetDatabase.SaveAssets();
        return rt;
    }

    /// <summary>生成一个朝上的箭头贴图，避免依赖外部美术资源。</summary>
    private static Sprite LoadOrCreateArrow()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowPath);
        if (existing != null) return existing;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        var clear = new Color(1f, 1f, 1f, 0f);
        var solid = Color.white;
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

        // 三角形：顶点在正上方，底边在下，留 2px 边距
        float apexY = size - 2f;
        float baseY = 4f;
        float centerX = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            if (y < baseY || y > apexY) continue;

            // 这一行允许的半宽：越靠上越窄
            float t = Mathf.InverseLerp(apexY, baseY, y);   // 顶部 0 → 底部 1
            float halfWidth = Mathf.Lerp(0f, centerX - 3f, t);

            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - centerX);
                if (dx > halfWidth) continue;

                // 边缘一像素做个软过渡，缩放后不会毛刺
                float edge = Mathf.Clamp01(halfWidth - dx);
                pixels[y * size + x] = new Color(solid.r, solid.g, solid.b, Mathf.Clamp01(edge));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        EnsureFolder(MinimapDir);
        File.WriteAllBytes(ArrowPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(ArrowPath, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(ArrowPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(ArrowPath);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var leaf = Path.GetFileName(path);

        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, leaf);
    }
}
