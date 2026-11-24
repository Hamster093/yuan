using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShenheImport
{
    [Serializable]
    public class SlotInfo
    {
        public int slot;
        public string material;
        public string texture;
        public string blend;
    }

    [Serializable]
    public class SlotTable
    {
        public string model;
        public List<SlotInfo> slots;
    }

    /// <summary>
    /// One-shot importer helper: after Shenhe.fbx lands in the project it builds
    /// Unity materials from materials.json and saves a ready-to-use prefab.
    /// Runs once; delete Assets/Shenhe/.setup_done to run it again.
    /// </summary>
    [InitializeOnLoad]
    public static class ShenheAutoSetup
    {
        const string Root = "Assets/Shenhe";
        const string FbxPath = Root + "/Shenhe.fbx";
        const string JsonPath = Root + "/materials.json";
        const string MarkerPath = Root + "/.setup_done";
        const string MatDir = Root + "/Materials";
        const string PrefabPath = Root + "/Shenhe.prefab";
        const string TexDir = Root + "/Textures";
        const string AttemptKey = "ShenheAutoSetup.attempts";

        static ShenheAutoSetup()
        {
            if (!File.Exists(MarkerPath))
            {
                EditorApplication.delayCall += Run;
            }
        }

        static void Run()
        {
            if (File.Exists(MarkerPath)) return;
            if (!File.Exists(FbxPath) || !File.Exists(JsonPath))
            {
                var tries = SessionState.GetInt(AttemptKey, 0);
                if (tries < 30)
                {
                    SessionState.SetInt(AttemptKey, tries + 1);
                    EditorApplication.delayCall += Run;
                }
                return;
            }

            try
            {
                Build();
            }
            catch (Exception e)
            {
                Debug.LogError("[Shenhe] setup failed: " + e);
            }
        }

        static void Build()
        {
            var table = JsonUtility.FromJson<SlotTable>(File.ReadAllText(JsonPath));
            if (table == null || table.slots == null || table.slots.Count == 0)
            {
                Debug.LogError("[Shenhe] materials.json unreadable");
                return;
            }

            EnsureFolder("Assets/Shenhe", "Materials");
            ConfigureTextures();

            var materials = new List<Material>();
            foreach (var info in table.slots)
            {
                materials.Add(CreateMaterial(info));
            }

            AssetDatabase.SaveAssets();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (model == null)
            {
                Debug.LogError("[Shenhe] cannot load " + FbxPath);
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            int assigned = 0;
            foreach (var r in renderers)
            {
                if (r is SkinnedMeshRenderer || r is MeshRenderer)
                {
                    r.sharedMaterials = materials.ToArray();
                    assigned++;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath, out bool ok);
            UnityEngine.Object.DestroyImmediate(instance);

            File.WriteAllText(MarkerPath, "done " + DateTime.Now.ToString("u"));
            AssetDatabase.ImportAsset(MarkerPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Shenhe] setup complete. renderers=" + assigned +
                      " materials=" + materials.Count +
                      " prefabSaved=" + ok + " -> " + PrefabPath);
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (ti.mipmapEnabled != true) { ti.mipmapEnabled = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        static Material CreateMaterial(SlotInfo info)
        {
            string safeName = string.IsNullOrEmpty(info.material) ? ("slot" + info.slot) : info.material;
            string path = MatDir + "/" + safeName + ".mat";

            var tex = LoadTexture(info.texture);
            var shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = safeName };

            if (tex != null)
            {
                mat.SetTexture("_MainTex", tex);
                mat.mainTexture = tex;
            }

            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.05f);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetColor("_Color", Color.white);

            // MMD toon maps are not exported through FBX; keep the diffuse only so
            // the shading stays flat instead of picking up specular hotspots.
            mat.SetColor("_SpecColor", new Color(0.08f, 0.08f, 0.08f, 1f));

            string blend = (info.blend ?? "OPAQUE").ToUpperInvariant();
            if (blend == "BLEND")
            {
                SetFade(mat);
            }
            else if (blend == "HASHED" || blend == "CLIP")
            {
                SetCutout(mat);
            }
            else
            {
                SetOpaque(mat);
            }

            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = mat.shader;
                existing.CopyPropertiesFromMaterial(mat);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mat);
                return existing;
            }

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Texture2D LoadTexture(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string p = TexDir + "/" + file;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t != null) return t;

            string stem = Path.GetFileNameWithoutExtension(file);
            foreach (var guid in AssetDatabase.FindAssets(stem + " t:Texture2D", new[] { TexDir }))
            {
                var candidate = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                if (candidate != null) return candidate;
            }
            Debug.LogWarning("[Shenhe] texture not found: " + p);
            return null;
        }

        static void SetOpaque(Material m)
        {
            m.SetFloat("_Mode", 0f);
            m.SetOverrideTag("RenderType", "");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_ZWrite", 1);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = -1;
        }

        static void SetCutout(Material m)
        {
            m.SetFloat("_Mode", 1f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_ZWrite", 1);
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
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
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000;
        }
    }
}
