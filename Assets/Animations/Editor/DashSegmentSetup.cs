using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：给 Player prefab 的吸附表填入三段默认值（第三段按慢刀配置）。
/// 删除 Assets/Perfab/.dash_segments 可重跑。
/// </summary>
[InitializeOnLoad]
public static class DashSegmentSetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.dash_segments";

    static DashSegmentSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var combat = contents.GetComponent<PlayerCombat>();
            if (combat == null) return;

            var so = new SerializedObject(combat);
            var array = so.FindProperty("dashSegments");
            if (array == null) return;

            array.arraySize = 3;

            Write(array.GetArrayElementAtIndex(0), true, 0.10f, 2.0f, 16f, 0.30f);
            Write(array.GetArrayElementAtIndex(1), true, 0.10f, 2.0f, 16f, 0.30f);
            // 第三段：慢刀，早一点起冲、距离稍远、速度更慢、持续更久
            Write(array.GetArrayElementAtIndex(2), true, 0.20f, 2.2f, 8f, 0.55f);

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[DASH] 三段吸附配置已写入（第 3 段为慢刀）");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void Write(SerializedProperty element, bool enabled, float startProgress,
        float stopDistance, float speed, float maxDuration)
    {
        element.FindPropertyRelative("enabled").boolValue = enabled;
        element.FindPropertyRelative("startProgress").floatValue = startProgress;
        element.FindPropertyRelative("stopDistance").floatValue = stopDistance;
        element.FindPropertyRelative("speed").floatValue = speed;
        element.FindPropertyRelative("maxDuration").floatValue = maxDuration;
    }
}
