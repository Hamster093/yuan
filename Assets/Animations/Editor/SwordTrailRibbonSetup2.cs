using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：重做刀身拖尾贴图（沿时间轴和刀身宽度双向渐隐）+ 加法材质，
/// 并把材质直接挂到 Player.prefab 的 SwordTrailRibbon 上。
/// 删除 Assets/Animations/.katana_ribbon2 可重跑。
/// </summary>
[InitializeOnLoad]
public static class SwordTrailRibbonSetup2
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string TexturePath = Folder + "/sword_trail.png";
    const string MaterialPath = Folder + "/SwordTrailRibbon.mat";
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Animations/.katana_ribbon2";

    static SwordTrailRibbonSetup2()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        CreateTexture();
        var material = CreateMaterial();
        AssignToPrefab(material);

        AssetDatabase.SaveAssets();
        Debug.Log("[RIBBON2] texture + material + prefab 绑定完成");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int width = 128;   // u：0 = 最旧（刀尾） → 1 = 最新（刀身）
        const int height = 128;  // v：0 = 内侧（朝角色） → 1 = 外侧

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int x = 0; x < width; x++)
        {
            float u = x / (float)(width - 1);

            // 刀尾渐隐：越旧越透明，尾部拖得长一点
            float tailFade = Mathf.Pow(Mathf.SmoothStep(0f, 1f, u), 1.4f);

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);

                // 内侧渐隐、外侧留亮：形成一条贴着刀锋的光
                float innerFade = Mathf.Pow(Mathf.SmoothStep(0f, 1f, v), 1.3f);

                // 外侧边缘再收一点，避免硬边
                float outerEdge = 1f - Mathf.SmoothStep(0f, 1f, (v - 0.9f) / 0.1f) * 0.85f;

                // 靠近外侧的亮带
                float core = 0.75f + 0.25f * Mathf.Exp(-Mathf.Pow((v - 0.72f) / 0.18f, 2f));

                float alpha = Mathf.Clamp01(tailFade * innerFade * outerEdge * core);

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    static Material CreateMaterial()
    {
        var shader = Shader.Find("Custom/SwordTrailRibbon");
        if (shader == null)
        {
            Debug.LogWarning("[RIBBON2] shader 未编译");
            return null;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "SwordTrailRibbon" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.SetTexture("_MainTex", texture);
            material.mainTexture = texture;
        }

        material.SetColor("_Color", new Color(0.55f, 0.8f, 1f, 1f));
        material.SetFloat("_Strength", 2.2f);

        EditorUtility.SetDirty(material);
        return material;
    }

    static void AssignToPrefab(Material material)
    {
        if (material == null || !File.Exists(PlayerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var ribbon = contents.GetComponentInChildren<SwordTrailRibbon>(true);
            if (ribbon == null)
            {
                Debug.LogWarning("[RIBBON2] prefab 里没找到 SwordTrailRibbon");
                return;
            }

            var so = new SerializedObject(ribbon);
            var matProp = so.FindProperty("material");
            if (matProp != null) matProp.objectReferenceValue = material;

            var colorProp = so.FindProperty("color");
            if (colorProp != null) colorProp.colorValue = new Color(0.55f, 0.8f, 1f, 1f);

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
