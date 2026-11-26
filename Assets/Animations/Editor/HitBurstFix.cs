using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 HitBurst 预制体上的 VfxFade 生命周期从测试值恢复成 0.22，
/// 并确认 playOnAwake 处于开启状态。
/// 删除 Assets/Animations/.katana_hitburst_fix 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HitBurstFix
{
    const string PrefabPath = "Assets/Animations/Katana/VFX/HitBurst.prefab";
    const string Marker = "Assets/Animations/.katana_hitburst_fix";

    static HitBurstFix()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var fade = contents.GetComponent<VfxFade>();
            if (fade == null)
            {
                Debug.LogWarning("[HITFIX] HitBurst 上没有 VfxFade");
                return;
            }

            var so = new SerializedObject(fade);
            so.FindProperty("lifetime").floatValue = 0.22f;
            so.FindProperty("playOnAwake").boolValue = true;
            so.FindProperty("hideOnFinish").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            Debug.Log("[HITFIX] HitBurst lifetime = 0.22, playOnAwake = true");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
