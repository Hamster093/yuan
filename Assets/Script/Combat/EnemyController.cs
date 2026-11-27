using System.Linq;
using UnityEngine;

/// <summary>
/// 敌人有限状态机：巡逻 → 发现 → 追击 → 战斗 → 搜索 → 巡逻。
/// 战斗内部分两段：冷却就绪时走向玩家出刀，冷却中四方向随机游走并注视玩家。
/// 受击进入硬直，死亡终止。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class EnemyController : MonoBehaviour
{
    public enum State
    {
        Patrol,
        Chase,
        Combat,
        Search,
        Return,
        Stagger,
        Dead,
    }

    [Header("巡逻")]
    [SerializeField, InspectorName("巡逻半径"), Min(0.5f), Tooltip("以出生点为圆心的巡逻范围")]
    private float patrolRadius = 6f;

    [SerializeField, InspectorName("巡逻速度"), Min(0.1f), Tooltip("巡逻和回程时的移动速度")]
    private float walkSpeed = 1.6f;

    [SerializeField, InspectorName("巡逻停留"), Min(0f), Tooltip("到达一个巡逻点后停留多久")]
    private float patrolPause = 1.5f;

    [Header("感知")]
    [SerializeField, InspectorName("索敌半径"), Min(1f), Tooltip("玩家进入这个距离就会被发现")]
    private float detectionRange = 10f;

    [SerializeField, InspectorName("丢失距离"), Min(1f), Tooltip("超出这个距离就丢失目标，进入搜索")]
    private float loseRange = 14f;

    [SerializeField, InspectorName("用触发器索敌"), Tooltip("勾上后，索敌触发器里出现玩家也算发现")]
    private bool useTriggerDetection = true;

    [Header("追击")]
    [SerializeField, InspectorName("追击速度"), Min(0.1f), Tooltip("追击时的移动速度")]
    private float runSpeed = 3.2f;

    [SerializeField, InspectorName("转身速度"), Min(0.1f), Tooltip("每秒最多转多少度，越大越灵活")]
    private float turnSpeed = 540f;

    [Header("战斗")]
    [SerializeField, InspectorName("攻击距离"), Min(0.5f), Tooltip("进入这个距离才出刀")]
    private float attackRange = 1.5f;

    [SerializeField, InspectorName("战斗内圈"), Min(0.5f), Tooltip("比这更近就往后退")]
    private float combatInner = 1f;

    [SerializeField, InspectorName("战斗外圈"), Min(0.5f), Tooltip("比这更远就往玩家方向靠")]
    private float combatOuter = 2.6f;

    [SerializeField, InspectorName("脱离战斗距离"), Min(1f), Tooltip("玩家离开这个距离才退出战斗状态")]
    private float combatLeash = 10f;

    [SerializeField, InspectorName("攻击冷却"), Min(0.2f), Tooltip("两次出刀之间的基础间隔")]
    private float attackCooldown = 1.6f;

    [SerializeField, InspectorName("冷却随机浮动"), Min(0f), Tooltip("在冷却基础上随机加 0~这个值，避免节奏机械")]
    private float cooldownJitter = 0.4f;

    [SerializeField, InspectorName("游走速度"), Min(0.1f), Tooltip("攻击冷却期间游走的移动速度")]
    private float strafeSpeed = 1.4f;

    [SerializeField, InspectorName("靠近速度"), Min(0.1f), Tooltip("冷却就绪后走向玩家的速度")]
    private float chaseApproachSpeed = 2.2f;

    [SerializeField, InspectorName("游走最短间隔"), Min(0.2f), Tooltip("多久换一次游走方向（下限）")]
    private float wanderMinTime = 0.8f;

    [SerializeField, InspectorName("游走最长间隔"), Min(0.2f), Tooltip("多久换一次游走方向（上限）")]
    private float wanderMaxTime = 1.4f;

    [SerializeField, InspectorName("前进权重"), Min(0f), Tooltip("往玩家方向走的权重（距离过近时强制为 0）")]
    private float wanderForwardWeight = 1f;

    [SerializeField, InspectorName("后退权重"), Min(0f), Tooltip("往后退的权重")]
    private float wanderBackWeight = 3f;

    [SerializeField, InspectorName("左右权重"), Min(0f), Tooltip("左右踱步的权重，越大越爱横着走")]
    private float wanderSideWeight = 5f;

    [SerializeField, InspectorName("出伤害进度"), Range(0f, 1f), Tooltip("攻击动画播到多少进度结算伤害")]
    private float hitAt = 0.45f;

    [Header("搜索")]
    [SerializeField, InspectorName("搜索停留时间"), Min(0.5f), Tooltip("到达最后目击点后原地搜索多久")]
    private float searchWait = 2f;

    [Header("物理")]
    [SerializeField, InspectorName("重力"), Tooltip("负数，越大下落越快")]
    private float gravity = -20f;

    [Header("调试")]
    [SerializeField, InspectorName("状态日志"), Tooltip("打印状态切换日志")]
    private bool debugLogs;

    [SerializeField, InspectorName("动画控制器"), Tooltip("模型上的 Animator 没有控制器时，用这个补上")]
    private RuntimeAnimatorController animatorController;

    [SerializeField, InspectorName("动画日志"), Tooltip("打印攻击时的动画状态与片段信息")]
    private bool debugAnimLogs = true;

    [SerializeField, InspectorName("动画混合平滑"), Min(1f), Tooltip("移动方向混合的平滑速度，越大越跟手、越小越柔和")]
    private float moveBlendSharpness = 8f;

    public State CurrentState { get; private set; } = State.Patrol;

    public float DistanceToPlayer => _player != null ? FlatDistanceTo(_player.position) : -1f;

    public float CooldownRemaining => Mathf.Max(0f, _nextAttackAt - Time.time);

    public bool AiEnabled => _aiEnabled;

    private CharacterController _controller;
    private Animator _animator;
    private EnemyHealth _health;
    private EnemyAttack _attack;
    private Transform _player;

    private Vector3 _spawnPoint;
    private Vector3 _patrolPoint;
    private Vector3 _lastKnownPlayerPosition;
    private Vector3 _wanderDirection;

    private float _verticalVelocity;
    private float _stateEnterTime;
    private float _nextAttackAt;
    private float _nextWanderSwitchAt;
    private float _pauseUntil;
    private float _attackStartedAt;

    private bool _playerInTrigger;
    private bool _staggerPlayed;
    private bool _deathPlayed;
    private bool _attackPlaying;
    private bool _hitFired;
    private bool _aiEnabled = true;
    private State _stateBeforeStagger;

    /// <summary>动画混合的当前值 / 目标值（x = 左右，y = 前后）。</summary>
    private Vector2 _animMove;
    private Vector2 _targetMove;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");

    // ---------------------------------------------------------------- 生命周期

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();

        // 根节点上如果也有 Animator，会和模型内部的 Animator 抢骨骼，先关掉
        var rootAnimator = GetComponent<Animator>();
        if (rootAnimator != null) rootAnimator.enabled = false;

        _animator = GetComponentsInChildren<Animator>(true)
            .FirstOrDefault(a => a.gameObject != gameObject) ?? rootAnimator;

        if (_animator != null && _animator.runtimeAnimatorController == null && animatorController != null)
        {
            _animator.runtimeAnimatorController = animatorController;
        }

        if (_animator != null) _animator.applyRootMotion = false;

        _health = GetComponent<EnemyHealth>();
        _attack = GetComponent<EnemyAttack>();
        _spawnPoint = transform.position;
        _patrolPoint = _spawnPoint;
    }

    private void Start()
    {
        FindPlayer();

        if (_animator != null && _animator.runtimeAnimatorController == null)
        {
            Debug.LogError("[ENEMY] Animator 上没有 AnimatorController，动作和攻击进度都不会工作", this);
        }
    }

    private void FindPlayer()
    {
        var player = FindObjectOfType<Player>();
        if (player != null) _player = player.transform;
    }

    private void Update()
    {
        SmoothAnimatorParams();

        // 攻击期间霸体：被打也不进入硬直，保证一刀能完整挥出
        if (_health != null) _health.SuperArmor = _attackPlaying;

        if (_health != null && _health.IsDead)
        {
            if (!_deathPlayed)
            {
                _deathPlayed = true;
                CrossFade("Death");
            }

            ApplyGravity();
            return;
        }

        if (_health != null && _health.IsStaggered)
        {
            if (!_staggerPlayed)
            {
                _staggerPlayed = true;
                _stateBeforeStagger = CurrentState;
                CrossFade("Damage");
            }

            ApplyGravity();
            return;
        }

        if (_staggerPlayed)
        {
            _staggerPlayed = false;
            EnterState(_stateBeforeStagger == State.Dead ? State.Chase : _stateBeforeStagger);
        }

        if (_player == null) FindPlayer();

        if (!_aiEnabled)
        {
            SetMoveDirection(Vector3.zero);
            ApplyGravity();
            return;
        }

        switch (CurrentState)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Chase: UpdateChase(); break;
            case State.Combat: UpdateCombat(); break;
            case State.Search: UpdateSearch(); break;
            case State.Return: UpdateReturn(); break;
        }

        ApplyGravity();
    }

    // ---------------------------------------------------------------- 状态

    private void EnterState(State state)
    {
        CurrentState = state;
        _stateEnterTime = Time.time;

        // Damage / Attack 这类状态没有自动退出过渡，切状态时主动拉回移动状态
        if (state != State.Stagger && state != State.Dead)
        {
            _attackPlaying = false;
            CrossFade("Locomotion");
        }

        switch (state)
        {
            case State.Patrol:
                _patrolPoint = PickPatrolPoint();
                break;

            case State.Search:
                _lastKnownPlayerPosition = _player != null ? _player.position : transform.position;
                break;

            case State.Combat:
                _nextWanderSwitchAt = 0f;
                break;
        }

        if (debugLogs) Debug.Log($"[ENEMY] → {state}");
    }

    private void UpdatePatrol()
    {
        if (CanSeePlayer())
        {
            EnterState(State.Chase);
            return;
        }

        if (Time.time < _pauseUntil)
        {
            SetMoveDirection(Vector3.zero);
            return;
        }

        if (MoveTowards(_patrolPoint, walkSpeed))
        {
            _pauseUntil = Time.time + patrolPause;
            _patrolPoint = PickPatrolPoint();
        }
    }

    private void UpdateChase()
    {
        if (_player == null) return;

        float distance = FlatDistanceTo(_player.position);
        _lastKnownPlayerPosition = _player.position;

        if (distance <= combatOuter)
        {
            EnterState(State.Combat);
            return;
        }

        if (distance > loseRange)
        {
            EnterState(State.Search);
            return;
        }

        MoveTowards(_player.position, runSpeed);
    }

    private void UpdateCombat()
    {
        if (_player == null) return;

        float distance = FlatDistanceTo(_player.position);
        _lastKnownPlayerPosition = _player.position;

        // 只有玩家拉开到 combatLeash 之外才退出战斗
        if (distance > combatLeash)
        {
            EnterState(distance <= loseRange ? State.Chase : State.Search);
            return;
        }

        // 始终看着玩家
        FaceTowards(_player.position);

        if (_attackPlaying)
        {
            SetMoveDirection(Vector3.zero);
            UpdateAttack();
            return;
        }

        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f) return;
        toPlayer.Normalize();

        // 冷却好了：走向玩家，进入攻击距离后出刀
        if (Time.time >= _nextAttackAt)
        {
            if (distance > attackRange)
            {
                MoveTowards(_player.position, chaseApproachSpeed);
                return;
            }

            StartAttack();
            return;
        }

        UpdateWander(toPlayer, distance);
    }

    /// <summary>冷却期间的游走：前 / 后 / 左 / 右 按权重随机，保持注视玩家。</summary>
    private void UpdateWander(Vector3 toPlayer, float distance)
    {
        if (Time.time >= _nextWanderSwitchAt)
        {
            Vector3 right = Vector3.Cross(Vector3.up, toPlayer);

            // 距离过近时不再往前贴，只允许左右和后退
            float forwardWeight = distance < combatInner ? 0f : wanderForwardWeight;

            int pick = PickWeighted(forwardWeight, wanderBackWeight, wanderSideWeight, wanderSideWeight);
            _wanderDirection = pick switch
            {
                0 => toPlayer,
                1 => -toPlayer,
                2 => right,
                _ => -right,
            };

            _nextWanderSwitchAt = Time.time + Random.Range(wanderMinTime, wanderMaxTime);
        }

        Vector3 motion = _wanderDirection;

        // 太远/太近时做径向修正，避免游走把距离带偏
        if (distance > combatOuter) motion += toPlayer * 0.8f;
        else if (distance < combatInner) motion -= toPlayer * 0.8f;

        if (motion.sqrMagnitude < 0.0001f)
        {
            SetMoveDirection(Vector3.zero);
            return;
        }

        Move(motion.normalized * strafeSpeed);
    }

    private void UpdateSearch()
    {
        if (CanSeePlayer())
        {
            EnterState(State.Chase);
            return;
        }

        bool arrived = MoveTowards(_lastKnownPlayerPosition, runSpeed);

        if (arrived && Time.time - _stateEnterTime > 0.5f)
        {
            if (Time.time - _stateEnterTime > searchWait)
            {
                EnterState(State.Return);
            }
            else
            {
                // 原地左右张望
                transform.Rotate(Vector3.up, 60f * Time.deltaTime);
                SetMoveDirection(Vector3.zero);
            }
        }
    }

    private void UpdateReturn()
    {
        if (CanSeePlayer())
        {
            EnterState(State.Chase);
            return;
        }

        if (MoveTowards(_spawnPoint, walkSpeed))
        {
            EnterState(State.Patrol);
        }
    }

    // ---------------------------------------------------------------- 攻击

    private void StartAttack()
    {
        _attackPlaying = true;
        _hitFired = false;
        _attackStartedAt = Time.time;

        _nextAttackAt = Time.time + attackCooldown + Random.Range(0f, cooldownJitter);

        int pick = Random.Range(1, 4);
        CrossFade("Attack" + pick);

        if (debugLogs) Debug.Log($"[ENEMY] 出刀 Attack{pick}");

        if (debugAnimLogs)
        {
            LogAnimState($"切到 Attack{pick} 当帧");
            Invoke(nameof(LogAnimStateDelayed), 0.18f);
        }
    }

    private void LogAnimStateDelayed()
    {
        LogAnimState("过渡后");
    }

    private void LogAnimState(string tag)
    {
        if (_animator == null) return;

        var info = _animator.GetCurrentAnimatorStateInfo(0);
        var clips = _animator.GetCurrentAnimatorClipInfo(0);

        string clipText = clips.Length == 0
            ? "无"
            : string.Join(" | ", clips.Select(c =>
                (c.clip != null ? c.clip.name + "(" + c.clip.length.ToString("0.00") + "s)" : "null") +
                " w=" + c.weight.ToString("0.00")));

        Debug.Log($"[ENEMY-ANIM] {tag}: hash={info.fullPathHash} norm={info.normalizedTime:0.000} " +
                  $"speed={_animator.speed:0.00} layerWeight={_animator.GetLayerWeight(0):0.00} " +
                  $"avatar={(_animator.avatar != null)} clips=[{clipText}]");
    }

    private void UpdateAttack()
    {
        var info = _animator.GetCurrentAnimatorStateInfo(0);

        bool isAttackState = info.IsName("Attack1") || info.IsName("Attack2") || info.IsName("Attack3");
        bool inTransition = Time.time - _attackStartedAt < 0.2f;

        if (!isAttackState)
        {
            if (inTransition) return;

            if (debugAnimLogs) LogAnimState("攻击状态未生效，放弃");
            _attackPlaying = false;
            CrossFade("Locomotion");
            return;
        }

        float progress = Mathf.Repeat(info.normalizedTime, 1f);

        if (!_hitFired && progress >= hitAt)
        {
            _hitFired = true;
            if (_attack != null) _attack.Strike();
        }

        if (info.normalizedTime >= 0.95f)
        {
            _attackPlaying = false;
            CrossFade("Locomotion");
        }
    }

    // ---------------------------------------------------------------- 工具

    private bool CanSeePlayer()
    {
        if (_player == null) return false;

        float distance = FlatDistanceTo(_player.position);

        if (distance <= detectionRange) return true;
        if (useTriggerDetection && _playerInTrigger) return true;

        return false;
    }

    private float FlatDistanceTo(Vector3 position)
    {
        Vector3 delta = position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private bool MoveTowards(Vector3 destination, float speed)
    {
        Vector3 delta = destination - transform.position;
        delta.y = 0f;

        if (delta.magnitude < 0.35f)
        {
            SetMoveDirection(Vector3.zero);
            return true;
        }

        FaceTowards(destination);
        Move(delta.normalized * speed);
        return false;
    }

    private void FaceTowards(Vector3 position)
    {
        Vector3 delta = position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(delta.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
    }

    private void Move(Vector3 velocity)
    {
        if (_controller.enabled) _controller.Move(velocity * Time.deltaTime);
        SetMoveDirection(velocity);
    }

    private void ApplyGravity()
    {
        if (!_controller.enabled) return;

        _verticalVelocity += gravity * Time.deltaTime;
        if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;

        _controller.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
    }

    /// <summary>把世界空间速度换算成角色本地的前后/左右，喂给 2D 混合树。</summary>
    private void SetMoveDirection(Vector3 worldVelocity)
    {
        if (_animator == null) return;

        Vector3 local = transform.InverseTransformDirection(worldVelocity);
        _targetMove = new Vector2(local.x, local.z);
    }

    /// <summary>把混合参数从当前值平滑逼近目标值，避免方向突变导致动画瞬切。</summary>
    private void SmoothAnimatorParams()
    {
        if (_animator == null) return;

        // 指数衰减插值：和帧率无关，sharpness 越大收敛越快
        float t = 1f - Mathf.Exp(-moveBlendSharpness * Time.deltaTime);
        _animMove = Vector2.Lerp(_animMove, _targetMove, t);

        _animator.SetFloat(MoveXHash, _animMove.x);
        _animator.SetFloat(MoveZHash, _animMove.y);
    }

    private void CrossFade(string state)
    {
        if (_animator != null) _animator.CrossFadeInFixedTime(state, 0.12f, 0);
    }

    private Vector3 PickPatrolPoint()
    {
        Vector2 circle = Random.insideUnitCircle * patrolRadius;
        return _spawnPoint + new Vector3(circle.x, 0f, circle.y);
    }

    /// <summary>按权重从 4 个方向里选一个（0=前 1=后 2=右 3=左）。</summary>
    private static int PickWeighted(float forward, float back, float right, float left)
    {
        float total = forward + back + right + left;
        if (total <= 0f) return back > 0f ? 1 : 2;

        float roll = Random.value * total;

        if ((roll -= forward) < 0f) return 0;
        if ((roll -= back) < 0f) return 1;
        if ((roll -= right) < 0f) return 2;

        return 3;
    }

    // ---------------------------------------------------------------- 调试接口

    /// <summary>暂停 / 恢复 AI（用于手动观察动作）。</summary>
    public void SetAiEnabled(bool enabled)
    {
        _aiEnabled = enabled;
        if (!enabled) SetMoveDirection(Vector3.zero);
    }

    /// <summary>强制切换到某个状态，便于逐个复现动作。</summary>
    public void ForceState(State state)
    {
        EnterState(state);
    }

    /// <summary>强制播放某一段攻击。</summary>
    public void ForceAttack(int index)
    {
        index = Mathf.Clamp(index, 1, 3);
        StartAttack();
        CrossFade("Attack" + index);
    }

    /// <summary>播放受击动作。</summary>
    public void ForceDamage()
    {
        CrossFade("Damage");
    }

    /// <summary>播放死亡动作。</summary>
    public void ForceDeath()
    {
        CrossFade("Death");
    }

    // ---------------------------------------------------------------- 触发器

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Player>() != null) _playerInTrigger = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Player>() != null) _playerInTrigger = false;
    }

    /// <summary>由子物体上的索敌触发器转发。</summary>
    public void ReportPlayerInZone(bool inside)
    {
        _playerInTrigger = inside;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, combatLeash);

        Vector3 origin = Application.isPlaying ? _spawnPoint : transform.position;
        Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.5f);
        Gizmos.DrawWireSphere(origin, patrolRadius);
    }
}
