using UnityEngine;

/// <summary>
/// 测试用角色控制器：
/// - 非攻击：相机相对移动 + CharacterController
/// - 攻击：根运动驱动位移（OnAnimatorMove 桥接），禁止输入移动
/// - 每段攻击出手前可通过 SetAttackFacing 指定方向，并用 attackYawOffsets 补偿动画朝向偏差
/// </summary>
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterController))]
public sealed class ChangLiController : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private KeyCode attackKey = KeyCode.Mouse0;

    [Header("Animator Parameters")]
    [SerializeField] private string isAttackParameter = "IsAttack";
    [SerializeField] private string onAttackParameter = "OnAttack";
    [SerializeField, Tooltip("进入攻击时是否也打一次 OnAttack")]
    private bool triggerOnEnter;
    [SerializeField] private string onAttackEnterParameter = "OnAttackEnter";
    private int _onAttackEnterHash;
    [Header("Camera")]
    [SerializeField, Tooltip("移动方向参考相机；留空则用世界坐标")]
    private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float deceleration = 40f;
    [SerializeField, Tooltip("非攻击时朝向移动方向的转身速度（度/秒）")]
    private float turnSpeedDeg = 720f;

    [Header("Attack Direction")]
    [SerializeField, Tooltip("没有外部指定方向时，是否用相机前方作为默认攻击方向")]
    private bool autoFaceCameraWhenAttack = true;
    [SerializeField, Tooltip("每段攻击的 Y 轴朝向补偿（度）。用它将每段动画的天然朝向修正到正前方")]
    private float[] attackYawOffsets = new float[5];
    [SerializeField, Tooltip("攻击期间是否强制锁定朝向（忽略根旋转）。默认关闭，保留动画转体")]
    private bool lockFacingDuringAttack;

    [Header("CharacterController / Root Motion")]
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float groundedStickVelocity = -2f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = true;

    public Animator Animator { get; private set; }
    public CharacterController Controller { get; private set; }
    public StateMachine Machine { get; private set; }
    public IdleState Idle { get; private set; }
    public AttackState Attack { get; private set; }
    public bool AttackPressed { get; private set; }
    public bool TriggerOnEnter => triggerOnEnter;
    public bool IsAttacking => _isAttacking;

    private int _isAttackHash;
    private int _onAttackHash;

    private bool _isAttacking;
    private bool _facingLocked;
    private Quaternion _lockedFacing;
    private float _verticalVelocity;

    // 移动
    private Vector3 _currentVelocity;
    private Vector3 _moveDirWorld;

    // 攻击方向接口
    private bool _hasExternalFacing;
    private Quaternion _externalFacing;

    private void Awake()
    {
        Animator = GetComponent<Animator>();
        Controller = GetComponent<CharacterController>();
        Animator.applyRootMotion = true; // 根运动由 OnAnimatorMove 接管

        _isAttackHash = Animator.StringToHash(isAttackParameter);
        _onAttackHash = Animator.StringToHash(onAttackParameter);
        _onAttackEnterHash = Animator.StringToHash(onAttackEnterParameter);


        Idle = new IdleState(this);
        Attack = new AttackState(this);
        Machine = new StateMachine();

        ValidateParameters();
    }

    private void Start()
    {
        Machine.Change(Idle);
    }

    private void Update()
    {
        AttackPressed = Input.GetKeyDown(attackKey);
        UpdateMovementInput();
        Machine.Tick();

        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // ------------------------------------------------------------------
    // 移动
    // ------------------------------------------------------------------
    private void UpdateMovementInput()
    {
        // 攻击时禁止移动输入
        if (_isAttacking)
        {
            _moveDirWorld = Vector3.zero;
            _currentVelocity = Vector3.zero;
            return;
        }

        Vector2 raw = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (raw.sqrMagnitude > 1f) raw.Normalize();

        Vector3 camF = cameraTransform ? cameraTransform.forward : Vector3.forward;
        Vector3 camR = cameraTransform ? cameraTransform.right : Vector3.right;
        camF.y = 0f; camR.y = 0f;
        if (camF.sqrMagnitude < 0.0001f) camF = Vector3.forward;
        if (camR.sqrMagnitude < 0.0001f) camR = Vector3.right;
        camF.Normalize(); camR.Normalize();

        Vector3 dir = camF * raw.y + camR * raw.x;
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        _moveDirWorld = dir;

        Vector3 targetVel = dir * moveSpeed;
        float rate = raw.sqrMagnitude > 0.0001f ? acceleration : deceleration;
        _currentVelocity = Vector3.MoveTowards(_currentVelocity, targetVel, rate * Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // 根运动 → CharacterController 的桥接
    // ------------------------------------------------------------------
    private void OnAnimatorMove()
    {
        if (!Animator || !Controller) return;

        _verticalVelocity += gravity * Time.deltaTime;
        if (Controller.isGrounded && _verticalVelocity < 0f)
            _verticalVelocity = groundedStickVelocity;

        Vector3 delta = Animator.deltaPosition;

        // 非攻击时叠加输入移动；攻击时完全由根运动驱动
        if (!_isAttacking)
            delta += _currentVelocity * Time.deltaTime;

        delta.y += _verticalVelocity * Time.deltaTime;
        Controller.Move(delta);

        // 旋转
        if (_isAttacking)
        {
            // 锁朝向时不应用根旋转；否则保留动画转体
            if (!_facingLocked)
                transform.rotation *= Animator.deltaRotation;
        }
        else
        {
            // 非攻击时朝移动方向平滑转身，忽略根旋转
            if (_moveDirWorld.sqrMagnitude > 0.0001f)
            {
                Quaternion target = Quaternion.LookRotation(_moveDirWorld, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, turnSpeedDeg * Time.deltaTime);
            }
        }
    }

    // ------------------------------------------------------------------
    // 攻击方向接口（外部用）
    // ------------------------------------------------------------------
    /// <summary>直接指定期望攻击朝向（世界空间）。连招每段前重新设置即可换目标。</summary>
    public void SetAttackFacing(Quaternion facing)
    {
        _externalFacing = facing;
        _hasExternalFacing = true;
    }

    /// <summary>用世界方向指定攻击朝向（仅取水平分量）。</summary>
    public void SetAttackFacing(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude < 0.0001f) return;
        SetAttackFacing(Quaternion.LookRotation(worldDirection.normalized, Vector3.up));
    }

    /// <summary>朝某个目标（Transform）指定攻击朝向。每段前重新调用可避免目标移动后方向脱节。</summary>
    public void SetAttackFacing(Transform target)
    {
        if (!target) return;
        SetAttackFacing(target.position - transform.position);
    }

    /// <summary>清除外部方向，回到默认（相机前方 / 当前朝向）。</summary>
    public void ClearAttackFacing()
    {
        _hasExternalFacing = false;
    }

    // ------------------------------------------------------------------
    // 攻击流程
    // ------------------------------------------------------------------
    public void SetAttacking(bool value)
    {
        _isAttacking = value;
        Animator.SetBool(_isAttackHash, value);
        if (debugLogs) Debug.Log($"[TEST] IsAttack = {value}");
    }

    public void TriggerAttackEnter()
    {
        Animator.SetTrigger(_onAttackEnterHash);
    }

    public void TriggerAttack()
    {
        Animator.SetTrigger(_onAttackHash);
        if (debugLogs) Debug.Log("[TEST] OnAttack");
    }


    public void BeginAttack()
    {
        // 第一段出手方向
        PrepareSegment(0);
    }

    /// <summary>
    /// 每段攻击出手前调用：用配置的偏移角把该段动画方向修正到期望朝向，
    /// 并在出手瞬间转向，保证“朝正前方出招”。
    /// </summary>
    public void PrepareSegment(int segmentIndex)
    {
        Quaternion desired = ResolveDesiredFacing();
        float yaw = GetYawOffset(segmentIndex);

        _lockedFacing = desired * Quaternion.Euler(0f, yaw, 0f);
        _facingLocked = lockFacingDuringAttack;

        // 出手瞬间转向（含偏移补偿）
        transform.rotation = _lockedFacing;

        if (debugLogs)
            Debug.Log($"[TEST] PrepareSegment {segmentIndex}, yaw={yaw}, facing={_lockedFacing.eulerAngles}");
    }

    public void EndAttack()
    {
        _facingLocked = false;
    }

    private Quaternion ResolveDesiredFacing()
    {
        // 1) 外部指定优先
        if (_hasExternalFacing)
            return _externalFacing;

        // 2) 默认用相机前方
        if (autoFaceCameraWhenAttack && cameraTransform)
        {
            Vector3 f = cameraTransform.forward;
            f.y = 0f;
            if (f.sqrMagnitude > 0.0001f)
                return Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        // 3) 兜底：保持当前朝向
        return transform.rotation;
    }

    private float GetYawOffset(int segmentIndex)
    {
        if (attackYawOffsets == null || segmentIndex < 0 || segmentIndex >= attackYawOffsets.Length)
            return 0f;
        return attackYawOffsets[segmentIndex];
    }

    private void ValidateParameters()
    {
        bool hasBool = false;
        bool hasTrigger = false;

        foreach (var parameter in Animator.parameters)
        {
            if (parameter.nameHash == _isAttackHash && parameter.type == AnimatorControllerParameterType.Bool)
                hasBool = true;
            else if (parameter.nameHash == _onAttackHash && parameter.type == AnimatorControllerParameterType.Trigger)
                hasTrigger = true;
        }

        if (!hasBool) Debug.LogWarning($"[TEST] Animator 上没有 Bool 参数 \"{isAttackParameter}\"", this);
        if (!hasTrigger) Debug.LogWarning($"[TEST] Animator 上没有 Trigger 参数 \"{onAttackParameter}\"", this);
    }

    /// <summary>
    /// 清除残留的 OnAttack 触发器。
    /// Trigger 是"队列式"参数，没被过渡消费会一直留着，
    /// 进 Idle 或退出攻击时必须清掉，否则下次进攻击会立刻触发下一段。
    /// </summary>
    public void ResetTriggers()
    {
        if (Animator) Animator.ResetTrigger(_onAttackHash);
    }

    /// <summary>把攻击相关参数恢复到非攻击默认态（可选，用于异常兜底）。</summary>
    public void ResetAttackParameters()
    {
        if (!Animator) return;
        Animator.SetBool(_isAttackHash, false);
        Animator.ResetTrigger(_onAttackHash);
    }
}