using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 批量放置神像锚点：生成一个 Anchors 根节点（挂 AnchorRoot 自动去重 id），
/// 下面按一行排开 N 个神像锚点（Statue 4 未解锁 / Statue 2 已解锁，放大 5 倍）。
///
/// 菜单：Tools/世界/批量放置神像锚点
/// </summary>
public static class AnchorBatchMenu
{
    const string LockedStatuePath = "Assets/AK Studio Art/Owl Statue/Prefabs/Owl Statue 4.prefab";
    const string UnlockedStatuePath = "Assets/AK Studio Art/Owl Statue/Prefabs/Owl Statue 2.prefab";
    const string RootName = "Anchors";
    const float StatueScale = 5f;
    const float Spacing = 20f;

    [MenuItem("Tools/世界/批量放置神像锚点", false, 101)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("批量锚点", "请先退出 Play 模式", "好");
            return;
        }

        var lockedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LockedStatuePath);
        var unlockedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UnlockedStatuePath);

        if (lockedPrefab == null || unlockedPrefab == null)
        {
            Debug.LogError("[ANCHOR] 找不到神像预制体，先确认素材还在");
            return;
        }

        // 根节点：AnchorRoot 负责运行时去重 id
        var root = GameObject.Find(RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "创建锚点根节点");
            root.transform.position = Vector3.zero;
        }

        if (root.GetComponent<AnchorRoot>() == null) root.AddComponent<AnchorRoot>();

        int index = 1;
        while (root.transform.Find($"Anchor_{index:00}") != null) index++;

        // 只加一个，重复点菜单会依次往后排
        var anchorGo = new GameObject($"Anchor_{index:00}");
        anchorGo.transform.SetParent(root.transform, false);
        anchorGo.transform.position = root.transform.position + new Vector3((index - 1) * Spacing, 0f, 0f);

        var collider = anchorGo.AddComponent<SphereCollider>();
        collider.isTrigger = true;
        collider.radius = 6f;
        collider.center = new Vector3(0f, 2f, 0f);

        var anchor = anchorGo.AddComponent<TeleportAnchor>();

        var so = new SerializedObject(anchor);
        so.FindProperty("anchorId").stringValue = $"anchor_{index:00}";
        so.FindProperty("displayName").stringValue = $"神像 {index:00}";
        so.ApplyModifiedPropertiesWithoutUndo();

        CreateStatue(lockedPrefab, anchorGo.transform, "LockedVisual", true);
        CreateStatue(unlockedPrefab, anchorGo.transform, "UnlockedVisual", false);

        foreach (var c in anchorGo.GetComponentsInChildren<Collider>(true))
        {
            if (c.gameObject != anchorGo) c.enabled = false;   // 神像自身碰撞体不挡路
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = anchorGo;

        Debug.Log($"[ANCHOR] 已放置 {anchorGo.name}（id=anchor_{index:00}）；再点一次菜单会继续往后排。");
    }

    static void CreateStatue(GameObject prefab, Transform parent, string holderName, bool active)
    {
        var holder = new GameObject(holderName);
        holder.transform.SetParent(parent, false);
        holder.SetActive(active);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one * StatueScale;
    }
}
