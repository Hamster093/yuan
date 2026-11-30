using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 工具栏按钮排查探针：**不需要鼠标、不需要按键**。
/// 进 Play 后自动用目标按钮的屏幕中心做一次 UI 射线检测，打印"这个位置到底被谁接住了"。
///
/// 用法：挂在 HUD 根节点 → 把 Target 拖成 BtnCharacter → Play → 看 Console 的 [PROBE]。
/// 排查完删掉即可。
/// </summary>
public sealed class ToolbarProbe : MonoBehaviour
{
    [SerializeField, Tooltip("要排查的按钮")]
    private Button target;

    [SerializeField, Min(0.1f), Tooltip("进 Play 后等多久再检测（等 UI 布局稳定）")]
    private float delay = 1f;

    [SerializeField, Tooltip("也可以按这个键再测一次（可选）")]
    private KeyCode hotkey = KeyCode.F9;

    private void Start()
    {
        StartCoroutine(ProbeAfterDelay());
    }

    private IEnumerator ProbeAfterDelay()
    {
        yield return new WaitForSecondsRealtime(delay);
        ProbeAtTarget();
    }

    private void Update()
    {
        if (hotkey != KeyCode.None && Input.GetKeyDown(hotkey)) ProbeAtTarget();
    }

    private void ProbeAtTarget()
    {
        if (target == null)
        {
            Debug.LogWarning("[PROBE] 没有指定 Target，请把 BtnCharacter 拖进来");
            return;
        }

        var eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            Debug.LogWarning("[PROBE] 场景里没有 EventSystem");
            return;
        }

        var rect = (RectTransform)target.transform;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);

        Camera cam = null;
        var canvas = target.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;

        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        Vector2 center = (min + max) * 0.5f;

        var data = new PointerEventData(eventSystem) { position = center };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        eventSystem.RaycastAll(data, hits);

        Debug.Log($"[PROBE] === {target.name} === 屏幕矩形 x[{min.x:0},{max.x:0}] y[{min.y:0},{max.y:0}] 尺寸 {max.x - min.x:0}×{max.y - min.y:0}");
        Debug.Log($"[PROBE] 中心点 ({center.x:0},{center.y:0}) 命中 {hits.Count} 个 UI");

        bool found = false;
        for (int i = 0; i < hits.Count; i++)
        {
            var go = hits[i].gameObject;
            var graphic = go.GetComponent<Graphic>();
            bool isTarget = go == target.gameObject;
            if (isTarget) found = true;

            Debug.Log($"[PROBE] #{i} {go.name}{(isTarget ? "  <-- 就是它" : "")} " +
                      $"raycastTarget={(graphic != null ? graphic.raycastTarget.ToString() : "-")} " +
                      $"interactable={(go.GetComponent<Button>() != null ? go.GetComponent<Button>().interactable.ToString() : "-")}");
        }

        if (!found)
        {
            Debug.LogWarning("[PROBE] 命中列表里没有目标按钮 —— 它被完全盖住，或根本不在这个位置上");
        }
        else if (hits.Count > 0 && hits[0].gameObject != target.gameObject)
        {
            Debug.LogWarning($"[PROBE] 目标按钮被 {hits[0].gameObject.name} 盖住了（它在最上层）");
        }
        else
        {
            Debug.Log("[PROBE] 目标按钮在命中列表最上层，射线没问题 —— 那问题在 onClick 接线或 UIManager 注册");
        }

        var group = target.GetComponentInParent<CanvasGroup>();
        if (group != null)
        {
            Debug.Log($"[PROBE] 父级 CanvasGroup alpha={group.alpha:0.00} blocksRaycasts={group.blocksRaycasts} interactable={group.interactable}");
        }

        Debug.Log($"[PROBE] activeInHierarchy={target.gameObject.activeInHierarchy} interactable={target.interactable}");
    }
}
