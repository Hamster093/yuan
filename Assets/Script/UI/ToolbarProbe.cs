using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 工具栏按钮排查探针：把鼠标悬在目标按钮上按 hotkey，
/// 打印"这一点到底被哪些 UI 元素接住了"。
///
/// 用法：挂在 HUD 根节点（或任意常驻物体）→ 把 Target 拖成 BtnCharacter → Play →
/// 鼠标移到按钮上 → 按 F10 → 看 Console 的 [PROBE] 输出。
///
/// 排查完就可以删掉这个组件。
/// </summary>
public sealed class ToolbarProbe : MonoBehaviour
{
    [SerializeField, Tooltip("要排查的按钮")]
    private Button target;

    [SerializeField] private KeyCode hotkey = KeyCode.F10;

    [SerializeField, Min(1)] private int maxHits = 6;

    private readonly RaycastResult[] _results = new RaycastResult[16];

    private void Update()
    {
        if (!Input.GetKeyDown(hotkey)) return;

        Probe();
    }

    private void Probe()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            Debug.LogWarning("[PROBE] 场景里没有 EventSystem");
            return;
        }

        var data = new PointerEventData(eventSystem) { position = Input.mousePosition };

        var hits = new System.Collections.Generic.List<RaycastResult>();
        eventSystem.RaycastAll(data, hits);

        Debug.Log($"[PROBE] 鼠标 ({Input.mousePosition.x:0},{Input.mousePosition.y:0}) 命中 {hits.Count} 个 UI");

        for (int i = 0; i < Mathf.Min(hits.Count, maxHits); i++)
        {
            Debug.Log($"[PROBE] #{i} {hits[i].gameObject.name}  " +
                      $"raycastTarget={(hits[i].gameObject.GetComponent<Graphic>() != null ? hits[i].gameObject.GetComponent<Graphic>().raycastTarget.ToString() : "-")}");
        }

        if (target == null)
        {
            Debug.Log("[PROBE] 没有指定 Target");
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

        bool inside = Input.mousePosition.x >= min.x && Input.mousePosition.x <= max.x &&
                      Input.mousePosition.y >= min.y && Input.mousePosition.y <= max.y;

        Debug.Log($"[PROBE] Target={target.name} 屏幕矩形 x[{min.x:0},{max.x:0}] y[{min.y:0},{max.y:0}] " +
                  $"鼠标在内={inside} interactable={target.interactable} active={target.gameObject.activeInHierarchy}");

        var group = target.GetComponentInParent<CanvasGroup>();
        if (group != null)
        {
            Debug.Log($"[PROBE] 父级 CanvasGroup alpha={group.alpha:0.00} blocksRaycasts={group.blocksRaycasts} interactable={group.interactable}");
        }

        Debug.Log("[PROBE] 如果 #0 不是 BtnCharacter，就是它上面盖了别的 Graphic；" +
                  "如果命中里根本没有它，说明矩形/画布位置不对。");
    }
}
