using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 一次性：修复 UI 点击链路。
/// 1) 给 HUD 预制体加 EventSystem + CursorManager（没 EventSystem 时 UI 根本收不到点击）
/// 2) 删掉 Player 上旧的代码生成 HUD（会盖在新 HUD 前面）
/// 菜单：Tools/UI/修复交互与清理旧HUD
/// </summary>
public static class UIFoundationSetup
{
    const string HudPath = "Assets/UI/CombatHud.prefab";
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/UI/.ui_foundation";

    [MenuItem("Tools/UI/修复交互与清理旧HUD")]
    public static void Run()
    {
        SetupHud();
        RemoveOldHud();

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
        Debug.Log("[UI] 交互修复完成：EventSystem + CursorManager，旧 HUD 已删除");
    }

    [InitializeOnLoad]
    private static class Bootstrap
    {
        static Bootstrap()
        {
            if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
        }
    }

    static void SetupHud()
    {
        if (!File.Exists(HudPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            // EventSystem：UI 点击的前提
            if (contents.GetComponent<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem");
                eventSystem.transform.SetParent(contents.transform, false);
                eventSystem.AddComponent<EventSystem>();
                eventSystem.AddComponent<StandaloneInputModule>();
                Debug.Log("[UI] 已添加 EventSystem");
            }

            if (contents.GetComponent<CursorManager>() == null)
            {
                contents.AddComponent<CursorManager>();
                Debug.Log("[UI] 已添加 CursorManager（按住 Alt 释放光标）");
            }

            PrefabUtility.SaveAsPrefabAsset(contents, HudPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void RemoveOldHud()
    {
        if (!File.Exists(PlayerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var oldHud = contents.GetComponent<Hud>();
            if (oldHud != null)
            {
                Object.DestroyImmediate(oldHud, true);
                Debug.Log("[UI] 旧的代码生成 HUD 已从 Player 删除");
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
