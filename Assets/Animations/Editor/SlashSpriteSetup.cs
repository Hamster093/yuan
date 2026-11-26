using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：用 刀光贴图.png 生成加法材质 + 可直接使用的刀光预制体。
/// 产物：VFX/SlashSprite.mat、VFX/SlashQuad.asset、VFX/SlashVfx.prefab
/// 删除 Assets/Animations/.katana_slashsprite_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class SlashSpriteSetup
{
    const string TexturePath = "Assets/Animations/刀光贴图.png";
    const string Folder = "Assets/Animations/Katana/VFX";
    const string MaterialPath = Folder + "/SlashSprite.mat";
    const string MeshPath = Folder + "/SlashQuad.asset";
    const string PrefabPath = Folder + "/SlashVfx.prefab";
    const string Marker = "Assets/Animations/.katana_slashsprite_done";

    static SlashSpriteSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture == null)
        {
            Debug.LogWarning("[SLASHSPRITE] 找不到贴图: " + TexturePath);
            return;
        }

        if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti)
        {
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        var shader = Shader.Find("Custom/SlashSprite");
        if (shader == null)
        {
            Debug.LogWarning("[SLASHSPRITE] shader 未编译，稍后重跑");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "SlashSprite" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        material.SetTexture("_MainTex", texture);
        material.mainTexture = texture;
        material.SetColor("_Color", Color.white);
        material.SetFloat("_Strength", 1.6f);
        material.SetFloat("_Flow", 0.5f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        var quad = CreateQuadMesh();

        var go = new GameObject("SlashVfx");
        try
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quad;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            go.AddComponent<VfxFade>();

            go.transform.localPosition = new Vector3(0f, 1.0f, 1.2f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(2.4f, 2.4f, 1f);

            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[SLASHSPRITE] ready: " + PrefabPath + "  mesh=" + (quad != null ? quad.name : "NULL"));

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    /// <summary>
    /// Unity 的内置 Quad 资源名各版本不同，GetBuiltinExtraResource 经常返回 null，
    /// 直接程序化生成一个 1x1 四边形并存成资产最稳。
    /// </summary>
    static Mesh CreateQuadMesh()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null) return existing;

        var mesh = new Mesh { name = "SlashQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f),
        };
        mesh.normals = new[]
        {
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f),
            new Vector3(0f, 0f, -1f),
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }
}
