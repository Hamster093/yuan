using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性处理：把两个鸣潮模型改成 Humanoid，并按 MI_ 材质名自动配对 T_ 贴图、生成可用预制体。
/// 删除 Assets/Models/.setup_done 可以重跑。
/// </summary>
[InitializeOnLoad]
public static class ModelSetup
{
    const string Marker = "Assets/Models/.setup_done";

    static ModelSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        try
        {
            Setup("Assets/Models/QianXiao/QianXiao.fbx", "Assets/Models/QianXiao", "QianXiao");
            Setup("Assets/Models/ChangLi/ChangLi.fbx", "Assets/Models/ChangLi", "ChangLi");
        }
        catch (Exception e)
        {
            Debug.LogError("[MODELSETUP] failed: " + e);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
        AssetDatabase.SaveAssets();
    }

    static void Setup(string fbxPath, string folder, string tag)
    {
        SetHumanoid(fbxPath);

        var textures = IndexTextures(folder + "/Textures");
        var materials = new Dictionary<string, Material>();

        var root = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (root == null)
        {
            Debug.Log("[MODELSETUP] " + tag + " missing model");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(root);
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                string key = slots[i].name;
                if (!materials.TryGetValue(key, out var mat))
                {
                    mat = BuildMaterial(key, folder, textures);
                    materials[key] = mat;
                }
                slots[i] = mat;
            }
            renderer.sharedMaterials = slots;
        }

        PrefabUtility.SaveAsPrefabAsset(instance, folder + "/" + tag + ".prefab", out bool ok);
        UnityEngine.Object.DestroyImmediate(instance);

        Debug.Log("[MODELSETUP] " + tag + " materials=" + materials.Count + " prefab=" + ok +
                  " | " + string.Join(", ", materials.Keys));
    }

    static void SetHumanoid(string fbxPath)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.autoGenerateAvatarMappingIfUnspecified = true;
        importer.SaveAndReimport();
        AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
    }

    static Dictionary<string, string> IndexTextures(string dir)
    {
        var map = new Dictionary<string, string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (!map.ContainsKey(name)) map[name] = path;

            if (name.EndsWith("_N", StringComparison.OrdinalIgnoreCase))
            {
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }
        return map;
    }

    static Material BuildMaterial(string sourceName, string folder, Dictionary<string, string> textures)
    {
        // MI_R2T1QianXiaMd10011Up  ->  T_R2T1QianXiaMd10011Up_D
        string stem = sourceName.StartsWith("MI_") ? "T_" + sourceName.Substring(3) : sourceName;
        var mat = new Material(Shader.Find("Standard")) { name = sourceName };

        if (textures.TryGetValue(stem + "_D", out string diffuse))
        {
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse);
        }
        if (textures.TryGetValue(stem + "_N", out string normal))
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            mat.EnableKeyword("_NORMALMAP");
        }

        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", 0.08f);
        mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);

        string lower = sourceName.ToLowerInvariant();
        if (lower.Contains("alpha"))
        {
            SetFade(mat);
        }
        else if (lower.Contains("hair") || lower.Contains("bangs") || lower.Contains("eye"))
        {
            SetCutout(mat);
        }

        string matPath = folder + "/Materials/" + sourceName + ".mat";
        Directory.CreateDirectory(Path.GetDirectoryName(matPath));
        var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (existing != null)
        {
            existing.shader = mat.shader;
            existing.CopyPropertiesFromMaterial(mat);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mat);
            return existing;
        }

        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    static void SetCutout(Material m)
    {
        m.SetFloat("_Mode", 1f);
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        m.SetInt("_ZWrite", 1);
        m.DisableKeyword("_ALPHABLEND_ON");
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cutoff", 0.35f);
        m.renderQueue = 2450;
    }

    static void SetFade(Material m)
    {
        m.SetFloat("_Mode", 2f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.renderQueue = 3000;
    }
}
