using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>UI 一键接入菜单：生成占位面板、放进场景、接好顶部工具栏。</summary>
public static class UISetupMenu
{
    [MenuItem("Tools/UI/完整接入（面板 + 工具栏）")]
    public static void RunAll()
    {
        // 记住当前打开的场景，执行完切回去，避免"点一下菜单场景就变了"
        string activePath = EditorSceneManager.GetActiveScene().path;

        // 0) 修交互：EventSystem / 光标 / 删旧 HUD
        UIFoundationSetup.Run();

        // 0.2) 清理重复 EventSystem
        EventSystemCleanup.Run();

        // 0.5) 修按钮点击（raycastTarget）
        UIRaycastFixup.Run();

        // 1) 占位面板
        if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/GachaPanel.prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/ShopPanel.prefab"))
        {
            CharacterPanelBuilder.BuildPlaceholdersOnly();
        }

        // 2) 放进场景 + 工具栏接线
        PanelSceneSetup.RunAllFromMenu();

        // 3) 整理 UI 根节点 + 激活 Player
        UISceneOrganization.Run();

        // 4) 单机开发引导
        DevBootstrapSetup.Run();

        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(activePath) && System.IO.File.Exists(activePath))
        {
            EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
        }

        Debug.Log("[UI] 全部接入完成，已切回原来的场景");
    }
}
