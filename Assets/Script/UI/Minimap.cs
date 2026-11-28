using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 小地图：一台正交俯视相机把世界渲到 RenderTexture，UI 侧用圆形遮罩显示。
/// 敌人图标不走渲染，而是把世界坐标投影到小地图本地坐标——
/// 这样图标大小恒定、可以贴边、可以按状态改颜色，也不占额外的 draw call。
///
/// 挂在 MinimapPanel 上，由 Tools/UI/生成小地图 自动接线。
/// 相机是跟随的：每帧挪到玩家头顶，所以地图永远以玩家为中心。
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class Minimap : MonoBehaviour
{
    [Header("引用（生成器会自动填）")]
    [SerializeField, Tooltip("渲染地图的正交相机")]
    private Camera minimapCamera;

    [SerializeField, Tooltip("显示 RenderTexture 的 RawImage，留空会自动找子物体")]
    private RawImage mapImage;

    [SerializeField, Tooltip("敌人图标的父节点，尺寸要等于可见区域")]
    private RectTransform blipRoot;

    [SerializeField, Tooltip("玩家图标（原地旋转表示朝向）")]
    private RectTransform playerIcon;

    [SerializeField, Tooltip("敌人图标用的贴图")]
    private Sprite enemyBlipSprite;

    [Header("视野")]
    [SerializeField, Min(1f), Tooltip("相机正交半高，单位米。等于地图边缘对应的世界距离")]
    private float viewRadius = 25f;

    [SerializeField, Min(1f), Tooltip("相机离地高度，要高于场景里所有建筑")]
    private float cameraHeight = 80f;

    [SerializeField, Tooltip("勾选后地图跟着玩家朝向转，玩家图标始终朝上；不勾是上北下南")]
    private bool rotateWithPlayer;

    [Header("图标")]
    [SerializeField, Min(2f)] private float enemyBlipSize = 10f;

    [SerializeField] private Color enemyBlipColor = new Color(1f, 0.33f, 0.28f, 1f);

    [SerializeField, Tooltip("超出视野的敌人贴边显示时的颜色")]
    private Color enemyEdgeColor = new Color(1f, 0.33f, 0.28f, 0.4f);

    [SerializeField, Tooltip("超出视野的敌人是否贴到圆边继续显示")]
    private bool clampToEdge = true;

    [Header("地图底图")]
    [SerializeField, Tooltip("RenderTexture 尺寸，方图最好，和面板保持同比例")]
    private int textureSize = 256;

    private Transform _target;
    private RectTransform _viewRect;
    private RenderTexture _runtimeTexture;
    private readonly Dictionary<EnemyHealth, Image> _blips = new Dictionary<EnemyHealth, Image>();
    private readonly Dictionary<EnemyHealth, Image> _keep = new Dictionary<EnemyHealth, Image>();
    private readonly Stack<Image> _pool = new Stack<Image>();

    private void Awake()
    {
        _viewRect = blipRoot != null ? blipRoot : transform as RectTransform;

        if (minimapCamera == null) minimapCamera = GetComponentInChildren<Camera>(true);
        if (mapImage == null) mapImage = GetComponentInChildren<RawImage>(true);

        EnsureRenderTexture();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 地图跨场景常驻，切场景后玩家是新的，得重新找；旧图标全部回收
        _target = null;
        ReleaseAllBlips();
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            var player = FindObjectOfType<Player>();
            if (player == null) return;
            _target = player.transform;
        }

        UpdateCamera();
        UpdatePlayerIcon();
        UpdateBlips();
    }

    /// <summary>让相机跟到玩家头顶，并按配置决定朝向。</summary>
    private void UpdateCamera()
    {
        var cam = minimapCamera;
        if (cam == null) return;

        float yaw = rotateWithPlayer ? _target.eulerAngles.y : 0f;

        cam.transform.SetPositionAndRotation(
            _target.position + Vector3.up * cameraHeight,
            Quaternion.Euler(90f, yaw, 0f));

        cam.orthographic = true;
        cam.orthographicSize = viewRadius;
    }

    /// <summary>玩家图标固定在中心，只旋转表示朝向。</summary>
    private void UpdatePlayerIcon()
    {
        if (playerIcon == null) return;

        // 地图不跟随旋转时，用玩家朝向反向补偿，让箭头指出真实方向
        if (rotateWithPlayer)
        {
            playerIcon.localRotation = Quaternion.identity;
            return;
        }

        Vector3 forward = _target.forward;
        float facing = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        playerIcon.localRotation = Quaternion.Euler(0f, 0f, -facing);
    }

    /// <summary>同步敌人图标：新增的创建、死亡的回收、位置的更新。</summary>
    private void UpdateBlips()
    {
        if (_viewRect == null) return;

        if (HasDeadBlips()) PurgeDeadBlips();

        var enemies = EnemyRegistry.All;
        for (int i = 0; i < enemies.Count; i++)
        {
            var enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            PlaceBlip(GetOrCreateBlip(enemy), enemy.transform.position);
        }
    }

    private bool HasDeadBlips()
    {
        foreach (var pair in _blips)
        {
            if (pair.Key == null || pair.Key.IsDead) return true;
        }

        return false;
    }

    /// <summary>
    /// 回收已经死亡或销毁的图标。
    /// 注意：敌人被 Destroy 后字典里的键是 Unity 的"假 null"，
    /// 既不能用 null 去 Remove（会抛异常），用 == 也查不到，所以只能重建一遍。
    /// </summary>
    private void PurgeDeadBlips()
    {
        _keep.Clear();

        foreach (var pair in _blips)
        {
            if (pair.Key == null || pair.Key.IsDead)
            {
                Recycle(pair.Value);
                continue;
            }

            _keep[pair.Key] = pair.Value;
        }

        _blips.Clear();
        foreach (var pair in _keep) _blips[pair.Key] = pair.Value;
        _keep.Clear();
    }

    private Image GetOrCreateBlip(EnemyHealth enemy)
    {
        if (_blips.TryGetValue(enemy, out var existing) && existing != null) return existing;

        Image image = _pool.Count > 0 ? _pool.Pop() : CreateBlip();
        image.gameObject.SetActive(true);
        image.name = "Blip_" + enemy.name;

        _blips[enemy] = image;
        return image;
    }

    private Image CreateBlip()
    {
        var go = new GameObject("Blip", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_viewRect, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(enemyBlipSize, enemyBlipSize);

        var image = go.GetComponent<Image>();
        image.sprite = enemyBlipSprite;
        image.raycastTarget = false;   // 别挡住 HUD 的点击
        image.color = enemyBlipColor;

        return image;
    }

    private void PlaceBlip(Image blip, Vector3 worldPosition)
    {
        var cam = minimapCamera;
        if (cam == null) return;

        Vector3 viewport = cam.WorldToViewportPoint(worldPosition);

        float width = _viewRect.rect.width;
        float height = _viewRect.rect.height;

        var local = new Vector2((viewport.x - 0.5f) * width, (viewport.y - 0.5f) * height);
        bool outside = viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f;

        if (outside)
        {
            if (!clampToEdge)
            {
                blip.enabled = false;
                return;
            }

            // 贴到圆形边缘：半径是短边的一半，再减去半个图标避免露出去
            float radius = Mathf.Min(width, height) * 0.5f - enemyBlipSize * 0.5f;
            local = local.sqrMagnitude < 0.0001f ? Vector2.up * radius : local.normalized * radius;
        }

        blip.enabled = true;
        blip.color = outside ? enemyEdgeColor : enemyBlipColor;
        ((RectTransform)blip.transform).anchoredPosition = local;
    }

    private void Recycle(Image blip)
    {
        if (blip == null) return;

        blip.enabled = true;
        blip.gameObject.SetActive(false);
        _pool.Push(blip);
    }

    private void ReleaseAllBlips()
    {
        foreach (var pair in _blips) Recycle(pair.Value);

        _blips.Clear();
        _keep.Clear();
    }

    /// <summary>没配 RenderTexture 时运行时补一个，避免生成器没跑时黑屏。</summary>
    private void EnsureRenderTexture()
    {
        if (minimapCamera == null) return;
        if (minimapCamera.targetTexture != null) return;

        int size = Mathf.Max(32, textureSize);
        _runtimeTexture = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32)
        {
            name = "MinimapRT (Runtime)",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        _runtimeTexture.Create();

        minimapCamera.targetTexture = _runtimeTexture;

        if (mapImage != null) mapImage.texture = _runtimeTexture;
    }

    private void OnDestroy()
    {
        // 只有运行时兜底创建的那张才归我们释放；资源资产里的 RT 由资产生命周期管
        if (_runtimeTexture == null) return;

        if (minimapCamera != null && minimapCamera.targetTexture == _runtimeTexture)
        {
            minimapCamera.targetTexture = null;
        }

        _runtimeTexture.Release();
        Destroy(_runtimeTexture);
        _runtimeTexture = null;
    }

    private void OnValidate()
    {
        if (enemyBlipSize < 2f) enemyBlipSize = 2f;
        if (viewRadius < 1f) viewRadius = 1f;
        if (cameraHeight < 1f) cameraHeight = 1f;
    }
}
