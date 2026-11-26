using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：按片段用途批量勾选 Loop Time。
/// 循环类（Idle / Walk / Jogging / Run / Jump_Loop）为 true，其余一次性动作为 false。
/// 删除 Assets/Animations/.katana_loop_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class ClipLoopSetup
{
    const string Root = "Assets/Animations/Katana";
    const string Marker = "Assets/Animations/.katana_loop_done";

    static ClipLoopSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        int looped = 0;
        int once = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;

            bool shouldLoop = ShouldLoop(Path.GetFileNameWithoutExtension(path));

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips == null || clips.Length == 0) continue;

            bool dirty = false;
            foreach (var clip in clips)
            {
                if (clip.loopTime == shouldLoop) continue;

                clip.loopTime = shouldLoop;
                dirty = true;
            }

            if (!dirty) continue;

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            if (shouldLoop) looped++;
            else once++;
        }

        Debug.Log($"[LOOP] looped={looped} once={once}");
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static bool ShouldLoop(string clipName)
    {
        if (clipName.IndexOf("Jump_Loop", StringComparison.OrdinalIgnoreCase) >= 0) return true;

        string[] looping = { "Idle", "Walk", "Jogging", "Run_" };
        foreach (string key in looping)
        {
            if (clipName.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        return false;
    }
}
