using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 放置测试用的宝箱 / 采集物 / 机关（含触发器与占位方块）。
/// 之后把占位方块换成你的美术资源、在 Inspector 里配好物品即可。
///
/// 菜单：Tools/世界/放置测试交互物 → 宝箱 / 采集物 / 机关
/// </summary>
public static class WorldInteractableSetupMenu
{
    [MenuItem("Tools/世界/放置测试交互物/宝箱", false, 110)]
    public static void CreateChest() => Create("Chest", typeof(LootChest), "ClosedVisual", "OpenedVisual",
        new Color(0.85f, 0.65f, 0.2f));

    [MenuItem("Tools/世界/放置测试交互物/采集物", false, 111)]
    public static void CreateGather() => Create("GatherNode", typeof(GatherNode), "AvailableVisual", "GatheredVisual",
        new Color(0.35f, 0.75f, 0.4f));

    [MenuItem("Tools/世界/放置测试交互物/机关", false, 112)]
    public static void CreateMechanism() => Create("Mechanism", typeof(Mechanism), "IdleVisual", "ActivatedVisual",
        new Color(0.4f, 0.6f, 0.9f));

    static void Create(string baseName, System.Type componentType, string idleChild, string activeChild, Color color)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("交互物", "请先退出 Play 模式", "好");
            return;
        }

        int index = 1;
        while (GameObject.Find($"{baseName}_{index:00}") != null) index++;

        var root = new GameObject($"{baseName}_{index:00}");
        Undo.RegisterCreatedObjectUndo(root, "放置交互物");

        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(2.5f, 2.5f, 2.5f);
        box.center = new Vector3(0f, 1f, 0f);

        root.AddComponent(componentType);

        var idle = new GameObject(idleChild);
        idle.transform.SetParent(root.transform, false);

        var active = new GameObject(activeChild);
        active.transform.SetParent(root.transform, false);
        active.SetActive(false);

        AddPlaceholder(idle.transform, color);
        AddPlaceholder(active.transform, new Color(0.5f, 0.5f, 0.52f));

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log($"[WORLD] 已放置 {root.name}（{componentType.Name}）。把 {idleChild} / {activeChild} 里的占位方块换成你的素材。");
    }

    static void AddPlaceholder(Transform parent, Color color)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Placeholder";
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        cube.transform.localScale = new Vector3(1f, 1.2f, 1f);

        var collider = cube.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        var renderer = cube.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial.color = color;
    }
}
