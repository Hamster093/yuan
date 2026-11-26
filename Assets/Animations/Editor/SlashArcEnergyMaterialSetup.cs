using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 涓€娆℃€э細鐢?Custom/SlashArcEnergy 鐢熸垚鍒€姘旀潗璐ㄣ€?/// 鍒犻櫎 Assets/Animations/.katana_energy_mat_done 鍙噸璺戙€?/// </summary>
[InitializeOnLoad]
public static class SlashArcEnergyMaterialSetup
{
    const string Folder = "Assets/Animations/Katana/VFX";
    const string MaterialPath = Folder + "/SlashArcEnergy.mat";
    const string TexturePath = Folder + "/arc_vfx.png";
    const string Marker = "Assets/Animations/.katana_energy_mat_done";

    static SlashArcEnergyMaterialSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var shader = Shader.Find("Custom/SlashArcEnergy");
        if (shader == null)
        {
            Debug.LogWarning("[ENERGY] shader 杩樻病缂栬瘧濂斤紝绋嶅悗閲嶈窇");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "SlashArcEnergy" };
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

        material.SetColor("_Color", new Color(0.75f, 0.9f, 1f, 1f));
        material.SetColor("_TintColor", Color.white);
        material.SetFloat("_Strength", 2.2f);
        material.SetFloat("_Scroll", 1.2f);
        material.SetFloat("_EdgePower", 1.6f);
        material.SetFloat("_RimPower", 2.5f);
        material.SetFloat("_Streak", 24f);
        material.SetFloat("_StreakStrength", 0.35f);

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        Debug.Log("[ENERGY] material ready: " + MaterialPath);
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
