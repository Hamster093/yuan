using System.IO;
using UnityEditor;
using UnityEngine;

// 受击盒与 HitBox 层的一次性配置脚本。

/// <summary>
/// 一次性：新建 HitBox 层，给 Player / Enemy 各加一个胶囊受击盒，
/// 并把 MeleeAttack / EnemyAttack 的检测层改成只查 HitBox。
/// 删除 Assets/Perfab/.hitbox_layer 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HitBoxLayerSetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string EnemyPath = "Assets/Perfab/Enemy.prefab";
    const string Marker = "Assets/Perfab/.hitbox_layer";
    const string LayerName = "HitBox";

    static HitBoxLayerSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        int layer = EnsureLayer(LayerName);
        if (layer < 0)
        {
            Debug.LogError("[HITBOX] 没有可用的空层，请先手动删一个用户层");
            return;
        }

        SetupPlayer(layer);
        SetupEnemy(layer);

        AssetDatabase.SaveAssets();
        Debug.Log($"[HITBOX] 层 {LayerName}={layer}，受击盒与检测层已配置");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static int EnsureLayer(string name)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return -1;

        var tagManager = new SerializedObject(assets[0]);
        var layers = tagManager.FindProperty("layers");

        // 已存在就直接用
        for (int i = 8; i < layers.arraySize; i++)
        {
            var element = layers.GetArrayElementAtIndex(i);
            if (element.stringValue == name) return i;
        }

        // 找一个空位
        for (int i = 8; i < layers.arraySize; i++)
        {
            var element = layers.GetArrayElementAtIndex(i);
            if (!string.IsNullOrEmpty(element.stringValue)) continue;

            element.stringValue = name;
            tagManager.ApplyModifiedProperties();
            return i;
        }

        return -1;
    }

    static void SetupPlayer(int layer)
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var hurtBox = EnsureHurtBox(contents.transform, layer, new Vector3(0f, 0.85f, 0f), 0.32f, 1.6f);

            var melee = contents.GetComponent<MeleeAttack>();
            if (melee != null)
            {
                var so = new SerializedObject(melee);
                var mask = so.FindProperty("targetMask");
                if (mask != null) mask.intValue = 1 << layer;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log($"[HITBOX] Player 受击盒 {hurtBox.name}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void SetupEnemy(int layer)
    {
        var contents = PrefabUtility.LoadPrefabContents(EnemyPath);
        try
        {
            var hurtBox = EnsureHurtBox(contents.transform, layer, new Vector3(0f, 0.9f, 0f), 0.4f, 1.7f);

            var attack = contents.GetComponent<EnemyAttack>();
            if (attack != null)
            {
                var so = new SerializedObject(attack);
                var mask = so.FindProperty("targetMask");
                if (mask != null) mask.intValue = 1 << layer;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, EnemyPath);
            Debug.Log($"[HITBOX] Enemy 受击盒 {hurtBox.name}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static GameObject EnsureHurtBox(Transform root, int layer, Vector3 center, float radius, float height)
    {
        var existing = root.Find("HurtBox");
        GameObject go;

        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject("HurtBox");
            go.transform.SetParent(root, false);
        }

        go.layer = layer;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var capsule = go.GetComponent<CapsuleCollider>();
        if (capsule == null) capsule = go.AddComponent<CapsuleCollider>();

        capsule.isTrigger = true;
        capsule.center = center;
        capsule.radius = radius;
        capsule.height = height;
        capsule.direction = 1;

        return go;
    }
}
