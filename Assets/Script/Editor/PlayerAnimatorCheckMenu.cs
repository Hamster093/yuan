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

        if (view != null)
        {
            var viewSo = new SerializedObject(view);
            var defaultModel = viewSo.FindProperty("defaultModel").objectReferenceValue as Transform;

            Debug.Log($"    Default Model：{(defaultModel != null ? defaultModel.name : "未指定（切角色时原模型不会隐藏）")}");

            if (defaultModel == null)
            {
                Debug.LogWarning("    ↑ 把 QianXiao 子物体拖进 Default Model，否则切换角色时两个模型会叠在一起");
            }
        }

        CheckRoster();
    }

    /// <summary>检查角色名册资产与角色配置是否完整。</summary>
    private static void CheckRoster()
    {
        var roster = AssetDatabase.LoadAssetAtPath<CharacterRosterAsset>("Assets/Resources/CharacterRoster.asset");

        if (roster == null)
        {
            Debug.LogError("  ✘ 没有 Resources/CharacterRoster.asset，角色切换不可用。"
                           + "跑一次 Tools/角色/重建角色名册（修复 Missing script）");
            return;
        }

        Debug.Log($"  名册：{roster.Characters.Count} 个角色");

        foreach (var character in roster.Characters)
        {
            if (character == null)
            {
                Debug.LogWarning("    · 名册里有一个空引用");
                continue;
            }

            Debug.Log($"    · {character.CharacterId}（{character.DisplayName}）"
                      + $" model={(character.ModelPrefab != null ? character.ModelPrefab.name : "空")}"
                      + $" controller={(character.Controller != null ? character.Controller.name : "空")}"
                      + $" stats={(character.Stats != null ? character.Stats.name : "空")}");

            if (character.Controller == null)
            {
                Debug.LogWarning($"    ↑ {character.DisplayName} 没有控制器，切过去后不会播放动画");
            }
        }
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
