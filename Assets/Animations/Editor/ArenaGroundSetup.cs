using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：生成 1 米棋盘格地面材质，并套到 BossArena 场景的地面上。
/// 删除 Assets/Animations/.arena_ground 可重跑。
/// </summary>
[InitializeOnLoad]
public static class ArenaGroundSetup
{
    const string Folder = "Assets/Art";
    const string TexturePath = Folder + "/ground_checker.png";
    const string MaterialPath = Folder + "/GroundChecker.mat";
    const string ScenePath = "Assets/Scenes/BossArena.unity";
    const string Marker = "Assets/Animations/.arena_ground";

    static ArenaGroundSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Art");

        CreateTexture();
        var material = CreateMaterial();
        ApplyToScene(material);

        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA] 棋盘格地面就绪");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int size = 128;   // 2x2 棋盘，每格 64px
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        Color light = new Color(0.62f, 0.63f, 0.66f);
        Color dark = new Color(0.42f, 0.43f, 0.46f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool even = ((x / (size / 2)) + (y / (size / 2))) % 2 == 0;
                tex.SetPixel(x, y, even ? light : dark);
            }
        }

        tex.Apply();
        File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
        {
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    static Material CreateMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = "GroundChecker" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.mainTexture = texture;
            material.SetTexture("_MainTex", texture);
            // 2x2 棋盘 + tiling 50 → 每格 1 米
            material.mainTextureScale = new Vector2(50f, 50f);
        }

        material.SetFloat("_Glossiness", 0.1f);
        material.SetColor("_Color", Color.white);

        EditorUtility.SetDirty(material);
        return material;
    }

    static void ApplyToScene(Material material)
    {
        if (material == null || !File.Exists(ScenePath)) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        bool changed = false;

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Ground") continue;

            var renderer = root.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                changed = true;
            }
        }

        if (changed) EditorSceneManager.SaveScene(scene);
    }
}
