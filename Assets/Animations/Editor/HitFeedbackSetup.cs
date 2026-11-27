using System.IO;
using UnityEditor;
using UnityEngine;

// 相机震动 + 命中火花的一次性接线脚本。

/// <summary>
/// 一次性：给 Player 相机的 CameraShake 与 MeleeAttack 的命中火花接线。
/// 删除 Assets/Perfab/.hit_feedback 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HitFeedbackSetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string SparkPath = "Assets/Animations/Katana/VFX/HitBurst.prefab";
    const string Marker = "Assets/Perfab/.hit_feedback";

    static HitFeedbackSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var spark = AssetDatabase.LoadAssetAtPath<GameObject>(SparkPath);

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            // 1) 相机加震动组件
            var camera = contents.GetComponentInChildren<Camera>(true);
            if (camera != null && camera.GetComponent<CameraShake>() == null)
            {
                camera.gameObject.AddComponent<CameraShake>();
            }

            // 2) 近战攻击挂上火花
            var melee = contents.GetComponent<MeleeAttack>();
            if (melee != null && spark != null)
            {
                var so = new SerializedObject(melee);
                var prop = so.FindProperty("sparkPrefab");
                if (prop != null) prop.objectReferenceValue = spark;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[HITFX] 相机震动 + 命中火花已接线");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
