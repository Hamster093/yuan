using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 涓€娆℃€э細鐢熸垚鍒€韬嫋灏剧敤鐨勮创鍥句笌鏉愯川銆?/// 浜х墿锛歏FX/sword_trail.png銆乂FX/SwordTrailRibbon.mat
/// 鍒犻櫎 Assets/Animations/.katana_ribbon_done 鍙噸璺戙€?/// </summary>
[InitializeOnLoad]
public static class SwordTrailRibbonSetup
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string TexturePath = Folder + "/sword_trail.png";
    const string MaterialPath = Folder + "/SwordTrailRibbon.mat";
    const string Marker = "Assets/Animations/.katana_ribbon_done";

    static SwordTrailRibbonSetup()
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
        Debug.Log("[RIBBON] texture + material ready");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int width = 64;    // 鏃堕棿杞达細宸︽棫鍙虫柊
        const int height = 128;  // 鍒€韬細涓嬫牴涓婂皷

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int x = 0; x < width; x++)
        {
            float u = x / (float)(width - 1);
            float timeFade = Mathf.Pow(u, 0.6f);

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);

                // 涓ゅご娓愰殣锛氬垁鏍瑰拰鍒€灏栭兘鏀剁粏
                float bladeFade = Mathf.SmoothStep(0f, 1f, v / 0.22f) *
                                  (1f - Mathf.SmoothStep(0f, 1f, (v - 0.78f) / 0.22f));

                float alpha = Mathf.Clamp01(timeFade * bladeFade);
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

        var shader = Shader.Find("Custom/SwordTrailRibbon");
        if (shader == null)
        {
            Debug.LogWarning("[RIBBON] shader 鏈紪璇戯紝绋嶅悗閲嶈窇");
            return;
        }

        var material = new Material(shader) { name = "SwordTrailRibbon" };
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.SetTexture("_MainTex", texture);
            material.mainTexture = texture;
        }

        material.SetColor("_Color", new Color(1f, 1f, 1f, 1f));
        material.SetFloat("_Strength", 1.6f);

        AssetDatabase.CreateAsset(material, MaterialPath);
    }
}

// retry

