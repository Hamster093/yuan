using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：创建默认的攻击位移配置并挂到 Player.prefab 的 PlayerCombat 上。
/// 删除 Assets/Animations/.katana_combat_boot 可重跑。
/// </summary>
[InitializeOnLoad]
public static class CombatBootstrap
{
    const string AssetPath = "Assets/Animations/Katana/AttackMotion.asset";
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Animations/.katana_combat_boot";

    static CombatBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var profile = AssetDatabase.LoadAssetAtPath<AttackMotionProfile>(AssetPath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<AttackMotionProfile>();
            profile.EnsureSize(5);
            AssetDatabase.CreateAsset(profile, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[COMBAT] created " + AssetPath);
        }

        if (File.Exists(PlayerPath))
        {
            var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var combat = contents.GetComponent<PlayerCombat>();
                if (combat != null)
                {
                    var so = new SerializedObject(combat);
                    var prop = so.FindProperty("motionProfile");
                    if (prop != null && prop.objectReferenceValue == null)
                    {
                        prop.objectReferenceValue = profile;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
                        Debug.Log("[COMBAT] assigned to PlayerCombat");
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
