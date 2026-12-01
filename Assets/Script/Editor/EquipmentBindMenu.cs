using UnityEditor;
using UnityEngine;

/// <summary>
/// 给两个面板挂上「槽位同步」与「属性显示」：
///   CharacterPanel：EquipmentSlotsView + StatsLabel（Atk / Hp / Def 跟着装备变）
///   EquipmentPanel：EquipmentSlotsView（hujia_Image / shipinN_Image 跟着装备变）
///
/// 菜单：Tools/装备/挂载槽位同步与属性显示
/// </summary>
public static class EquipmentBindMenu
{
    const string CharacterPrefab = "Assets/UI/CharacterPanel.prefab";
    const string EquipmentPrefab = "Assets/UI/EquipmentPanel.prefab";
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    [MenuItem("Tools/装备/挂载槽位同步与属性显示", false, 81)]
    public static void Bind()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("装备", "请先退出 Play 模式", "好");
            return;
        }

        BindPrefab<CharacterPanel>(CharacterPrefab, true);
        BindPrefab<EquipmentPanel>(EquipmentPrefab, false);
        SetupPlayerLevel();

        AssetDatabase.SaveAssets();
        Debug.Log("[EQUIP] 已挂载槽位同步/属性显示组件，Player 已具备等级组件");
    }

    /// <summary>给 Player 加 PlayerLevel（每级 攻击+2 / 生命+10 / 防御+1）。</summary>
    static void SetupPlayerLevel()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        if (contents == null)
        {
            Debug.LogWarning($"[EQUIP] 打不开 {PlayerPrefab}");
            return;
        }

        try
        {
            var stats = contents.GetComponent<PlayerStats>();
            var level = contents.GetComponent<PlayerLevel>();
            if (level == null) level = contents.AddComponent<PlayerLevel>();

            var so = new SerializedObject(level);
            so.FindProperty("stats").objectReferenceValue = stats;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void BindPrefab<T>(string path, bool withStats) where T : Component
    {
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null)
        {
            Debug.LogWarning($"[EQUIP] 打不开 {path}");
            return;
        }

        try
        {
            if (contents.GetComponent<EquipmentSlotsView>() == null)
            {
                contents.AddComponent<EquipmentSlotsView>();
            }

            if (withStats && contents.GetComponent<StatsLabel>() == null)
            {
                contents.AddComponent<StatsLabel>();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
