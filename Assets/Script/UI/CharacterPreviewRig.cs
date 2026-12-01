using UnityEngine;

/// <summary>
/// 3D 立绘渲染台：模型放在远离地图的位置，专用相机渲到 RenderTexture，UI 用 RawImage 显示。
///
/// 隔离方式不依赖 Layer：模型放到 (0, farHeight, 0)，相机近距 + 短远裁剪，
/// 场景里的东西不在这个距离范围内，自然不会被渲进去。
///
/// 动画：可以指定一个控制器（菜单会自动生成 Intro → Idle 两态），
/// 打开面板时先播开场（剑花），播完自动进待机。
/// </summary>
public sealed class CharacterPreviewRig : MonoBehaviour
{
    [Header("模型")]
    [SerializeField, Tooltip("展示用的角色模型（建议 Assets/Models/QianXiao/QianXiao.prefab）")]
    private GameObject modelPrefab;

    [SerializeField, Tooltip("模型朝向（0 = 原朝向；180 = 转向相机）")]
    private float facingYaw = 180f;

    [Header("动画")]
    [SerializeField, Tooltip("立绘专用控制器；留空则用模型自带的")]
    private RuntimeAnimatorController controller;

    [SerializeField, Tooltip("打开面板时先播的状态（剑花）")]
    private string introState = "Intro";

    [SerializeField, Tooltip("待机状态")]
    private string idleState = "Idle";

    [SerializeField, Tooltip("打开面板时是否播开场动画")]
    private bool playIntroOnOpen = true;

    [Header("渲染")]
    [SerializeField, Min(1)] private int textureWidth = 512;

    [SerializeField, Min(1)] private int textureHeight = 1024;

    [SerializeField, Tooltip("模型放置的高度，只要能离开地图就行")]
    private float farHeight = 2000f;

    [SerializeField, Tooltip("相机相对模型的位置（你调好的值：0, 1.178, -3.386）")]
    private Vector3 cameraOffset = new Vector3(0f, 1.178f, -3.386f);

    [SerializeField, Tooltip("相机欧拉角（你调好的值：8.52, 0.257, -1.809）")]
    private Vector3 cameraEuler = new Vector3(8.52f, 0.257f, -1.809f);

    [SerializeField, Tooltip("自转速度，0 = 不转（正面对着相机）")]
    private float rotateSpeed;

    [SerializeField] private Color background = new Color(0f, 0f, 0f, 0f);

    /// <summary>渲染结果，给 UI 的 RawImage 用。</summary>
    public RenderTexture Texture { get; private set; }

    private Transform _model;
    private Animator _animator;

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

        Texture = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32)
        {
            name = "CharacterPreviewRT",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 2,
        };
        Texture.Create();

        var holder = new GameObject("PreviewModel");
        holder.transform.SetParent(transform, false);
        holder.transform.position = new Vector3(0f, farHeight, 0f);

        var instance = Instantiate(modelPrefab, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.Euler(0f, facingYaw, 0f);

        _model = holder.transform;

        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        _animator = instance.GetComponentInChildren<Animator>(true);
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (controller != null) _animator.runtimeAnimatorController = controller;

            if (_animator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("[PREVIEW] 模型没有动画控制器，立绘会是静止的。"
                                 + "跑一次 Tools/UI/生成立绘动画控制器", this);
            }
            else
            {
                PlayIdle();
            }
        }
        else
        {
            Debug.LogWarning("[PREVIEW] 模型上没有 Animator，立绘会是静止的", this);
        }

        var cameraGo = new GameObject("PreviewCamera");
        cameraGo.transform.SetParent(transform, false);

        var camera = cameraGo.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.fieldOfView = 30f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = Mathf.Abs(cameraOffset.z) + 10f;
        camera.allowHDR = false;
        camera.allowMSAA = true;
        camera.targetTexture = Texture;

        // 直接用调好的偏移与角度，不再 LookAt 推算（你验证过的构图更准）
        cameraGo.transform.position = holder.transform.position + cameraOffset;
        cameraGo.transform.eulerAngles = cameraEuler;
    }

    /// <summary>打开面板时调用：先播开场（剑花），再进待机。</summary>
    public void PlayIntro()
    {
        if (_animator == null || _animator.runtimeAnimatorController == null) return;

        if (!playIntroOnOpen || string.IsNullOrEmpty(introState))
        {
            PlayIdle();
            return;
        }

        _animator.Play(introState, 0, 0f);
        _animator.Update(0f);
    }

    public void PlayIdle()
    {
        if (_animator == null || string.IsNullOrEmpty(idleState)) return;

        _animator.Play(idleState, 0, 0f);
        _animator.Update(0f);
    }

    private void LateUpdate()
    {
        if (_model == null || rotateSpeed == 0f) return;

        _model.Rotate(0f, rotateSpeed * Time.unscaledDeltaTime, 0f, Space.World);
    }

    private void OnDestroy()
    {
        if (Texture == null) return;

        if (Texture.IsCreated()) Texture.Release();
        Destroy(Texture);
    }
}
