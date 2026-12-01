using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 放一个测试用传送锚点（触发器 + 锁定/解锁两个子节点），你把自己的素材拖进去即可。
///
/// 菜单：Tools/世界/放置测试锚点
/// </summary>
public static class AnchorSetupMenu
{
    [MenuItem("Tools/世界/放置测试锚点", false, 100)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("锚点", "请先退出 Play 模式", "好");
            return;
        }

        int index = 1;
        while (GameObject.Find($"TeleportAnchor_{index:00}") != null) index++;

        var id = $"anchor_{index:00}";
        var root = new GameObject($"TeleportAnchor_{index:00}");
        Undo.RegisterCreatedObjectUndo(root, "放置传送锚点");

        root.transform.position = Vector3.zero;

        var collider = root.AddComponent<SphereCollider>();
        collider.isTrigger = true;
        collider.radius = 3f;

        var anchor = root.AddComponent<TeleportAnchor>();

        var locked = new GameObject("LockedVisual");
        locked.transform.SetParent(root.transform, false);

        var unlocked = new GameObject("UnlockedVisual");
        unlocked.transform.SetParent(root.transform, false);
        unlocked.SetActive(false);

        var so = new SerializedObject(anchor);
        so.FindProperty("anchorId").stringValue = id;
        so.FindProperty("displayName").stringValue = $"传送锚点 {index:00}";
        so.ApplyModifiedPropertiesWithoutUndo();

        // 用两个小方块做占位，方便看清位置
        CreateCube(locked.transform, new Color(0.5f, 0.5f, 0.55f));
        CreateCube(unlocked.transform, new Color(0.2f, 0.8f, 0.9f));

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log($"[ANCHOR] 已放置 {id}（触发器半径 3）。把你的模型拖进 LockedVisual / UnlockedVisual 即可。");
    }

    static void CreateCube(Transform parent, Color color)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Placeholder";
        cube.transform.SetParent(parent, false);
        cube.transform.localScale = new Vector3(0.6f, 2f, 0.6f);
        cube.transform.localPosition = new Vector3(0f, 1f, 0f);

        var collider = cube.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        var renderer = cube.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial.color = color;
    }
}
