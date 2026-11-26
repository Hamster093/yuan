using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：生成拳风打击特效（贴图 + 材质 + 预制体），
/// 并给 Player.prefab 挂上 HitVfx，绑定第 2 段 0.310 的 quanVFX 挂点。
/// 删除 Assets/Animations/.katana_hitburst 可重跑。
/// </summary>
[InitializeOnLoad]
public static class HitBurstSetup
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string TexturePath = Folder + "/hit_burst.png";
    const string MaterialPath = Folder + "/HitBurst.mat";
    const string PrefabPath = Folder + "/HitBurst.prefab";
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Animations/.katana_hitburst";

    static HitBurstSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        CreateTexture();
        var material = CreateMaterial();
        var prefab = CreatePrefab(material);
        WirePlayer(prefab);

        AssetDatabase.SaveAssets();
        Debug.Log("[HITBURST] 拳风特效生成并接线完成");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void CreateTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center.x) / center.x;
                float dy = (y - center.y) / center.y;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                // 中心实、外圈散
                float radial = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);

                // 环向放射条纹，像拳风的速度线
                float angle = Mathf.Atan2(dy, dx);
                float streak = 0.72f + 0.28f * Mathf.Sin(angle * 14f);

                // 最外圈再收一点
                float edge = 1f - Mathf.SmoothStep(0f, 1f, (r - 0.85f) / 0.15f);

                float alpha = Mathf.Clamp01(radial * streak * edge);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }

    static Material CreateMaterial()
    {
        var shader = Shader.Find("Custom/SlashSprite");
        if (shader == null)
        {
            Debug.LogWarning("[HITBURST] SlashSprite shader 未编译");
            return null;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "HitBurst" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture != null)
        {
            material.SetTexture("_MainTex", texture);
            material.mainTexture = texture;
        }

        material.SetColor("_Color", new Color(1f, 0.85f, 0.55f, 1f));
        material.SetFloat("_Strength", 2.5f);
        material.SetFloat("_Flow", 1.2f);

        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject CreatePrefab(Material material)
    {
        var quad = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/SlashQuad.asset");
        if (quad == null) quad = AssetDatabase.GetBuiltinExtraResource<Mesh>("Quad.fbx");

        var go = new GameObject("HitBurst");
        try
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quad;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var fade = go.AddComponent<VfxFade>();
            var so = new SerializedObject(fade);
            so.FindProperty("lifetime").floatValue = 0.22f;

            var scaleCurve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1.15f),
                new Keyframe(1f, 1.5f));
            so.FindProperty("scaleOverLife").animationCurveValue = scaleCurve;

            var alphaCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, 0.7f),
                new Keyframe(1f, 0f));
            so.FindProperty("alphaOverLife").animationCurveValue = alphaCurve;

            so.ApplyModifiedPropertiesWithoutUndo();

            go.transform.localScale = new Vector3(0.9f, 0.9f, 1f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static void WirePlayer(GameObject prefab)
    {
        if (prefab == null || !File.Exists(PlayerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var hit = contents.GetComponent<HitVfx>();
            if (hit == null) hit = contents.AddComponent<HitVfx>();

            var so = new SerializedObject(hit);
            var entries = so.FindProperty("entries");
            entries.arraySize = 1;

            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("segment").intValue = 1;      // 第二段
            entry.FindPropertyRelative("time").floatValue = 0.310f;
            entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            entry.FindPropertyRelative("anchorName").stringValue = "quanVFX";
            entry.FindPropertyRelative("followAnchor").boolValue = true;
            entry.FindPropertyRelative("lifetime").floatValue = 1f;

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
