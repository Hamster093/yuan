using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：编译后自动生成战斗 HUD 预制体。
/// 删除 Assets/UI/.hud_built 可重跑（或直接用菜单 Tools/3D/重建战斗 HUD）。
/// </summary>
[InitializeOnLoad]
public static class CombatHudBootstrap
{
    const string Marker = "Assets/UI/.hud_built";

    static CombatHudBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        CombatHudBuilder.Build();

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
