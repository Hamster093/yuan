using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：关掉 Player.prefab 上的 AttackVfx（扇形刀光驱动），只留刀身拖尾。
/// 想恢复：在 Player 的 Inspector 里重新勾上 Attack Vfx 组件。
/// 删除 Assets/Perfab/.slashvfx_off 可重跑。
/// </summary>
[InitializeOnLoad]
public static class DisableSlashVfx
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.slashvfx_off";

    static DisableSlashVfx()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var vfx = contents.GetComponentInChildren<AttackVfx>(true);
            if (vfx == null)
            {
                Debug.LogWarning("[SLASHOFF] prefab 里没找到 AttackVfx");
                return;
            }

            vfx.enabled = false;
            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
            Debug.Log("[SLASHOFF] AttackVfx 已禁用");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
