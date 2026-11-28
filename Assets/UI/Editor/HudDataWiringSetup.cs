using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：给 CombatHud 预制体挂上数据绑定组件，
/// 并把 HUD 放进 BossArena（方便直接在该场景 Play 测试）。
/// 删除 Assets/UI/.hud_data 可重跑。
/// 注：原来第 2 步「关掉 Player 上旧的代码生成 Hud」已随 Hud.cs 一起删除。
/// </summary>
[InitializeOnLoad]
public static class HudDataWiringSetup
{
    const string HudPrefab = "Assets/UI/CombatHud.prefab";
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";
    const string ArenaScene = "Assets/Scenes/BossArena.unity";
    const string Marker = "Assets/UI/.hud_data";

    static HudDataWiringSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        // 1) HUD 预制体加绑定组件
        if (File.Exists(HudPrefab))
        {
            var contents = PrefabUtility.LoadPrefabContents(HudPrefab);
            try
            {
                if (contents.GetComponent<CombatHudBinder>() == null)
                {
                    contents.AddComponent<CombatHudBinder>();
                }

                PrefabUtility.SaveAsPrefabAsset(contents, HudPrefab);
                Debug.Log("[HUD] 数据绑定组件已挂到 CombatHud");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        EnsureArenaHud();

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    /// <summary>BossArena 里也放一份 HUD，方便直接在该场景 Play 调试。</summary>
    static void EnsureArenaHud()
    {
        if (!File.Exists(ArenaScene) || !File.Exists(HudPrefab)) return;

        var scene = EditorSceneManager.OpenScene(ArenaScene, OpenSceneMode.Single);

        if (Object.FindObjectOfType<CombatHud>() != null)
        {
            Debug.Log("[HUD] BossArena 里已经有 HUD，跳过");
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);
        if (prefab == null) return;

        PrefabUtility.InstantiatePrefab(prefab);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[HUD] 已把 HUD 放进 BossArena");
    }
}
