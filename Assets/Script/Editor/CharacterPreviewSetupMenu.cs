using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成立绘渲染台，并把显示组件挂到两个面板上。
///
/// 菜单：Tools/UI/生成立绘渲染台
/// 之后 Play：角色/强化面板的 Illustration 区域会显示会转的角色模型。
/// </summary>
public static class CharacterPreviewSetupMenu
{
    const string RootName = "CharacterPreview";
    const string ModelPath = "Assets/Models/QianXiao/QianXiao.prefab";
    const string CharacterPrefab = "Assets/UI/CharacterPanel.prefab";
    const string EnhancePrefab = "Assets/UI/EnhancePanel.prefab";
    const string EquipmentPrefab = "Assets/UI/EquipmentPanel.prefab";

    [MenuItem("Tools/UI/生成立绘渲染台", false, 90)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("立绘", "请先退出 Play 模式", "好");
            return;
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogError($"[PREVIEW] 找不到模型：{ModelPath}");
            return;
        }

        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Debug.Log("[PREVIEW] 场景里已有渲染台，跳过创建");
        }
        else
        {
            var go = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(go, "生成立绘渲染台");

            var rig = go.AddComponent<CharacterPreviewRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        BindView(CharacterPrefab, true);
        BindView(EnhancePrefab, false);
        BindView(EquipmentPrefab, false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("[PREVIEW] 完成：场景里有 CharacterPreview 渲染台，角色/强化面板已挂显示组件。");
    }

    /// <summary>给面板挂显示组件。playIntro：角色面板播开场，强化面板直接待机。</summary>
    static void BindView(string prefabPath, bool playIntro)
    {
        var contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents == null)
        {
            Debug.LogWarning($"[PREVIEW] 打不开 {prefabPath}");
            return;
        }

        try
        {
            var view = contents.GetComponent<CharacterPreviewView>();
            if (view == null) view = contents.AddComponent<CharacterPreviewView>();

            // 每次都写一遍，保证角色/强化两种行为符合预期
            var so = new SerializedObject(view);
            var prop = so.FindProperty("playIntroOnOpen");
            if (prop != null) prop.boolValue = playIntro;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
