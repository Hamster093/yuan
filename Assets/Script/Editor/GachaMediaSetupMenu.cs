using UnityEditor;
using UnityEngine;

/// <summary>
/// 修正抽卡素材的导入设置：两张立绘必须是 Sprite，否则运行时读不到、界面会是黑的。
///
/// 菜单：Tools/UI/修正抽卡素材导入设置
/// </summary>
public static class GachaMediaSetupMenu
{
    static readonly string[] Sprites =
    {
        "Assets/Resources/UI/Gacha/silhouette.png",
        "Assets/Resources/UI/Gacha/color.png",
    };

    [MenuItem("Tools/UI/修正抽卡素材导入设置", false, 97)]
    public static void Fix()
    {
        int fixedCount = 0;

        foreach (var path in Sprites)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;

            if (importer == null)
            {
                Debug.LogWarning($"[GACHA] 找不到素材：{path}");
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();

            fixedCount++;
            Debug.Log($"[GACHA] {path} 已设为 Sprite");
        }

        var video = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/Resources/Video/GachaIntro.mp4");

        if (video == null)
        {
            Debug.LogWarning("[GACHA] 找不到视频 Assets/Resources/Video/GachaIntro.mp4");
        }
        else
        {
            Debug.Log($"[GACHA] 视频就绪：{video.name}，时长 {video.length:0.0}s，{video.width}×{video.height}");
        }

        AssetDatabase.Refresh();
        Debug.Log($"[GACHA] 完成：修正 {fixedCount} 张立绘。");
    }
}
