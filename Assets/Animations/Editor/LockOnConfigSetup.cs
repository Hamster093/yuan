using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 Player prefab 上的吸附参数写成新默认值
/// （5 米搜索、360° 转身、每段都吸附到 2 米）。
/// 删除 Assets/Perfab/.lockon_config 可重跑。
/// </summary>
[InitializeOnLoad]
public static class LockOnConfigSetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.lockon_config";
    const string CombatType = "PlayerCombat";

    static LockOnConfigSetup()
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
            if (combat == null)
            {
                Debug.LogWarning("[LOCKON] Player 上没有 PlayerCombat");
                return;
            }

            var so = new SerializedObject(combat);

            Set(so, "autoTarget", true);
            Set(so, "targetSearchRadius", 5f);
            Set(so, "targetMaxAngle", 360f);
            Set(so, "softTrackUntil", 0.4f);
            Set(so, "softTrackSpeed", 240f);
            Set(so, "keepTargetBias", 0.5f);

            Set(so, "enableDashCompensation", true);
            Set(so, "dashStopDistance", 2f);
            Set(so, "dashStopAuto", false);
            Set(so, "dashSpeed", 16f);
            Set(so, "dashMaxDuration", 0.3f);

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[LOCKON] 吸附参数已更新：5m / 360° / 每段吸附到 2m");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void Set(SerializedObject so, string field, bool value)
    {
        var prop = so.FindProperty(field);
        if (prop != null) prop.boolValue = value;
    }

    static void Set(SerializedObject so, string field, float value)
    {
        var prop = so.FindProperty(field);
        if (prop != null) prop.floatValue = value;
    }
}
