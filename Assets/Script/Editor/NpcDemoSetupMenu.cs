using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键生成演示用村长/农民 NPC（胶囊占位，可自己换模型）。
/// 菜单：Tools/任务/生成村长和农民
/// </summary>
public static class NpcDemoSetupMenu
{
    [MenuItem("Tools/任务/生成村长和农民", false, 122)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("NPC", "请先退出 Play 模式", "好");
            return;
        }

        var player = Object.FindObjectOfType<Player>(true);
        Vector3 basePosition = player != null ? player.transform.position : Vector3.zero;

        var farm = Object.FindObjectOfType<FarmPlot>(true);
        Vector3 farmerPosition = farm != null
            ? farm.transform.position + new Vector3(2.5f, 0f, 0f)
            : basePosition + new Vector3(-3f, 0f, 3f);

        var chief = FindOrCreate("NPC_npc_chief", "npc_chief", "村长", basePosition + new Vector3(3f, 0f, 3f));
        var farmer = FindOrCreate("NPC_npc_farmer", "npc_farmer", "农民", farmerPosition);

        if (chief != null) Selection.activeGameObject = chief;
        else if (farmer != null) Selection.activeGameObject = farmer;

        Debug.Log("[NPC] 已生成演示 NPC：NPC_npc_chief / NPC_npc_farmer（胶囊占位，可自行换模型）");
    }

    private static GameObject FindOrCreate(string objectName, string npcId, string speaker, Vector3 position)
    {
        var existing = GameObject.Find(objectName);
        if (existing != null) return existing;

        var root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        root.name = objectName;
        root.transform.position = position;

        var collider = root.GetComponent<CapsuleCollider>();
        if (collider != null) collider.isTrigger = true;

        var renderer = root.GetComponent<Renderer>();
        if (renderer != null && renderer.sharedMaterial != null)
        {
            renderer.sharedMaterial.color = npcId == "npc_chief"
                ? new Color(0.75f, 0.55f, 0.25f)
                : new Color(0.35f, 0.65f, 0.4f);
        }

        var npc = root.AddComponent<NpcInteractable>();

        var so = new SerializedObject(npc);
        so.FindProperty("npcId").stringValue = npcId;
        so.FindProperty("speakerName").stringValue = speaker;

        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(root, "Create Demo NPC");
        return root;
    }
}
