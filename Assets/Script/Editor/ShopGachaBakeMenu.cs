using UnityEditor;
using UnityEngine;

/// <summary>
/// 把寻访/商店面板的运行时布局烘进预制体，之后你在预制体里调布局和图片即可。
///
/// 菜单：Tools/UI/烘焙寻访与商店面板
/// 已经有 Background 的会跳过（避免覆盖你手改的布局）。
/// </summary>
public static class ShopGachaBakeMenu
{
    const string GachaPath = "Assets/UI/GachaPanel.prefab";
    const string ShopPath = "Assets/UI/ShopPanel.prefab";

    [MenuItem("Tools/UI/烘焙寻访与商店面板", false, 95)]
    public static void Bake()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("烘焙面板", "请先退出 Play 模式", "好");
            return;
        }

        BakeGacha();
        BakeShop();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[BAKE] 寻访/商店面板布局已烘进预制体，可以直接在预制体里调整。");
    }

    static void BakeGacha()
    {
        var contents = PrefabUtility.LoadPrefabContents(GachaPath);
        if (contents == null)
        {
            Debug.LogWarning($"[BAKE] 打不开 {GachaPath}");
            return;
        }

        try
        {
            if (FindDeep(contents.transform, "Background") != null)
            {
                Debug.Log("[BAKE] 寻访面板已有层级，跳过");
                return;
            }

            var panel = contents.GetComponent<GachaPanel>();
            if (panel == null)
            {
                Debug.LogWarning("[BAKE] 预制体上没有 GachaPanel 组件");
                return;
            }

            panel.BuildForEditor();
            PrefabUtility.SaveAsPrefabAsset(contents, GachaPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void BakeShop()
    {
        var contents = PrefabUtility.LoadPrefabContents(ShopPath);
        if (contents == null)
        {
            Debug.LogWarning($"[BAKE] 打不开 {ShopPath}");
            return;
        }

        try
        {
            if (FindDeep(contents.transform, "Background") != null)
            {
                Debug.Log("[BAKE] 商店面板已有层级，跳过");
                return;
            }

            var panel = contents.GetComponent<ShopPanel>();
            if (panel == null)
            {
                Debug.LogWarning("[BAKE] 预制体上没有 ShopPanel 组件");
                return;
            }

            panel.BuildForEditor();
            PrefabUtility.SaveAsPrefabAsset(contents, ShopPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static Transform FindDeep(Transform root, string nodeName)
    {
        if (root.name == nodeName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), nodeName);
            if (found != null) return found;
        }

        return null;
    }
}
