using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键初始化：把之前几个工具串起来跑一遍，并放一个"神像传送锚点"。
///
/// 包含：
///   1. 立绘渲染台（CharacterPreview）
///   2. 立绘动画控制器（Intro → Idle）
///   3. 装备槽位同步 / 属性显示 / 等级组件
///   4. 背包与强化面板修复
///   5. 神像锚点（Owl Statue 4 = 未解锁，Owl Statue 2 = 已解锁，放大 5 倍）
///
/// 菜单：Tools/一键初始化（立绘/装备/背包/神像）
/// </summary>
public static class OneClickSetupMenu
{
    const string LockedStatuePath = "Assets/AK Studio Art/Owl Statue/Prefabs/Owl Statue 4.prefab";
    const string UnlockedStatuePath = "Assets/AK Studio Art/Owl Statue/Prefabs/Owl Statue 2.prefab";
    const string AnchorRootName = "Anchor_OwlStatue";
    const float StatueScale = 5f;

    [MenuItem("Tools/一键初始化（立绘/装备/背包/神像）", false, 5)]
    public static void RunAll()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("一键初始化", "请先退出 Play 模式", "好");
            return;
        }

        CharacterPreviewSetupMenu.Setup();
        CharacterPreviewAnimMenu.Build();
        EquipmentBindMenu.Bind();
        BagEnhanceFixMenu.Fix();

        BuildStatueAnchor();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log("[ONECLICK] 全部完成：立绘、装备显示、背包/强化面板、神像锚点。");
    }

    /// <summary>神像锚点：解锁前显示 Statue 4，解锁后显示 Statue 2，整体放大 5 倍。</summary>
    static void BuildStatueAnchor()
    {
        var lockedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LockedStatuePath);
        var unlockedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UnlockedStatuePath);

        if (lockedPrefab == null || unlockedPrefab == null)
        {
            Debug.LogError($"[ONECLICK] 找不到神像预制体：{LockedStatuePath} / {UnlockedStatuePath}");
            return;
        }

        var existing = GameObject.Find(AnchorRootName);
        if (existing != null) Object.DestroyImmediate(existing);

        var root = new GameObject(AnchorRootName);
        Undo.RegisterCreatedObjectUndo(root, "创建神像锚点");

        var collider = root.AddComponent<SphereCollider>();
        collider.isTrigger = true;
        collider.radius = 6f;
        collider.center = new Vector3(0f, 2f, 0f);

        var anchor = root.AddComponent<TeleportAnchor>();

        // 锁定表现：Statue 4
        var lockedVisual = new GameObject("LockedVisual");
        lockedVisual.transform.SetParent(root.transform, false);

        var lockedInstance = (GameObject)PrefabUtility.InstantiatePrefab(lockedPrefab, lockedVisual.transform);
        lockedInstance.transform.localPosition = Vector3.zero;
        lockedInstance.transform.localRotation = Quaternion.identity;
        lockedInstance.transform.localScale = Vector3.one * StatueScale;

        // 解锁表现：Statue 2
        var unlockedVisual = new GameObject("UnlockedVisual");
        unlockedVisual.transform.SetParent(root.transform, false);
        unlockedVisual.SetActive(false);

        var unlockedInstance = (GameObject)PrefabUtility.InstantiatePrefab(unlockedPrefab, unlockedVisual.transform);
        unlockedInstance.transform.localPosition = Vector3.zero;
        unlockedInstance.transform.localRotation = Quaternion.identity;
        unlockedInstance.transform.localScale = Vector3.one * StatueScale;

        // 神像的碰撞体别挡路
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.enabled = false;

        var so = new SerializedObject(anchor);
        so.FindProperty("anchorId").stringValue = "anchor_owl_statue";
        so.FindProperty("displayName").stringValue = "神像";
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = root;

        Debug.Log("[ONECLICK] 神像锚点已放好（Locked=Statue 4，Unlocked=Statue 2，缩放 5）。"
                  + "位置在原点，按需挪到场景里。");
    }
}
