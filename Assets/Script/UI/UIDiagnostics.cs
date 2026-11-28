using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UI 点击排查工具：启动时打印 EventSystem / Canvas / 按钮状态，点击时打印命中的 UI 元素。
/// 只在编辑器下由 CombatHud 自动挂载。
/// </summary>
public sealed class UIDiagnostics : MonoBehaviour
{
    [SerializeField] private bool logOnStart = true;
    [SerializeField] private bool logClicks = true;

    private readonly List<RaycastResult> _results = new List<RaycastResult>();

    private void Start()
    {
        if (logOnStart) DumpState();
    }

    private void Update()
    {
        if (!logClicks) return;
        if (!Input.GetMouseButtonDown(0)) return;

        DumpClick();
    }

    /// <summary>打印整体状态。</summary>
    public void DumpState()
    {
        var sb = new StringBuilder();
        sb.AppendLine("========== [UIDIAG] UI 状态 ==========");
        sb.AppendLine($"屏幕 {Screen.width}x{Screen.height}  timeScale={Time.timeScale:0.00}");

        // EventSystem
        var systems = FindObjectsOfType<EventSystem>(true);
        sb.AppendLine($"EventSystem 数量: {systems.Length}  current={(EventSystem.current != null ? EventSystem.current.name : "null")}");

        foreach (var system in systems)
        {
            sb.AppendLine($"  - {system.name} activeSelf={system.gameObject.activeSelf} enabled={system.enabled} module={(system.currentInputModule != null ? system.currentInputModule.GetType().Name : "null")}");
        }

        // Cursor
        sb.AppendLine($"Cursor lock={Cursor.lockState} visible={Cursor.visible}");

        // Canvas / Raycaster
        var canvases = GetComponentsInChildren<Canvas>(true);
        sb.AppendLine($"Canvas 数量: {canvases.Length}");

        foreach (var canvas in canvases)
        {
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            sb.AppendLine($"  - {canvas.name} mode={canvas.renderMode} order={canvas.sortingOrder} active={canvas.gameObject.activeInHierarchy} raycaster={(raycaster != null ? (raycaster.enabled ? "on" : "off") : "缺失")}");
        }

        // 按钮
        var buttons = GetComponentsInChildren<Button>(true);
        sb.AppendLine($"Button 数量: {buttons.Length}");

        foreach (var button in buttons)
        {
            var graphic = button.targetGraphic as Graphic;
            string graphicInfo = graphic != null
                ? $"{graphic.name} raycast={graphic.raycastTarget}"
                : "targetGraphic=null";

            sb.AppendLine($"  - {button.name} activeInHierarchy={button.gameObject.activeInHierarchy} interactable={button.interactable} {graphicInfo}");
        }

        // 面板登记
        if (UIManager.Instance != null)
        {
            sb.AppendLine($"UIManager: {UIManager.Instance.name} 面板={string.Join(",", UIManager.Instance.RegisteredIds)}");
            sb.AppendLine($"  全屏面板打开={UIManager.Instance.HasFullscreenOpen}");
        }
        else
        {
            sb.AppendLine("UIManager: null");
        }

        sb.AppendLine("=====================================");
        Debug.Log(sb.ToString(), this);
    }

    /// <summary>打印这次点击命中了什么。</summary>
    public void DumpClick()
    {
        var eventSystem = EventSystem.current;
        string hit = "无";

        if (eventSystem != null)
        {
            var data = new PointerEventData(eventSystem) { position = Input.mousePosition };
            _results.Clear();
            eventSystem.RaycastAll(data, _results);

            if (_results.Count > 0)
            {
                var first = _results[0];
                hit = $"{first.gameObject.name} ({(first.gameObject.GetComponent<Button>() != null ? "Button" : "Other")})";
            }
        }

        Debug.Log($"[UIDIAG] 点击 pos={Input.mousePosition} lock={Cursor.lockState} " +
                  $"overUI={(eventSystem != null && eventSystem.IsPointerOverGameObject())} 命中={hit}", this);
    }
}
