using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>一次性：补上寻访 / 商店占位面板（不动已调好的角色与装备面板）。</summary>
[InitializeOnLoad]
public static class PlaceholderPanelBootstrap
{
    const string Marker = "Assets/UI/.placeholder_panels";
    const string Gacha = "Assets/UI/GachaPanel.prefab";
    const string Shop = "Assets/UI/ShopPanel.prefab";

    static PlaceholderPanelBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        if (!File.Exists(Gacha) || !File.Exists(Shop))
        {
            CharacterPanelBuilder.BuildPlaceholdersOnly();
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
