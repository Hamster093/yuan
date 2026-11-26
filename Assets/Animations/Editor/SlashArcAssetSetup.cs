using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：生成扇形刀光用的贴图与材质。
/// 产物：Assets/Animations/Katana/VFX/arc_vfx.png 与 SlashArc.mat
/// 删除 Assets/Animations/.katana_arc_asset_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class SlashArcAssetSetup
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string TexturePath = Folder + "/arc_vfx.png";
    const string MaterialPath = Folder + "/SlashArc.mat";
    const string Marker = "Assets/Animations/.katana_arc_asset_done";

    static SlashArcAssetSetup()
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
        Debug.Log("[SLASHARC] texture + material ready");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int width = 128;   // 横轴：扇形张角方向
        const int height = 64;   // 纵轴：从内径到外径

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int x = 0; x < width; x++)
        {
            float u = x / (float)(width - 1);
            // 两端渐隐，中间最亮
            float acrossAngle = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.9f);

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);

                // 内缘快速起亮、外缘柔和收尾
                float inner = Mathf.SmoothStep(0f, 1f, v / 0.18f);
                float outer = 1f - Mathf.SmoothStep(0f, 1f, (v - 0.7f) / 0.3f);

                float alpha = Mathf.Clamp01(acrossAngle * inner * outer);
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
        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;

        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            Debug.LogWarning("[SLASHARC] 没找到合适的 shader");
            return;
        }

        var material = new Material(shader) { name = "SlashArc" };
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.mainTexture = texture;
            material.SetTexture("_MainTex", texture);
        }

        material.SetColor("_TintColor", new Color(0.75f, 0.9f, 1f, 1f));
        AssetDatabase.CreateAsset(material, MaterialPath);
    }
}
