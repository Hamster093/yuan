using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：给 CombatHud 预制体接上战斗显隐组件，并放一个 UIManager。
/// 删除 Assets/UI/.hud_wiring 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HudWiringSetup
{
    const string PrefabPath = "Assets/UI/CombatHud.prefab";
    const string Marker = "Assets/UI/.hud_wiring";

    static readonly string[] CombatOnly = { "BossBar", "SquadBar", "PlayerStatus", "SkillBar" };

    static HudWiringSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        if (!File.Exists(PrefabPath))
        {
            Debug.LogWarning("[HUD] 还没有 CombatHud 预制体，跳过接线");
            return;
        }

        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            // 1) 战斗显隐
            var visibility = contents.GetComponent<CombatHudVisibility>();
            if (visibility == null) visibility = contents.AddComponent<CombatHudVisibility>();

            var so = new SerializedObject(visibility);
            var array = so.FindProperty("combatOnly");
            array.arraySize = CombatOnly.Length;

            for (int i = 0; i < CombatOnly.Length; i++)
            {
                var child = contents.transform.Find(CombatOnly[i]);

                if (child == null)
                {
                    Debug.LogWarning($"[HUD] 没找到 {CombatOnly[i]}，显隐列表留空");
                }

                array.GetArrayElementAtIndex(i).objectReferenceValue = child != null ? child.gameObject : null;
            }

            so.FindProperty("fadeDuration").floatValue = 0.15f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 2) UIManager
            if (contents.GetComponent<UIManager>() == null &&
                contents.GetComponentInChildren<UIManager>(true) == null)
            {
                var managerGo = new GameObject("UIManager");
                managerGo.transform.SetParent(contents.transform, false);
                managerGo.AddComponent<UIManager>();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            Debug.Log("[HUD] 战斗显隐 + UIManager 已接线");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
