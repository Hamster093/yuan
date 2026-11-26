using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：配置攻击片段的根运动导入设置。
/// - Root Transform Position (XZ)：不烘焙 → 位移作为根运动输出（否则 deltaPosition 恒为 0）
/// - Root Transform Position (Y)：烘焙 → 高度由代码控制
/// - Root Transform Rotation：烘焙 → 朝向由代码控制，避免每段各转各的
/// 删除 Assets/Animations/.katana_rootmotion_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class RootMotionImportSetup
{
    const string Root = "Assets/Animations/Katana";
    const string Marker = "Assets/Animations/.katana_rootmotion_done";

    static RootMotionImportSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        int total = 0;
        int changed = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
            if (importer.animationType != ModelImporterAnimationType.Human) continue;

            total++;

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) continue;

            bool dirty = false;
            foreach (var clip in clips)
            {
                // XZ 位移必须“不烘焙”，否则会并进骨骼，根运动输出为 0
                if (clip.lockRootPositionXZ) { clip.lockRootPositionXZ = false; dirty = true; }

                if (!clip.lockRootHeightY) { clip.lockRootHeightY = true; dirty = true; }
                if (!clip.lockRootRotation) { clip.lockRootRotation = true; dirty = true; }

                if (clip.keepOriginalPositionXZ) { clip.keepOriginalPositionXZ = false; dirty = true; }
                if (clip.keepOriginalPositionY) { clip.keepOriginalPositionY = false; dirty = true; }
                if (clip.keepOriginalOrientation) { clip.keepOriginalOrientation = false; dirty = true; }
            }

            if (!dirty) continue;

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            changed++;
        }

        Debug.Log($"[ROOTMOTION] models={total} changed={changed}");
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
