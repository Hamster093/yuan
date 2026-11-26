using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：给 Player.prefab 上挂 Animator 的那个物体补 PlayerRootMotion。
/// Unity 只在 Animator 所在物体上调用 OnAnimatorMove，Player 在根节点收不到。
/// 删除 Assets/Perfab/.rootmotion_proxy_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class RootMotionProxySetup
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.rootmotion_proxy_done";

    static RootMotionProxySetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        if (!File.Exists(PlayerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var animator = contents.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                Debug.LogWarning("[ROOTPROXY] 没找到 Animator");
            }
            else if (animator.GetComponent<PlayerRootMotion>() == null)
            {
                animator.gameObject.AddComponent<PlayerRootMotion>();
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
                Debug.Log("[ROOTPROXY] added to " + animator.gameObject.name);
            }
            else
            {
                Debug.Log("[ROOTPROXY] already present on " + animator.gameObject.name);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
