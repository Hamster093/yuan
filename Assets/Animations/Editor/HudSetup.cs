using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：给 Player prefab 挂 HUD、关闭相机遮挡规避、配置技能命中。
/// 删除 Assets/Perfab/.hud_setup 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HudSetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.hud_setup";

    static HudSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            // 1) HUD
            if (contents.GetComponent<Hud>() == null) contents.AddComponent<Hud>();

            // 2) 关闭相机遮挡规避
            var camera = contents.GetComponentInChildren<PlayerCamera>(true);
            if (camera != null)
            {
                var so = new SerializedObject(camera);
                var prop = so.FindProperty("avoidWalls");
                if (prop != null) prop.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 3) 技能命中配置
            var melee = contents.GetComponent<MeleeAttack>();
            if (melee != null)
            {
                var so = new SerializedObject(melee);
                var array = so.FindProperty("skillHits");

                array.arraySize = 2;

                var s1 = array.GetArrayElementAtIndex(0);
                s1.FindPropertyRelative("skill").intValue = 1;
                s1.FindPropertyRelative("time").floatValue = 0.35f;
                s1.FindPropertyRelative("radius").floatValue = 2.6f;
                s1.FindPropertyRelative("angle").floatValue = 160f;
                s1.FindPropertyRelative("height").floatValue = 1f;
                s1.FindPropertyRelative("forwardOffset").floatValue = 0f;
                s1.FindPropertyRelative("damage").intValue = 15;

                var s2 = array.GetArrayElementAtIndex(1);
                s2.FindPropertyRelative("skill").intValue = 2;
                s2.FindPropertyRelative("time").floatValue = 0.4f;
                s2.FindPropertyRelative("radius").floatValue = 2.2f;
                s2.FindPropertyRelative("angle").floatValue = 90f;
                s2.FindPropertyRelative("height").floatValue = 1f;
                s2.FindPropertyRelative("forwardOffset").floatValue = 0.8f;
                s2.FindPropertyRelative("damage").intValue = 20;

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[HUD] HUD、相机遮挡开关、技能命中已配置");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
