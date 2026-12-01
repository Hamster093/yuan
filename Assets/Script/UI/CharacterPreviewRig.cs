using UnityEngine;

/// <summary>
/// 3D 立绘渲染台：把一个角色模型放在远离地图的位置，用专用相机渲到 RenderTexture，
/// UI 侧用 RawImage 显示，看起来就是"会动的立绘"。
///
/// 隔离方式不依赖 Layer：
///   模型放到 (0, farHeight, 0)，相机离它很近、远裁剪面很短，
///   场景里的东西不在这个距离范围内，自然不会被渲进去。
///
/// 用法：挂在场景里一个空物体上（菜单 Tools/UI/生成立绘渲染台 会自动建）。
/// </summary>
public sealed class CharacterPreviewRig : MonoBehaviour
{
    [SerializeField, Tooltip("展示用的角色模型（建议 Assets/Models/QianXiao/QianXiao.prefab）")]
    private GameObject modelPrefab;

    [SerializeField, Min(1)] private int textureWidth = 512;

    [SerializeField, Min(1)] private int textureHeight = 1024;

    [SerializeField, Tooltip("模型放置的高度，只要能离开地图就行")]
    private float farHeight = 2000f;

    [SerializeField, Tooltip("相机到模型的距离")]
    private float cameraDistance = 4.2f;

    [SerializeField, Tooltip("相机高度（相对模型根节点）")]
    private float cameraHeight = 1.1f;

    [SerializeField, Tooltip("每秒钟自转角度")]
    private float rotateSpeed = 12f;

    [SerializeField, Tooltip("待机动画状态名；留空则不主动切")]
    private string idleState = "Idle";

    [SerializeField] private Color background = new Color(0f, 0f, 0f, 0f);

    /// <summary>渲染结果，给 UI 的 RawImage 用。</summary>
    public RenderTexture Texture { get; private set; }

    private Transform _model;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        if (modelPrefab == null)
        {
            Debug.LogWarning("[PREVIEW] 没有配置展示模型", this);
            return;
        }

        // 1) RenderTexture
        Texture = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32)
        {
            name = "CharacterPreviewRT",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 2,
        };
        Texture.Create();

        // 2) 模型
        var holder = new GameObject("PreviewModel");
        holder.transform.SetParent(transform, false);
        holder.transform.position = new Vector3(0f, farHeight, 0f);

        var instance = Instantiate(modelPrefab, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        _model = holder.transform;

        // 展示模型不参与物理/交互
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        // 3) 动画
        var animator = instance.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (!string.IsNullOrEmpty(idleState))
            {
                animator.Play(idleState, 0, 0f);
                animator.Update(0f);
            }
        }

        // 4) 相机
        var cameraGo = new GameObject("PreviewCamera");
        cameraGo.transform.SetParent(transform, false);

        var camera = cameraGo.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.fieldOfView = 30f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = cameraDistance + 4f;   // 短远裁剪：只看到模型
        camera.allowHDR = false;
        camera.allowMSAA = true;
        camera.targetTexture = Texture;

        var focus = holder.transform.position + Vector3.up * cameraHeight;
        cameraGo.transform.position = focus + Vector3.back * cameraDistance;
        cameraGo.transform.LookAt(focus);
    }

    private void LateUpdate()
    {
        if (_model == null) return;

        _model.Rotate(0f, rotateSpeed * Time.unscaledDeltaTime, 0f, Space.World);
    }

    private void OnDestroy()
    {
        if (Texture == null) return;

        if (Texture.IsCreated()) Texture.Release();
        Destroy(Texture);
    }
}
