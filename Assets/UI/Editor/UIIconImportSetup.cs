using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 Assets/UI/Round 下的圆形图标设为 Sprite（UI 用）。
/// 删除 Assets/UI/.ui_icons 可重跑。
/// </summary>
[InitializeOnLoad]
public static class UIIconImportSetup
{
    const string Folder = "Assets/UI/Round";
    const string Marker = "Assets/UI/.ui_icons";

    static UIIconImportSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        if (!Directory.Exists(Folder))
        {
            Debug.LogWarning("[UI] 找不到 " + Folder);
            return;
        }

        int count = 0;

        foreach (var path in Directory.GetFiles(Folder, "*.png"))
        {
            var assetPath = path.Replace('\\', '/');
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer)) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            count++;
        }

        Debug.Log($"[UI] {count} 个圆形图标已设为 Sprite");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
