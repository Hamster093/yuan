using UnityEditor;
using UnityEngine;

/// <summary>
/// 把寻访/商店面板的布局烘进预制体，并写入可序列化的字体资产
/// （运行时动态字体写不进预制体，会导致文字不可见）。
///
/// 菜单：
///   Tools/UI/烘焙寻访与商店面板        —— 已有层级就跳过
///   Tools/UI/重新烘焙寻访与商店面板    —— 清空层级后重新生成
/// </summary>
public static class ShopGachaBakeMenu
{
    const string GachaPath = "Assets/UI/GachaPanel.prefab";
    const string ShopPath = "Assets/UI/ShopPanel.prefab";
    const string FontPath = "Assets/UI/Fonts/SimHei.ttf";

    [MenuItem("Tools/UI/烘焙寻访与商店面板", false, 95)]
    public static void Bake()
    {
        BakeInternal(false);
    }

    [MenuItem("Tools/UI/重新烘焙寻访与商店面板", false, 96)]
    public static void Rebake()
    {
        BakeInternal(true);
    }

    static void BakeInternal(bool overwrite)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("烘焙面板", "请先退出 Play 模式", "好");
            return;
        }

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

        if (font == null) Debug.LogWarning($"[BAKE] 找不到字体 {FontPath}，文字可能仍然不可见");

        BakeOne<GachaPanel>(GachaPath, font, overwrite);
        BakeOne<ShopPanel>(ShopPath, font, overwrite);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[BAKE] 完成。预制体里已带占位文字/按钮，可直接调布局与图片。");
    }

    static void BakeOne<T>(string path, Font font, bool overwrite) where T : Component
    {
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null)
        {
            Debug.LogWarning($"[BAKE] 打不开 {path}");
            return;
        }

        try
        {
            var panel = contents.GetComponent<T>();
            if (panel == null)
            {
                Debug.LogWarning($"[BAKE] {path} 上没有 {typeof(T).Name}");
                return;
            }

            // 先写好字体字段，BuildForEditor 才会用它
            var so = new SerializedObject(panel);
            var fontProperty = so.FindProperty("font");
            if (fontProperty != null && font != null) fontProperty.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();

            bool hasBackground = FindDeep(contents.transform, "Background") != null;

            if (hasBackground && !overwrite)
            {
                Debug.Log($"[BAKE] {path} 已有层级，跳过（要重做请用「重新烘焙」）");
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                return;
            }

            if (overwrite)
            {
                // 清空旧层级（保留根上的组件）
                for (int i = contents.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);
                }
            }

            var method = panel.GetType().GetMethod("BuildForEditor");
            if (method == null)
            {
                Debug.LogWarning($"[BAKE] {typeof(T).Name} 没有 BuildForEditor");
                return;
            }

            method.Invoke(panel, null);

            PrefabUtility.SaveAsPrefabAsset(contents, path);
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
