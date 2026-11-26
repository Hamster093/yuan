using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 涓€娆℃€э細鍦?Player.prefab 閲岃ˉ涓婃墖褰㈠垁鍏夌殑瀹屾暣鎺ョ嚎銆?/// 1. 寤哄瓙鐗╀綋 SlashArc锛圡eshFilter + MeshRenderer + SlashArc锛夛紝鏉愯川鐢?SlashArcEnergy
/// 2. 缁欐牴鐗╀綋琛?MeleeAttack锛屽苟鎶?SlashArc 寮曠敤杩炰笂
/// 鍒犻櫎 Assets/Perfab/.slasharc_boot_done 鍙噸璺戙€?/// </summary>
[InitializeOnLoad]
public static class SlashArcBootstrap
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string MaterialPath = "Assets/Animations/Katana/VFX/SlashArcEnergy.mat";
    const string Marker = "Assets/Perfab/.slasharc_boot_done";
    const string NodeName = "SlashArc";

    static SlashArcBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        if (!File.Exists(PlayerPath)) return;

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null) Debug.LogWarning("[SLASHARC-BOOT] 鎵句笉鍒版潗璐? " + MaterialPath);

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var root = contents.transform;

            // 之前跑过两次会留下重名子物体，这里去掉多余的
            var duplicates = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == NodeName) duplicates.Add(child);
            }
            for (int i = 1; i < duplicates.Count; i++)
            {
                Object.DestroyImmediate(duplicates[i].gameObject);
            }

            var node = root.Find(NodeName);
            if (node == null)
            {
                var go = new GameObject(NodeName);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                node = go.transform;
            }

            // RequireComponent 浼氳ˉ榻?MeshFilter / MeshRenderer
            if (node.GetComponent<SlashArc>() == null) node.gameObject.AddComponent<SlashArc>();

            var renderer = node.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                if (material != null) renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = true;
            }

            var combat = contents.GetComponent<MeleeAttack>();
            if (combat == null) combat = contents.AddComponent<MeleeAttack>();

            var so = new SerializedObject(combat);
            var arcProp = so.FindProperty("slashArc");
            if (arcProp != null && arcProp.objectReferenceValue == null)
            {
                arcProp.objectReferenceValue = node.GetComponent<SlashArc>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[SLASHARC-BOOT] done: " + NodeName + " + MeleeAttack");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
