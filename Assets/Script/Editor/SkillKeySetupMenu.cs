using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 Player 预制体上 PlayerCombat 的技能键改成 Q / E，
/// 让数字键 1~9 留给角色切换。
///
/// 菜单：Tools/角色/技能键改为 Q 与 E
/// </summary>
public static class SkillKeySetupMenu
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    [MenuItem("Tools/角色/技能键改为 Q 与 E", false, 145)]
    public static void Apply()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        if (contents == null)
        {
            Debug.LogError($"[KEYS] 打不开 {PlayerPrefab}");
            return;
        }

        try
        {
            var combat = contents.GetComponent<PlayerCombat>();

            if (combat == null)
            {
                Debug.LogError("[KEYS] Player 上没有 PlayerCombat");
                return;
            }

            var so = new SerializedObject(combat);
            so.FindProperty("skill1Key").intValue = (int)KeyCode.Q;
            so.FindProperty("skill2Key").intValue = (int)KeyCode.E;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);

            Debug.Log("[KEYS] 技能 1 = Q，技能 2 = E；数字键 1~9 留给角色切换。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
