using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：生成刀光用的柔和渐变贴图 + Additive 材质。
/// 产物：Assets/Animations/Katana/VFX/trail_gradient.png 与 TrailAdditive.mat
/// 删除 Assets/Animations/.katana_trail_asset_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class TrailAssetSetup
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string TexturePath = Folder + "/trail_gradient.png";
    const string MaterialPath = Folder + "/TrailAdditive.mat";
    const string Marker = "Assets/Animations/.katana_trail_asset_done";

    static TrailAssetSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        Directory.CreateDirectory(Folder);
        CreateTexture();
        CreateMaterial();

        AssetDatabase.SaveAssets();
        Debug.Log("[TRAIL] texture + material ready");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int width = 128;
        const int height = 16;

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int x = 0; x < width; x++)
        {
            float u = x / (float)(width - 1);

            // 沿长度方向：根部（0）实、尖端（1）渐隐
            float lengthFade = Mathf.Pow(1f - u, 0.6f);

            for (int y = 0; y < height; y++)
            {
                float v = Mathf.Abs(y / (float)(height - 1) * 2f - 1f);

                // 横向：中间亮、边缘柔和衰减
                float edgeFade = Mathf.Pow(1f - v, 1.6f);

                float alpha = Mathf.Clamp01(lengthFade * edgeFade);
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

    static void CreateMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (existing != null) return;

        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            Debug.LogWarning("[TRAIL] 没找到合适的 shader，材质未创建");
            return;
        }

        var material = new Material(shader) { name = "TrailAdditive" };
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.mainTexture = texture;
            material.SetTexture("_MainTex", texture);
        }

        material.SetColor("_TintColor", Color.white);
        AssetDatabase.CreateAsset(material, MaterialPath);
    }
}
