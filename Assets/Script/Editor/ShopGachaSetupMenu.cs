using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成寻访 / 商店两个面板（Canvas + 组件），放进场景并登记到 UIManager。
///
/// 菜单：Tools/UI/生成寻访与商店面板
/// 面板内容由脚本在运行时搭，预制体本身只负责 Canvas 与组件。
/// </summary>
public static class ShopGachaSetupMenu
{
    [MenuItem("Tools/UI/生成寻访与商店面板", false, 94)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("面板", "请先退出 Play 模式", "好");
            return;
        }

        CreatePanel<GachaPanel>("GachaPanel", "gacha");
        CreatePanel<ShopPanel>("ShopPanel", "shop");

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("[SHOP] 寻访/商店面板已生成并登记。用 UIManager.Open<GachaPanel>() / Open<ShopPanel>() 打开。");
    }

    static void CreatePanel<T>(string objectName, string panelId) where T : UIPanel
    {
        string path = $"Assets/UI/{objectName}.prefab";

        var go = new GameObject(objectName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = go.AddComponent<T>();

        var so = new SerializedObject(panel);
        so.FindProperty("panelId").stringValue = panelId;
        so.FindProperty("fullscreen").boolValue = true;
        so.FindProperty("startHidden").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);

        // 放进场景
        var uiRoot = Object.FindObjectOfType<UIRoot>(true);
        var parent = uiRoot != null ? uiRoot.transform : null;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.SetActive(!panel.StartHidden);

        RegisterToManager(prefab);
    }

    static void RegisterToManager(GameObject prefab)
    {
        var manager = Object.FindObjectOfType<UIManager>(true);
        if (manager == null) return;

        var component = prefab.GetComponent<UIPanel>();
        if (component == null) return;

        var so = new SerializedObject(manager);
        var list = so.FindProperty("panelPrefabs");

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == component) return;
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = component;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);
    }
}
