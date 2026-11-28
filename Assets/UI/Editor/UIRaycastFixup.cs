using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一次性：修复 UI 按钮点击。
/// 构建时所有图片都设成了 raycastTarget = false，导致按钮收不到点击事件。
/// 菜单：Tools/UI/修复按钮点击
/// </summary>
public static class UIRaycastFixup
{
    const string Marker = "Assets/UI/.ui_raycast";

    static readonly string[] Prefabs =
    {
        "Assets/UI/CombatHud.prefab",
        "Assets/UI/CharacterPanel.prefab",
        "Assets/UI/EquipmentPanel.prefab",
        "Assets/UI/GachaPanel.prefab",
        "Assets/UI/ShopPanel.prefab",
    };

    [InitializeOnLoad]
    private static class Bootstrap
    {
        static Bootstrap()
        {
            if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
        }
    }

    [MenuItem("Tools/UI/修复按钮点击")]
    public static void Run()
    {
        int fixedCount = 0;

        foreach (var path in Prefabs)
        {
            if (!File.Exists(path)) continue;

            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // 所有按钮的 targetGraphic 必须参与射线检测
                foreach (var button in contents.GetComponentsInChildren<Button>(true))
                {
                    if (button.targetGraphic == null) continue;
                    if (button.targetGraphic.raycastTarget) continue;

                    button.targetGraphic.raycastTarget = true;
                    fixedCount++;
                }

                // 确保 Canvas 上有 GraphicRaycaster
                foreach (var canvas in contents.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.GetComponent<GraphicRaycaster>() == null)
                    {
                        canvas.gameObject.AddComponent<GraphicRaycaster>();
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        Debug.Log($"[UI] 按钮点击修复完成，共修改 {fixedCount} 个图片的 raycastTarget");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
