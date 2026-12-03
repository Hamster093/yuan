using UnityEditor;
using UnityEngine;

/// <summary>
/// 检查 Player 的动画结构是否符合预期：
///   - 根节点上不应该有"空控制器"的 Animator
///   - 带控制器的 Animator 应该挂在模型子物体上
///   - PlayerRootMotion 必须和那个 Animator 在同一个物体
///
/// 菜单：Tools/角色/检查玩家动画结构
/// </summary>
public static class PlayerAnimatorCheckMenu
{
    [MenuItem("Tools/角色/检查玩家动画结构", false, 144)]
    public static void Check()
    {
        var player = Object.FindObjectOfType<Player>(true);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Perfab/Player.prefab");

        if (player == null && prefab == null)
        {
            Debug.LogError("[CHECK] 场景和预制体里都找不到 Player");
            return;
        }

        var root = player != null ? player.gameObject : prefab;
        string where = player != null ? "场景实例" : "Player.prefab";

        Debug.Log($"[CHECK] 检查对象：{where}");

        var animators = root.GetComponentsInChildren<Animator>(true);
        bool foundWithController = false;

        foreach (var animator in animators)
        {
            bool hasController = animator.runtimeAnimatorController != null;
            var rootMotion = animator.GetComponent<PlayerRootMotion>();

            string path = PathOf(animator.transform, root.transform);

            Debug.Log($"  Animator @ {path}：controller={(hasController ? animator.runtimeAnimatorController.name : "空")}"
                      + $"，avatar={(animator.avatar != null ? animator.avatar.name : "空")}"
                      + $"，PlayerRootMotion={(rootMotion != null ? "有" : "无")}", animator);

            if (!hasController && animator.transform == root.transform)
            {
                Debug.LogWarning("  ↑ 根节点上的空 Animator 建议删除：它会让 GetComponent 拿到空控制器，动画/攻击失效", animator);
            }

            if (hasController)
            {
                foundWithController = true;

                if (rootMotion == null)
                {
                    Debug.LogWarning("  ↑ 这个 Animator 上没有 PlayerRootMotion，根运动不会生效", animator);
                }
            }
        }

        if (!foundWithController)
        {
            Debug.LogError("  ✘ 没有任何 Animator 带控制器，动画不会播放");
        }

        var view = root.GetComponent<PlayerCharacterView>();
        Debug.Log($"  PlayerCharacterView：{(view != null ? "有" : "无")}");
    }

    private static string PathOf(Transform target, Transform root)
    {
        string path = target.name;

        while (target.parent != null && target.parent != root)
        {
            target = target.parent;
            path = target.name + "/" + path;
        }

        return path;
    }
}
