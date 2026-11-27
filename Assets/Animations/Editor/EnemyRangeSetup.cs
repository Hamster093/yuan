using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：收紧敌人攻击距离（1.5 米），避免远距离就开打。
/// 删除 Assets/Perfab/.enemy_range 可重跑。
/// </summary>
[InitializeOnLoad]
public static class EnemyRangeSetup
{
    const string EnemyPath = "Assets/Perfab/Enemy.prefab";
    const string Marker = "Assets/Perfab/.enemy_range";

    static EnemyRangeSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var contents = PrefabUtility.LoadPrefabContents(EnemyPath);
        try
        {
            var controller = contents.GetComponent<EnemyController>();
            if (controller != null)
            {
                var so = new SerializedObject(controller);
                so.FindProperty("attackRange").floatValue = 1.5f;
                so.FindProperty("combatInner").floatValue = 1f;
                so.FindProperty("combatOuter").floatValue = 2.6f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var attack = contents.GetComponent<EnemyAttack>();
            if (attack != null)
            {
                var so = new SerializedObject(attack);
                so.FindProperty("radius").floatValue = 1.5f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, EnemyPath);
            Debug.Log("[ENEMY-RANGE] 攻击距离与判定半径已收紧到 1.5 米");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
