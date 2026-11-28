using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 运行时修复：按钮的 targetGraphic 如果 raycastTarget 关了，点击会被射线检测跳过。
/// 构建/美术调整后很容易漏掉这一项，所以统一在 Awake 兜底。
/// </summary>
public static class UIRaycastFixer
{
    /// <summary>把 root 下所有按钮及其图形设成可接收点击，返回修复数量。</summary>
    public static int Fix(GameObject root)
    {
        if (root == null) return 0;

        int fixedCount = 0;

        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            if (button == null) continue;

            var own = button.GetComponent<Graphic>();
            if (own != null && !own.raycastTarget)
            {
                own.raycastTarget = true;
                fixedCount++;
            }

            var target = button.targetGraphic;
            if (target != null && !target.raycastTarget)
            {
                target.raycastTarget = true;
                fixedCount++;
            }
        }

        return fixedCount;
    }
}
