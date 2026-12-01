using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把 CharacterPreviewRig 的 RenderTexture 显示在面板的立绘区域。
/// 按名字找 "Illustration"，在它下面建一个 RawImage 铺满，并把原来的占位 Image 隐藏。
///
/// 挂在 CharacterPanel / EnhancePanel 上即可（菜单会自动加）。
/// </summary>
[DisallowMultipleComponent]
public sealed class CharacterPreviewView : MonoBehaviour
{
    [SerializeField, Tooltip("立绘区域节点名")]
    private string nodeName = "Illustration";

    [SerializeField, Tooltip("渲染台；留空自动在场景里找")]
    private CharacterPreviewRig rig;

    [SerializeField, Tooltip("打开面板时是否先播开场（剑花）；关掉就直接待机")]
    private bool playIntroOnOpen = true;

    private RawImage _raw;

    private void OnEnable()
    {
        if (rig == null) rig = FindObjectOfType<CharacterPreviewRig>(true);

        if (rig != null)
        {
            if (playIntroOnOpen) rig.PlayIntro();
            else rig.PlayIdle();
        }

        if (_raw == null) Build();
    }

    private void Build()
    {
        if (rig == null) rig = FindObjectOfType<CharacterPreviewRig>(true);

        if (rig == null || rig.Texture == null)
        {
            Debug.LogWarning("[PREVIEW] 场景里没有可用的 CharacterPreviewRig，立绘保持占位", this);
            return;
        }

        var node = FindDeep(transform, nodeName);
        if (node == null)
        {
            Debug.LogWarning($"[PREVIEW] 没找到立绘节点 {nodeName}", this);
            return;
        }

        // 隐藏原来的占位图（保留节点本身，别影响布局）
        var placeholder = node.GetComponent<Image>();
        if (placeholder != null) placeholder.enabled = false;

        var go = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(node, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _raw = go.GetComponent<RawImage>();
        _raw.texture = rig.Texture;
        _raw.raycastTarget = false;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }
}
